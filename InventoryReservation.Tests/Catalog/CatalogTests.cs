using System.Net;
using System.Text.RegularExpressions;
using InventoryReservation.Tests.Fixtures;
using InventoryReservation.Web.Catalog;
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryReservation.Tests.Catalog;

public sealed class CatalogTests(StockroomFixture database) : IClassFixture<StockroomFixture>
{
    private const string Create = "/Catalog/Create";
    private const string LowStock = "/LowStock/Index";
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task OpeningCounts_SurviveRestartAndSearchBySkuAndName()
    {
        await using var app = database.NewApp(services => services.AddSingleton<TimeProvider>(new FixedClock()));
        using var client = StockroomFixture.CreateClient(app);
        await StockroomHttp.SignInAsync(client);
        Assert.Equal("/Catalog", (await client.GetAsync("/")).Headers.Location?.OriginalString);

        var keyboard = Form("kb-500", "Keyboard", "S-01", "5");
        keyboard["StaffId"] = "client-supplied-account";
        using var opened = await StockroomHttp.PostFormAsync(client, Create, keyboard);
        Assert.Equal(HttpStatusCode.Redirect, opened.StatusCode);
        using var zero = await StockroomHttp.PostFormAsync(client, Create, Form("cb-000", "Cable", "S-02", "0"));
        Assert.Equal(HttpStatusCode.Redirect, zero.StatusCode);

        await using var restarted = database.NewApp();
        using var freshClient = StockroomFixture.CreateClient(restarted);
        await StockroomHttp.SignInAsync(freshClient);
        foreach (var (search, expected, other) in new[]
        {
            ("kb-500", "Keyboard", "Cable"), ("KEYBOARD", "Keyboard", "Cable"),
            ("cb-000", "Cable", "Keyboard"), ("cable", "Cable", "Keyboard")
        })
        {
            var results = await freshClient.GetStringAsync($"/Catalog?q={search}");
            Assert.Contains(expected, results);
            Assert.DoesNotContain(other, results);
        }

        var searchedCatalog = await freshClient.GetStringAsync("/Catalog?q=kb-500");
        var itemLink = Regex.Match(searchedCatalog, """<a href="([^"]+)">Keyboard</a>""");
        Assert.True(itemLink.Success, "The filtered catalog should link to Keyboard details.");
        var details = await freshClient.GetStringAsync(WebUtility.HtmlDecode(itemLink.Groups[1].Value));
        Assert.Contains("S-01", details);
        Assert.Contains("Opening count", details);
        Assert.Contains("""href="/Catalog?q=kb-500">Back to catalog</a>""", details);
        var zeroDetails = await freshClient.GetStringAsync(zero.Headers.Location!.OriginalString);
        Assert.Contains("S-02", zeroDetails);
        Assert.Contains("Opening count", zeroDetails);

        await using var scope = restarted.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var movements = await db.StockMovements
            .Where(movement => movement.Item!.Sku == "KB-500" || movement.Item.Sku == "CB-000")
            .OrderBy(movement => movement.QuantityChange).ToListAsync();
        Assert.Equal(new[] { 0, 5 }, movements.Select(movement => movement.QuantityChange));
        Assert.All(movements, movement =>
        {
            Assert.Equal(database.StaffId, movement.StaffId);
            Assert.Equal(Now, movement.RecordedAtUtc);
            Assert.Equal(StockMovementAction.OpeningCount, movement.Action);
        });
    }

    [Fact]
    public async Task InvalidForms_WriteNothingAndMetadataEditPreservesStock()
    {
        using var client = StockroomFixture.CreateClient(database.App);
        await StockroomHttp.SignInAsync(client);

        using var created = await StockroomHttp.PostFormAsync(client, Create, Form("V-1", "Mouse", "M-01", "4"));
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        foreach (var (fields, field) in new[]
        {
            (Form("v-1", "Duplicate", "M-02", "1"), "Sku"),
            (Form("INVALID", "", "M-02", "1"), "Name"),
            (Form("INVALID", "Invalid", "", "1"), "ShelfLocation"),
            (Form("INVALID", "Invalid", "M-02", ""), "OpeningCount"),
            (Form("INVALID", "Invalid", "M-02", "-1"), "OpeningCount"),
            (Form("INVALID", "Invalid", "M-02", "1.5"), "OpeningCount"),
            (Form("INVALID", "Invalid", "M-02", "1", "-2"), "ReorderPoint"),
            (Form("INVALID", "Invalid", "M-02", "1", "1.5"), "ReorderPoint")
        })
        {
            using var invalid = await StockroomHttp.PostFormAsync(client, Create, fields);
            Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
            var page = await invalid.Content.ReadAsStringAsync();
            Assert.Matches($"""<span(?=[^>]*class="[^"]*field-validation-error)(?=[^>]*data-valmsg-for="Input\.{field}")[^>]*>[^<]+</span>""", page);
            Assert.Contains("aria-invalid=\"true\"", page);
        }

        var edit = created.Headers.Location!.OriginalString.Replace("/Details", "/Edit", StringComparison.Ordinal);
        var editFields = Form("V-2", "Wireless mouse", "M-02", "99", "2");
        using var updated = await StockroomHttp.PostFormAsync(client, edit, editFields);
        Assert.Equal(HttpStatusCode.Redirect, updated.StatusCode);

        await using var scope = database.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        Assert.False(await db.Items.AnyAsync(item => item.Sku == "INVALID" || item.Sku == "V-1"));
        var saved = await db.Items.SingleAsync(item => item.Sku == "V-2");
        Assert.Equal("Wireless mouse", saved.Name);
        Assert.Equal("M-02", saved.ShelfLocation);
        Assert.Equal(2, saved.ReorderPoint);
        Assert.Equal(4, saved.OnHand);
        Assert.Equal(1, saved.StockRevision);
        var movement = await db.StockMovements.SingleAsync(value => value.ItemId == saved.Id);
        Assert.Equal(4, movement.QuantityChange);
    }

    [Fact]
    public async Task OpeningCount_WhenMovementFailsNeitherRecordPersistsAndRetrySucceeds()
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var input = new OpeningCountInput { Sku = "ATOMIC", Name = "Headset", ShelfLocation = "H-1", OpeningCount = 3 };

        await Assert.ThrowsAsync<DbUpdateException>(() => catalog.CreateAsync(input, "missing-staff", default));
        Assert.False(await db.Items.AnyAsync(item => item.Sku == input.Sku));
        var retry = await catalog.CreateAsync(input, database.StaffId, default);
        Assert.Equal(CommandStatus.Saved, retry.Status);
        Assert.Equal(1, await db.StockMovements.CountAsync(movement => movement.ItemId == retry.RecordId));
    }

    [Fact]
    public async Task LowStock_UsesAvailabilityAndIncludesExactAndZeroThresholds()
    {
        using var client = StockroomFixture.CreateClient(database.App);
        await StockroomHttp.SignInAsync(client);
        await using var scope = database.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var item = new Item { Sku = "TH-2", Name = "Threshold two", ShelfLocation = "T-01", OnHand = 3, ReorderPoint = 2 };
        db.AddRange(item,
            new Item { Sku = "TH-NULL", Name = "Unset threshold", ShelfLocation = "T-02" },
            new Item { Sku = "TH-ZERO", Name = "Zero threshold", ShelfLocation = "T-03", ReorderPoint = 0 });
        await db.SaveChangesAsync();

        await CheckAsync(false);
        var hold = new Reservation
        {
            ItemId = item.Id, RequesterName = "Casey", Quantity = 1, DeadlineUtc = Now.AddDays(-1),
            CreatedAtUtc = Now, CreatedByStaffId = database.StaffId
        };
        db.Add(hold);
        await db.SaveChangesAsync();
        await CheckAsync(true);

        hold.Quantity = 2;
        await db.SaveChangesAsync();
        await CheckAsync(true);

        hold.Status = ReservationStatus.Cancelled;
        hold.ClosedAtUtc = Now;
        hold.ClosedByStaffId = database.StaffId;
        await db.SaveChangesAsync();
        await CheckAsync(false);

        async Task CheckAsync(bool containsItem)
        {
            var page = await client.GetStringAsync(LowStock);
            Assert.Equal(containsItem, page.Contains("Threshold two", StringComparison.Ordinal));
            Assert.DoesNotContain("Unset threshold", page);
            Assert.Contains("Zero threshold", page);
        }
    }

    [Fact]
    public async Task CatalogEndpoints_RejectDirectUnauthorizedOrInvalidRequests()
    {
        using var guest = StockroomFixture.CreateClient(database.App);
        Assert.StartsWith("/Identity/Account/Login?", (await guest.PostAsync(Create, null)).Headers.Location?.PathAndQuery);

        using var reader = StockroomFixture.CreateClient(database.App);
        await StockroomHttp.SignInAsync(reader, StockroomFixture.NonstaffEmail);
        Assert.StartsWith("/Identity/Account/AccessDenied?", (await reader.PostAsync(Create, null)).Headers.Location?.PathAndQuery);

        using var staff = StockroomFixture.CreateClient(database.App);
        await StockroomHttp.SignInAsync(staff);
        Assert.Equal(HttpStatusCode.BadRequest, (await staff.PostAsync(Create, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await staff.GetAsync(InventoryRoutes.ItemDetails + "?id=invalid")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await staff.GetAsync("/Catalog/Edit?id=2147483647")).StatusCode);
    }

    private static Dictionary<string, string> Form(
        string sku, string name, string shelf, string count, string reorderPoint = "") => new()
    {
        ["Input.Sku"] = sku,
        ["Input.Name"] = name,
        ["Input.ShelfLocation"] = shelf,
        ["Input.OpeningCount"] = count,
        ["Input.ReorderPoint"] = reorderPoint
    };

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}

using System.Net;
using System.Text.RegularExpressions;
using InventoryReservation.Tests.Fixtures;
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InventoryReservation.Tests.Workflows;

public sealed class StockroomWorkflowTests(StockroomFixture database) : IClassFixture<StockroomFixture>
{
    private const string HistoryLink = "Stock history";
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CatalogToPickup_ConnectsSearchQueueAndLinkedHistory()
    {
        await using var app = database.NewApp(services => services.AddSingleton<TimeProvider>(new FixedClock()));
        using var staff = StockroomFixture.CreateClient(app);
        await StockroomHttp.SignInAsync(staff);
        var keyboard = await OpenItemAsync(staff, "JOIN-KEY", "Desk keyboard", 5, 2);
        var cable = await OpenItemAsync(staff, "JOIN-CBL", "Desk cable", 8, null);

        var catalog = await staff.GetStringAsync("/Catalog?q=JOIN-KEY");
        var item = Link(catalog, "Desk keyboard");
        var itemPage = await staff.GetStringAsync(item);
        var reserve = Link(itemPage, "Reserve");
        var reservePage = await staff.GetStringAsync(reserve);
        Assert.Contains("q=JOIN-KEY", Link(reservePage, "Back to item"));

        var reservation = await PostSavedAsync(staff, reserve, Reservation("Casey Carr", "3"));
        var low = await staff.GetStringAsync(Link(catalog, "Low stock"));
        var filteredQueue = Link(low, "Open reservations", $"itemId={Id(keyboard)}");
        Assert.Contains($"itemId={Id(keyboard)}", filteredQueue);
        Assert.DoesNotContain("Desk cable", await staff.GetStringAsync(filteredQueue));

        var queue = await staff.GetStringAsync(AddQuery(filteredQueue, "q=Casey"));
        var detail = Link(queue, "Casey Carr");
        var detailPage = await staff.GetStringAsync(detail);
        Assert.Contains("q=Casey", Link(detailPage, "Back to pickup queue"));

        var pickup = await PostSavedAsync(staff, AddQuery(detail, "handler=Pickup"), []);
        Assert.Contains("Picked up", await staff.GetStringAsync(pickup));
        var history = await staff.GetStringAsync(Link(itemPage, HistoryLink));
        var historyReference = Link(history, $"Reservation #{Id(reservation)}");
        var closed = await staff.GetStringAsync(historyReference);
        Assert.Contains("Picked up", closed);
        Assert.Contains("#movement-", Link(closed, "Back to stock history"));
        using var repeated = await StockroomHttp.PostFormAsync(staff, AddQuery(detail, "handler=Pickup"), []);
        Assert.Contains("already closed", await repeated.Content.ReadAsStringAsync());

        Assert.Equal(new ItemBalance { OnHand = 2, Available = 2 }, await BalanceAsync(Id(keyboard)));
        Assert.Equal(new ItemBalance { OnHand = 8, Available = 8 }, await BalanceAsync(Id(cable)));
    }

    [Fact]
    public async Task ShelfCountAndReceipt_CreateShortageAndRestoreAvailability()
    {
        await using var app = database.NewApp(services => services.AddSingleton<TimeProvider>(new FixedClock()));
        using var staff = StockroomFixture.CreateClient(app);
        await StockroomHttp.SignInAsync(staff);
        var item = await OpenItemAsync(staff, "JOIN-SHELF", "Shelf adapter", 5, null);
        var details = await staff.GetStringAsync(item);
        var reserve = Link(details, "Reserve");
        var count = Link(details, "Record shelf count");
        var receive = Link(details, "Receive stock");
        await PostSavedAsync(staff, reserve, Reservation("Avery", "4"));

        using var stale = await StockroomHttp.PostFormAsync(staff, count, Count("3", 1));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Contains("review", await stale.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new ItemBalance { OnHand = 5, Reserved = 4, Available = 1 }, await BalanceAsync(Id(item)));

        await PostSavedAsync(staff, count, Count("3", 2));
        Assert.Contains("Shortage", await staff.GetStringAsync(item));
        Assert.Equal(new ItemBalance { OnHand = 3, Reserved = 4, Shortage = 1 }, await BalanceAsync(Id(item)));

        using var rejected = await StockroomHttp.PostFormAsync(staff, reserve, Reservation("Beyond current stock", "1"));
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        var conflict = await rejected.Content.ReadAsStringAsync();
        Assert.Contains("Beyond current stock", conflict);
        Assert.Equal(new ItemBalance { OnHand = 3, Reserved = 4, Shortage = 1 }, await BalanceAsync(Id(item)));

        await PostSavedAsync(staff, receive, Receipt("2"));
        Assert.Equal(new ItemBalance { OnHand = 5, Reserved = 4, Available = 1 }, await BalanceAsync(Id(item)));
        await PostSavedAsync(staff, reserve, Reservation("River", "1"));
        Assert.Equal(new ItemBalance { OnHand = 5, Reserved = 5 }, await BalanceAsync(Id(item)));
    }

    [Fact]
    public async Task WorklistAndDirectPosts_UseLiveStockAndAuthenticatedStaff()
    {
        await using var app = database.NewApp(services => services.AddSingleton<TimeProvider>(new FixedClock()));
        using var staff = StockroomFixture.CreateClient(app);
        await StockroomHttp.SignInAsync(staff);
        var item = await OpenItemAsync(staff, "JOIN-LOW", "Low threshold item", 3, 2);
        var id = Id(item);
        var page = await staff.GetStringAsync(item);
        var receive = Link(page, "Receive stock");
        var reserve = Link(page, "Reserve");
        Assert.DoesNotContain("Low threshold item", await staff.GetStringAsync("/LowStock"));
        var reservation = await PostSavedAsync(staff, reserve, Reservation("Taylor", "1"));
        var worklist = await staff.GetStringAsync("/LowStock");
        Assert.Contains("Low threshold item", worklist);
        Assert.Contains("Taylor", await staff.GetStringAsync(Link(worklist, "Open reservations", $"itemId={id}")));
        await PostSavedAsync(staff, AddQuery(reservation, "handler=Cancel"), []);
        Assert.DoesNotContain("Low threshold item", await staff.GetStringAsync("/LowStock"));

        using var guest = StockroomFixture.CreateClient(app);
        using var nonstaff = StockroomFixture.CreateClient(app);
        await StockroomHttp.SignInAsync(nonstaff, StockroomFixture.NonstaffEmail);
        Assert.StartsWith("/Identity/Account/Login?", (await guest.PostAsync(receive, null)).Headers.Location?.PathAndQuery);
        Assert.StartsWith("/Identity/Account/AccessDenied?", (await nonstaff.PostAsync(receive, null)).Headers.Location?.PathAndQuery);
        Assert.Equal(new ItemBalance { OnHand = 3, Available = 3 }, await BalanceAsync(id));

        var receipt = Receipt("1");
        receipt["StaffId"] = "supplied-by-client";
        await PostSavedAsync(staff, receive, receipt);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var movement = await db.StockMovements.SingleAsync(entry => entry.ItemId == id && entry.Action == StockMovementAction.Receipt);
        Assert.Equal(database.StaffId, movement.StaffId);
    }

    private static Task<string> OpenItemAsync(HttpClient client, string sku, string name, int count, int? reorder) =>
        PostSavedAsync(client, "/Catalog/Create", new()
        {
            ["Input.Sku"] = sku,
            ["Input.Name"] = name,
            ["Input.ShelfLocation"] = "A-12",
            ["Input.OpeningCount"] = count.ToString(),
            ["Input.ReorderPoint"] = reorder?.ToString() ?? ""
        });

    private static Dictionary<string, string> Reservation(string name, string quantity) => new()
    {
        ["Input.OperationId"] = Guid.NewGuid().ToString(),
        ["Input.RequesterName"] = name,
        ["Input.Quantity"] = quantity,
        ["Input.Deadline"] = "2026-12-10T12:00"
    };

    private static Dictionary<string, string> Count(string quantity, int revision) => new()
    {
        ["Input.Quantity"] = quantity,
        ["ExpectedRevision"] = revision.ToString(),
        ["Input.Reason"] = "Verified at shelf"
    };

    private static Dictionary<string, string> Receipt(string quantity) => new()
    {
        ["Input.Quantity"] = quantity,
        ["OperationId"] = Guid.NewGuid().ToString(),
        ["Input.Reason"] = "Packing slip J-04"
    };

    private async Task<ItemBalance> BalanceAsync(int id)
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        return (await db.Items.Where(item => item.Id == id).WithBalances().SingleAsync()).Balance;
    }

    private static async Task<string> PostSavedAsync(HttpClient client, string path, Dictionary<string, string> fields)
    {
        using var response = await StockroomHttp.PostFormAsync(client, path, fields);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }

    private static string Link(string html, string label, string? requiredQuery = null)
    {
        var link = Regex.Matches(html, $"""<a\b[^>]*\bhref="([^"]+)"[^>]*>\s*{Regex.Escape(label)}\s*</a>""")
            .Select(match => WebUtility.HtmlDecode(match.Groups[1].Value))
            .FirstOrDefault(url => requiredQuery is null || url.Contains(requiredQuery, StringComparison.Ordinal));
        Assert.NotNull(link);
        return link;
    }

    private static int Id(string url) => int.Parse(Regex.Match(url, @"[?&]id=(\d+)").Groups[1].Value);

    private static string AddQuery(string url, string query) => url + (url.Contains('?') ? "&" : "?") + query;

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}

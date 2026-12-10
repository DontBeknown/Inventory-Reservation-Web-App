using System.Net;
using System.Text.RegularExpressions;
using InventoryReservation.Tests.Fixtures;
using InventoryReservation.Web.Areas.Identity;
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Stock;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace InventoryReservation.Tests.Stock;

public sealed class StockTests(StockroomFixture database) : IClassFixture<StockroomFixture>
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ReceiptRetryReturnsOriginalResultAfterRestartAndNewReceipt()
    {
        var itemId = await SeedAsync(2);
        var path = $"{InventoryRoutes.Receive}?itemId={itemId}";
        await using var app = database.NewApp(ConfigureStock);
        using var client = StockroomFixture.CreateClient(app);
        await StockroomHttp.SignInAsync(client);
        var submitted = await FormAsync(client, path, "3", "Delivery A");
        submitted["StaffId"] = "client-supplied-account";
        using var first = await StockroomHttp.PostFormAsync(client, path, submitted);
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);

        await using var restarted = database.NewApp(ConfigureStock);
        using var fresh = StockroomFixture.CreateClient(restarted);
        await StockroomHttp.SignInAsync(fresh);
        var history = WebUtility.HtmlDecode(await fresh.GetStringAsync(first.Headers.Location!.OriginalString));
        Assert.Contains("+3", history);
        Assert.Contains(StockroomFixture.StaffEmail, history);
        Assert.Contains("Delivery A", history);
        Assert.Contains("2026-12-09 10:00", history);
        Assert.DoesNotContain("client-supplied-account", history);
        await AssertStateAsync(itemId, 5, 2, 1, 1);

        using var second = await StockroomHttp.PostFormAsync(fresh, path, await FormAsync(fresh, path, "1", "Delivery B"));
        Assert.Equal(HttpStatusCode.Redirect, second.StatusCode);
        using var retry = await StockroomHttp.PostFormAsync(fresh, path, submitted);
        Assert.Equal(first.Headers.Location, retry.Headers.Location);
        Assert.Contains("On hand after receipt was 5.", await fresh.GetStringAsync(retry.Headers.Location!.OriginalString));

        submitted["Input.Quantity"] = "4";
        using var mismatch = await StockroomHttp.PostFormAsync(fresh, path, submitted);
        Assert.Equal(HttpStatusCode.Conflict, mismatch.StatusCode);
        await AssertStateAsync(itemId, 6, 3, 2, 2);
    }

    [Theory]
    [InlineData("Receive", "0", "Reference", "Quantity")]
    [InlineData("Receive", "-1", "Reference", "Quantity")]
    [InlineData("Receive", "1.5", "Reference", "Quantity")]
    [InlineData("Receive", "3", " ", "Reason")]
    [InlineData("Receive", "2147483647", "Reference", "Quantity")]
    [InlineData("Count", "-1", "Reason", "Quantity")]
    [InlineData("Count", "1.5", "Reason", "Quantity")]
    [InlineData("Count", "3", " ", "Reason")]
    public async Task InvalidStockInputLeavesNoWrites(string page, string quantity, string reason, string field)
    {
        var itemId = await SeedAsync(2);
        var path = $"/Stock/{page}?itemId={itemId}";
        await using var app = database.NewApp(ConfigureStock);
        using var client = StockroomFixture.CreateClient(app);
        await StockroomHttp.SignInAsync(client);

        using var invalid = await StockroomHttp.PostFormAsync(client, path, await FormAsync(client, path, quantity, reason));
        Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
        Assert.Matches($"""<span(?=[^>]*class="[^"]*field-validation-error)(?=[^>]*data-valmsg-for="Input\.{field}")[^>]*>[^<]+</span>""",
            await invalid.Content.ReadAsStringAsync());
        await AssertStateAsync(itemId, 2, 1, 0, 0);
    }

    [Fact]
    public async Task CountsKeepHoldsAndRequireReviewAfterAnotherStaffChangesStock()
    {
        var itemId = await SeedAsync(5, reserved: 4);
        var count = $"{InventoryRoutes.Count}?itemId={itemId}";
        var receive = $"{InventoryRoutes.Receive}?itemId={itemId}";
        const string bo = "bo@example.test";
        await using var app = database.NewApp(ConfigureStock);
        using var alexClient = StockroomFixture.CreateClient(app);
        using var boClient = StockroomFixture.CreateClient(app);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Assert.True((await StaffAccess.ProvisionAsync(scope.ServiceProvider, bo, StockroomFixture.Password)).Succeeded);
        }
        await StockroomHttp.SignInAsync(alexClient);
        await StockroomHttp.SignInAsync(boClient, bo);

        using var shortage = await StockroomHttp.PostFormAsync(alexClient, count, await FormAsync(alexClient, count, "3", "Shelf check"));
        Assert.Equal(HttpStatusCode.Redirect, shortage.StatusCode);
        var shortageHistory = await alexClient.GetStringAsync(shortage.Headers.Location!.OriginalString);
        Assert.Contains("Shortage", shortageHistory);
        Assert.Contains("-2", shortageHistory);
        await AssertStateAsync(itemId, 3, 2, 1, 0, reserved: 4);

        var staleForm = await FormAsync(alexClient, count, "0", "Shelf recount");
        using var replenished = await StockroomHttp.PostFormAsync(boClient, receive, await FormAsync(boClient, receive, "2", "New delivery"));
        Assert.Equal(HttpStatusCode.Redirect, replenished.StatusCode);
        await AssertStateAsync(itemId, 5, 3, 2, 1, reserved: 4);

        using var stale = await StockroomHttp.PostFormAsync(alexClient, count, staleForm);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var review = await stale.Content.ReadAsStringAsync();
        Assert.Contains("Review", review);
        Assert.Matches("""<dt>On hand</dt>\s*<dd>5</dd>""", review);
        Assert.Contains("Shelf recount", review);
        await AssertStateAsync(itemId, 5, 3, 2, 1, reserved: 4);

        staleForm["ExpectedRevision"] = FieldValue(review, "ExpectedRevision");
        using var reviewed = await StockroomHttp.PostFormAsync(alexClient, count, staleForm);
        Assert.Equal(HttpStatusCode.Redirect, reviewed.StatusCode);
        Assert.Contains("-5", await alexClient.GetStringAsync(reviewed.Headers.Location!.OriginalString));
        await AssertStateAsync(itemId, 0, 4, 3, 1, reserved: 4);
    }

    [Fact]
    public async Task HistoryShowsOnlySelectedItemWithSignedChangesAndLinkedReservation()
    {
        var itemId = await SeedAsync(0);
        var other = await SeedAsync(2);
        await using (var scope = database.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
            var pickup = new Reservation
            {
                ItemId = itemId, RequesterName = "Casey", Quantity = 2, DeadlineUtc = Now,
                Status = ReservationStatus.PickedUp, CreatedByStaffId = database.StaffId,
                CreatedAtUtc = Now, ClosedByStaffId = database.StaffId, ClosedAtUtc = Now
            };
            db.Add(pickup);
            await db.SaveChangesAsync();
            db.StockMovements.AddRange(
                Movement(itemId, StockMovementAction.OpeningCount, 0, Now, "Verified count"),
                Movement(itemId, StockMovementAction.Receipt, 5, Now.AddMinutes(1), "Fixture delivery"),
                Movement(itemId, StockMovementAction.ShelfCount, -3, Now.AddMinutes(2), "Cycle check"),
                Movement(itemId, StockMovementAction.Pickup, -2, Now.AddMinutes(3), reservationId: pickup.Id),
                Movement(other, StockMovementAction.Receipt, 2, Now, "Other shipment"));
            await db.SaveChangesAsync();

            await using var app = database.NewApp(ConfigureStock);
            using var client = StockroomFixture.CreateClient(app);
            await StockroomHttp.SignInAsync(client);
            var history = WebUtility.HtmlDecode(await client.GetStringAsync($"{InventoryRoutes.History}?itemId={itemId}"));
            Assert.Matches($"(?s)Pickup.*-2.*Reservation #{pickup.Id}.*Shelf count.*-3.*Cycle check.*Receipt.*\\+5.*Fixture delivery.*Opening count.*Verified count", history);
            Assert.Contains("2026-12-09 10:03", history);
            Assert.Contains(StockroomFixture.StaffEmail, history);
            Assert.DoesNotContain("Other shipment", history);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailedCommitRollsBackTheBalanceMovementAndOperation(bool receipt)
    {
        var itemId = await SeedAsync(5, reserved: 4);
        var operationId = Guid.NewGuid();
        await using var app = database.NewApp(ConfigureStock);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var stock = scope.ServiceProvider.GetRequiredService<StockService>();
        var input = new StockInput { Quantity = 3, Reason = "Stock check" };

        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION inventory.fail_stock_commit() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'Stock commit failed deliberately';
            END;
            $$;
            CREATE CONSTRAINT TRIGGER fail_stock_commit AFTER INSERT ON inventory."StockMovements"
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION inventory.fail_stock_commit();
            """);
        try
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => receipt
                ? stock.ReceiveAsync(itemId, operationId, input, database.StaffId, default)
                : stock.CountAsync(itemId, 1, input, database.StaffId, default));
            Assert.Equal(PostgresErrorCodes.RaiseException, error.SqlState);
            await AssertStateAsync(itemId, 5, 1, 0, 0, reserved: 4);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("""
                DROP TRIGGER fail_stock_commit ON inventory."StockMovements";
                DROP FUNCTION inventory.fail_stock_commit();
                """);
        }

        if (receipt)
        {
            Assert.Equal(CommandStatus.Saved, (await stock.ReceiveAsync(itemId, operationId, input, database.StaffId, default)).Status);
            Assert.Equal(CommandStatus.Saved, (await stock.ReceiveAsync(itemId, operationId, input, database.StaffId, default)).Status);
            await AssertStateAsync(itemId, 8, 2, 1, 1, reserved: 4);
        }
    }

    [Fact]
    public async Task ReceiptOperationIdCanOnlyBeUsedForOneItem()
    {
        var itemA = await SeedAsync(1);
        var itemB = await SeedAsync(1);
        var operationId = Guid.NewGuid();
        var input = new StockInput { Quantity = 2, Reason = "Concurrent delivery" };
        await using var app = database.NewApp(ConfigureStock);
        await using var scopeA = app.Services.CreateAsyncScope();
        await using var scopeB = app.Services.CreateAsyncScope();
        var stockA = scopeA.ServiceProvider.GetRequiredService<StockService>();
        var stockB = scopeB.ServiceProvider.GetRequiredService<StockService>();

        var outcomes = await Task.WhenAll(
            stockA.ReceiveAsync(itemA, operationId, input, database.StaffId, default),
            stockB.ReceiveAsync(itemB, operationId, input, database.StaffId, default));

        Assert.Contains(outcomes, outcome => outcome.Status == CommandStatus.Saved);
        Assert.Contains(outcomes, outcome => outcome.Status == CommandStatus.Conflict);
        var itemAWon = outcomes[0].Status == CommandStatus.Saved;
        await AssertStateAsync(itemAWon ? itemA : itemB, 3, 2, 1, 1);
        await AssertStateAsync(itemAWon ? itemB : itemA, 1, 1, 0, 0);
    }

    private static void ConfigureStock(IServiceCollection services)
    {
        services.AddStock();
        services.AddSingleton<TimeProvider>(new FixedClock());
    }

    private async Task<int> SeedAsync(int onHand, int reserved = 0)
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var item = new Item { Sku = $"ST-{Guid.NewGuid():N}", Name = "Keyboard", ShelfLocation = "K-1", OnHand = onHand, StockRevision = 1 };
        if (reserved > 0)
        {
            item.Reservations.Add(new Reservation
            {
                RequesterName = "Casey", Quantity = reserved, DeadlineUtc = Now.AddHours(1),
                CreatedByStaffId = database.StaffId, CreatedAtUtc = Now
            });
        }
        db.Items.Add(item);
        await db.SaveChangesAsync();
        return item.Id;
    }

    private async Task AssertStateAsync(int itemId, int onHand, long revision, int movements, int operations, long reserved = 0)
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var stock = await db.Items.Where(item => item.Id == itemId).WithBalances().SingleAsync();
        Assert.Equal(onHand, stock.Balance.OnHand);
        Assert.Equal(reserved, stock.Balance.Reserved);
        Assert.Equal(Math.Max(0, onHand - reserved), stock.Balance.Available);
        Assert.Equal(Math.Max(0, reserved - onHand), stock.Balance.Shortage);
        Assert.Equal(revision, stock.StockRevision);
        Assert.Equal(movements, await db.StockMovements.CountAsync(movement => movement.ItemId == itemId));
        Assert.Equal(operations, await db.SuccessfulOperations.CountAsync(operation => operation.ItemId == itemId));
    }

    private StockMovement Movement(int itemId, StockMovementAction action, int change, DateTimeOffset time,
        string? reason = null, int? reservationId = null) => new()
    {
        ItemId = itemId, Action = action, QuantityChange = change, RecordedAtUtc = time, StaffId = database.StaffId,
        Reason = reason, ReservationId = reservationId
    };

    private static async Task<Dictionary<string, string>> FormAsync(HttpClient client, string path, string quantity, string reason)
    {
        var html = await client.GetStringAsync(path);
        var form = new Dictionary<string, string> { ["Input.Quantity"] = quantity, ["Input.Reason"] = reason };
        var key = path.StartsWith(InventoryRoutes.Receive, StringComparison.Ordinal) ? "OperationId" : "ExpectedRevision";
        form[key] = FieldValue(html, key);
        return form;
    }

    private static string FieldValue(string html, string name)
    {
        var match = Regex.Match(html, $"""<input(?=[^>]*name="{Regex.Escape(name)}")(?=[^>]*value="([^"]+)")[^>]*>""");
        Assert.True(match.Success, $"Missing value for {name}");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}

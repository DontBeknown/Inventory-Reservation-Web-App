using System.Data.Common;
using System.Net;
using InventoryReservation.Tests.Fixtures;
using InventoryReservation.Web.Areas.Identity;
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Reservations;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace InventoryReservation.Tests.Reservations;

public sealed class ReservationTests(StockroomFixture database) : IClassFixture<StockroomFixture>
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 3, 0, 0, TimeSpan.Zero);
    private readonly TestClock clock = new(Now);

    [Fact]
    public async Task ReserveThenPickUp_PersistsBalancesAndBothStaffMembers()
    {
        var itemId = await AddItemAsync("Keyboard", 5);
        await using var app = NewApp();
        using var alex = await SignInAsync(app);
        var boId = await AddStaffAsync();
        using var bo = await SignInAsync(app, "bo@example.test");
        using var create = await CreateAsync(alex, itemId, Inputs(Guid.NewGuid(), "Casey", "3"));
        Assert.Equal(HttpStatusCode.Redirect, create.StatusCode);
        var hold = await FindHoldAsync(itemId);
        Assert.Equal(database.StaffId, hold.CreatedByStaffId);
        Assert.Equal(Now.AddHours(1), hold.DeadlineUtc);
        Assert.Equal(Balance(5, 3, 2), await ReadBalanceAsync(itemId));
        Assert.Contains($"Reservation #{hold.Id} saved", await alex.GetStringAsync(create.Headers.Location));

        using var pickup = await CloseAsync(bo, hold.Id, "Pickup");
        Assert.Equal(HttpStatusCode.Redirect, pickup.StatusCode);
        Assert.Contains("Pickup confirmed", await bo.GetStringAsync(pickup.Headers.Location));
        hold = await FindHoldAsync(itemId);
        Assert.Equal(ReservationStatus.PickedUp, hold.Status);
        Assert.Equal(3, hold.Quantity);
        Assert.Equal(boId, hold.ClosedByStaffId);
        Assert.Equal(Now, hold.ClosedAtUtc);
        Assert.Equal(Balance(2, 0, 2), await ReadBalanceAsync(itemId));

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var movement = await db.StockMovements.SingleAsync(row => row.ItemId == itemId);
        Assert.Equal(StockMovementAction.Pickup, movement.Action);
        Assert.Equal(-3, movement.QuantityChange);
        Assert.Equal(hold.Id, movement.ReservationId);
        Assert.Equal(boId, movement.StaffId);
        Assert.Equal(Now, movement.RecordedAtUtc);
        Assert.Contains("bo@example.test", await alex.GetStringAsync($"/Reservations?view=closed&itemId={itemId}"));
    }

    [Theory]
    [InlineData("", "1", "2026-12-09T11:00", "Enter the requester")]
    [InlineData("Casey", "1", "", "Enter a pickup deadline")]
    [InlineData("Casey", "1", "not a deadline", "Enter a valid pickup deadline")]
    [InlineData("Casey", "0", "2026-12-09T11:00", "Enter a positive whole quantity")]
    [InlineData("Casey", "1.5", "2026-12-09T11:00", "Enter a positive whole quantity")]
    [InlineData("Casey", "3", "2026-12-09T11:00", "available now")]
    public async Task Create_InvalidInputOrInsufficientStock_LeavesStockUnchanged(
        string requester, string quantity, string deadline, string error)
    {
        var itemId = await AddItemAsync("Clipboard", 2);
        await using var app = NewApp();
        using var client = await SignInAsync(app);
        using var response = await CreateAsync(client, itemId, Inputs(Guid.NewGuid(), requester, quantity, deadline));
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(error, html);
        Assert.Contains($"""value="{quantity}" """.TrimEnd(), html);
        Assert.Equal(Balance(2, 0, 2), await ReadBalanceAsync(itemId));
        Assert.Equal(0, await RevisionAsync(itemId));

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Reservations/Create?itemId=2147483647")).StatusCode);
    }

    [Fact]
    public async Task Queue_SearchesAndSortsGroups_AndReleaseRequiresPassedDeadline()
    {
        var itemId = await AddItemAsync("Scanner", 12);
        var otherId = await AddItemAsync("Headset", 4);
        var expired = await AddHoldAsync(itemId, "Casey West", 1, Now.AddHours(-1));
        await AddHoldAsync(itemId, "Casey Adams", 1, Now.AddHours(-2));
        var exact = await AddHoldAsync(itemId, "Casey East", 2, Now);
        await AddHoldAsync(itemId, "Casey North", 1, Now.AddHours(1));
        await AddHoldAsync(otherId, "Other request", 1, Now.AddHours(-1));

        await using var app = NewApp();
        using var client = await SignInAsync(app);
        var path = $"/Reservations?itemId={itemId}&q=casey&sort=requester";
        var html = await client.GetStringAsync(path);
        AssertOrder(html, ">Overdue</h2>", "Casey Adams", "Casey West", ">Upcoming</h2>", "Casey East", "Casey North");
        AssertOrder(await client.GetStringAsync(path.Replace("sort=requester", "sort=-requester")), "Casey West", "Casey Adams");
        Assert.DoesNotContain("Other request", html);
        Assert.Contains("Casey West", await client.GetStringAsync("/Reservations?q=SCANNER"));
        Assert.Contains("Casey West", await client.GetStringAsync($"/Reservations?q=%23{expired}"));
        Assert.Contains("No reservations match", await client.GetStringAsync("/Reservations?q=nobody"));
        var emptyItem = await AddItemAsync("Monitor", 0);
        Assert.Contains("No open reservations", await client.GetStringAsync($"/Reservations?itemId={emptyItem}"));
        var detail = await client.GetStringAsync($"/Reservations/Details?id={expired}&itemId={itemId}&q=casey&sort=requester&view=open");
        Assert.Contains("q=casey", detail);
        Assert.Contains("sort=requester", detail);

        clock.Now = Now.AddSeconds(-1);
        using var early = await CloseAsync(client, exact, "Release");
        Assert.Contains("after the pickup deadline", await early.Content.ReadAsStringAsync());
        clock.Now = Now;
        using var onTime = await CloseAsync(client, exact, "Release");
        Assert.Contains("after the pickup deadline", await onTime.Content.ReadAsStringAsync());
        clock.Now = Now.AddSeconds(1);
        using var late = await CloseAsync(client, exact, "Release");
        Assert.Equal(HttpStatusCode.Redirect, late.StatusCode);
        Assert.Equal(Balance(12, 3, 9), await ReadBalanceAsync(itemId));
        var closed = await client.GetStringAsync($"/Reservations?view=closed&itemId={itemId}");
        Assert.Contains("Casey East", closed);
        Assert.Contains("Released", closed);
        Assert.Contains(StockroomFixture.StaffEmail, closed);
    }

    [Theory]
    [InlineData(false, "Cancel", ReservationStatus.Cancelled)]
    [InlineData(true, "Cancel", ReservationStatus.Cancelled)]
    [InlineData(true, "Pickup", ReservationStatus.PickedUp)]
    public async Task Close_SavesTheCorrectStockEffect(bool overdue, string action, ReservationStatus status)
    {
        var itemId = await AddItemAsync("Chair", 4);
        var id = await AddHoldAsync(itemId, "Casey", 3, Now.AddHours(overdue ? -1 : 1));
        await using var app = NewApp();
        using var client = await SignInAsync(app);
        using var response = await CloseAsync(client, id, action);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(status, (await FindHoldAsync(itemId)).Status);
        var pickedUp = status == ReservationStatus.PickedUp;
        Assert.Equal(Balance(pickedUp ? 1 : 4, 0, pickedUp ? 1 : 4), await ReadBalanceAsync(itemId));
        Assert.Equal(pickedUp ? 1 : 0, await MovementCountAsync(itemId));
        Assert.Equal(1, await RevisionAsync(itemId));
    }

    [Fact]
    public async Task Pickup_DuringShortage_CanCollectOnlyAHoldThatIsCovered()
    {
        var largeItem = await AddItemAsync("Lamp", 3);
        var large = await AddHoldAsync(largeItem, "Casey", 4, Now);
        var smallItem = await AddItemAsync("Bulb", 3);
        var small = await AddHoldAsync(smallItem, "Casey", 1, Now);
        await AddHoldAsync(smallItem, "Morgan", 3, Now);

        await using var app = NewApp();
        using var client = await SignInAsync(app);
        using var rejected = await CloseAsync(client, large, "Pickup");
        Assert.Contains("3 on hand", await rejected.Content.ReadAsStringAsync());
        Assert.Equal(ReservationStatus.Open, (await FindHoldAsync(largeItem)).Status);
        Assert.Equal(Balance(3, 4, 0, 1), await ReadBalanceAsync(largeItem));
        Assert.Equal(0, await RevisionAsync(largeItem));
        Assert.Equal(0, await MovementCountAsync(largeItem));

        using var collected = await CloseAsync(client, small, "Pickup");
        Assert.Equal(HttpStatusCode.Redirect, collected.StatusCode);
        Assert.Equal(Balance(2, 3, 0, 1), await ReadBalanceAsync(smallItem));
    }

    [Fact]
    public async Task Create_OverlappingLastUnitRequests_CommitOnlyOneHold()
    {
        var itemId = await AddItemAsync("Last keyboard", 1);
        await using var app = NewApp();
        using var alex = await SignInAsync(app);
        await AddStaffAsync();
        using var bo = await SignInAsync(app, "bo@example.test");

        var responses = await OverlapAsync(itemId,
            () => CreateAsync(alex, itemId, Inputs(Guid.NewGuid(), "Casey", "1")),
            () => CreateAsync(bo, itemId, Inputs(Guid.NewGuid(), "Morgan", "1")));
        using var winner = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Redirect);
        using var loser = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Contains("0 units available now", await loser.Content.ReadAsStringAsync());
        Assert.Equal(Balance(1, 1, 0), await ReadBalanceAsync(itemId));
        Assert.Equal(1, await RevisionAsync(itemId));
        Assert.Equal(1, (await FindHoldAsync(itemId)).Quantity);
    }

    [Theory]
    [InlineData("Pickup", "Release", ReservationStatus.PickedUp)]
    [InlineData("Release", "Pickup", ReservationStatus.Released)]
    [InlineData("Pickup", "Pickup", ReservationStatus.PickedUp)]
    public async Task Close_OverlappingHttpRequests_SaveOnlyOneFinalStatus(
        string firstAction, string secondAction, ReservationStatus expectedStatus)
    {
        var itemId = await AddItemAsync("Desk", 1);
        var id = await AddHoldAsync(itemId, "Casey", 1, Now.AddHours(-1));
        await using var app = NewApp();
        using var alex = await SignInAsync(app);
        await AddStaffAsync();
        using var bo = await SignInAsync(app, "bo@example.test");

        var responses = await OverlapAsync(itemId,
            () => CloseAsync(alex, id, firstAction),
            () => CloseAsync(bo, id, secondAction));
        using var winner = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Redirect);
        using var loser = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        var stored = await FindHoldAsync(itemId);
        Assert.Equal(expectedStatus, stored.Status);
        var pickedUp = expectedStatus == ReservationStatus.PickedUp;
        Assert.Contains(pickedUp ? "Picked up" : "Released", await loser.Content.ReadAsStringAsync());
        Assert.Contains("already closed", await loser.Content.ReadAsStringAsync());
        Assert.Equal(pickedUp ? 1 : 0, await MovementCountAsync(itemId));
        Assert.Equal(Balance(pickedUp ? 0 : 1, 0, pickedUp ? 0 : 1), await ReadBalanceAsync(itemId));
        Assert.Equal(1, await RevisionAsync(itemId));
        Assert.Equal(Now, stored.ClosedAtUtc);
        Assert.Equal(database.StaffId, stored.ClosedByStaffId);
    }

    [Fact]
    public async Task Create_ReplayReturnsSavedReservation_AndChangedInputsAreRejected()
    {
        var itemId = await AddItemAsync("Mouse", 5);
        var otherId = await AddItemAsync("Cable", 5);
        var operationId = Guid.NewGuid();
        await using var app = NewApp();
        using var client = await SignInAsync(app);
        using var first = await CreateAsync(client, itemId, Inputs(operationId, "Casey", "2"));
        using var replay = await CreateAsync(client, itemId, Inputs(operationId, "Casey", "2"));
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Equal(first.Headers.Location, replay.Headers.Location);
        using var changed = await CreateAsync(client, itemId, Inputs(operationId, "Casey", "3"));
        Assert.Contains("operation ID has already", await changed.Content.ReadAsStringAsync());
        using var wrongItem = await CreateAsync(client, otherId, Inputs(operationId, "Casey", "2"));
        Assert.Contains("operation ID has already", await wrongItem.Content.ReadAsStringAsync());
        Assert.Equal(Balance(5, 2, 3), await ReadBalanceAsync(itemId));
        Assert.Equal(1, await RevisionAsync(itemId));
        Assert.Equal(0, await RevisionAsync(otherId));
        Assert.Equal(2, (await FindHoldAsync(itemId)).Quantity);
    }

    [Fact]
    public async Task Create_OperationIdRaceAcrossItems_RollsBackTheLosingHold()
    {
        var firstItem = await AddItemAsync("Tablet", 2);
        var secondItem = await AddItemAsync("Charger", 2);
        var operationId = Guid.NewGuid();
        var gate = new GateOperationInserts();
        await using var app = NewApp(services => services.ConfigureDbContext<StockroomDbContext>(options =>
            options.AddInterceptors(gate)));
        using var firstClient = await SignInAsync(app);
        using var secondClient = await SignInAsync(app);
        var first = CreateAsync(firstClient, firstItem, Inputs(operationId, "Casey", "1"));
        var second = CreateAsync(secondClient, secondItem, Inputs(operationId, "Casey", "1"));
        await Task.WhenAll(first, second);
        using var firstResult = await first;
        using var secondResult = await second;

        var responses = new[] { firstResult, secondResult };
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Redirect);
        var loser = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Contains("operation ID has already", await loser.Content.ReadAsStringAsync());
        var losingItem = firstResult == loser ? firstItem : secondItem;
        var winningItem = firstResult == loser ? secondItem : firstItem;
        Assert.Equal(Balance(2, 0, 2), await ReadBalanceAsync(losingItem));
        Assert.Equal(0, await RevisionAsync(losingItem));
        Assert.Equal(Balance(2, 1, 1), await ReadBalanceAsync(winningItem));
        Assert.Equal(1, await RevisionAsync(winningItem));
    }

    [Fact]
    public async Task Create_PastDeadline_AppearsImmediatelyInOverdueAndCountsAsReserved()
    {
        var itemId = await AddItemAsync("Microphone", 5);
        await using var app = NewApp();
        using var client = await SignInAsync(app);
        using var first = await CreateAsync(client, itemId, Inputs(Guid.NewGuid(), "Past requester", "2", "2026-12-09T09:45"));
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        var hold = await FindHoldAsync(itemId);
        Assert.Equal(ReservationStatus.Open, hold.Status);
        Assert.Equal(Now.AddMinutes(-15), hold.DeadlineUtc);
        Assert.Equal(Balance(5, 2, 3), await ReadBalanceAsync(itemId));
        var queue = await client.GetStringAsync($"/Reservations?itemId={itemId}");
        AssertOrder(queue, ">Overdue</h2>", "Past requester", "09:45", ">Upcoming</h2>");

        using var second = await CreateAsync(client, itemId, Inputs(Guid.NewGuid(), "Other requester", "4", "2026-12-09T09:45"));
        Assert.Contains("3 units available now", await second.Content.ReadAsStringAsync());
        Assert.Equal(Balance(5, 2, 3), await ReadBalanceAsync(itemId));
        Assert.Equal(1, await RevisionAsync(itemId));
    }

    [Fact]
    public async Task Pickup_CommitFailure_RollsBackMovementRevisionAndAudit()
    {
        var itemId = await AddItemAsync("Projector", 2);
        var id = await AddHoldAsync(itemId, "Casey", 2, Now);
        var fault = new FailCommit();
        await using var app = NewApp(services => services.ConfigureDbContext<StockroomDbContext>(options =>
            options.AddInterceptors(fault)));
        using var client = await SignInAsync(app);
        fault.Enabled = true;
        using var response = await CloseAsync(client, id, "Pickup");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.True(fault.Triggered);
        var hold = await FindHoldAsync(itemId);
        Assert.Equal(ReservationStatus.Open, hold.Status);
        Assert.Null(hold.ClosedAtUtc);
        Assert.Null(hold.ClosedByStaffId);
        Assert.Equal(0, await MovementCountAsync(itemId));
        Assert.Equal(0, await RevisionAsync(itemId));
        Assert.Equal(Balance(2, 2, 0), await ReadBalanceAsync(itemId));
    }

    private WebApplicationFactory<Program> NewApp(Action<IServiceCollection>? customize = null) =>
        database.NewApp(services =>
        {
            services.AddReservations();
            services.AddSingleton<TimeProvider>(clock);
            customize?.Invoke(services);
        });

    private static async Task<HttpClient> SignInAsync(WebApplicationFactory<Program> app, string email = StockroomFixture.StaffEmail)
    {
        var client = StockroomFixture.CreateClient(app);
        await StockroomHttp.SignInAsync(client, email);
        return client;
    }

    private async Task<string> AddStaffAsync()
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        const string email = "bo@example.test";
        var existing = await users.FindByEmailAsync(email);
        if (existing is not null)
            return existing.Id;

        var result = await StaffAccess.ProvisionAsync(scope.ServiceProvider, email, StockroomFixture.Password);
        Assert.True(result.Succeeded);
        return (await users.FindByEmailAsync(email))!.Id;
    }

    private static Dictionary<string, string> Inputs(Guid operationId, string requester, string quantity,
        string deadline = "2026-12-09T11:00") => new()
        {
            ["Input.OperationId"] = operationId.ToString(),
            ["Input.RequesterName"] = requester,
            ["Input.Quantity"] = quantity,
            ["Input.Deadline"] = deadline
        };

    private static Task<HttpResponseMessage> CreateAsync(HttpClient client, int itemId, Dictionary<string, string> input) =>
        StockroomHttp.PostFormAsync(client, $"/Reservations/Create?itemId={itemId}", input);

    private static async Task<HttpResponseMessage> CloseAsync(HttpClient client, int id, string action)
    {
        var path = $"/Reservations/Details?id={id}";
        var token = System.Text.RegularExpressions.Regex.Match(await client.GetStringAsync(path),
            "name=\"__RequestVerificationToken\"[^>]+value=\"([^\"]+)\"");
        Assert.True(token.Success);
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value)
        });
        return await client.PostAsync($"{path}&handler={action}", content);
    }

    private async Task<int> AddItemAsync(string name, int onHand)
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var item = new Item { Name = name, Sku = Guid.NewGuid().ToString("N"), ShelfLocation = "A1", OnHand = onHand };
        db.Items.Add(item);
        await db.SaveChangesAsync();
        return item.Id;
    }

    private async Task<int> AddHoldAsync(int itemId, string requester, int quantity, DateTimeOffset deadline)
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var hold = new Reservation
        {
            ItemId = itemId,
            RequesterName = requester,
            Quantity = quantity,
            DeadlineUtc = deadline,
            Status = ReservationStatus.Open,
            CreatedByStaffId = database.StaffId,
            CreatedAtUtc = Now
        };
        db.Reservations.Add(hold);
        await db.SaveChangesAsync();
        return hold.Id;
    }

    private async Task<Reservation> FindHoldAsync(int itemId)
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<StockroomDbContext>().Reservations
            .SingleAsync(reservation => reservation.ItemId == itemId);
    }

    private async Task<ItemBalance> ReadBalanceAsync(int itemId)
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<StockroomDbContext>().Items
            .Where(item => item.Id == itemId).WithBalances().SingleAsync()).Balance;
    }

    private async Task<long> RevisionAsync(int itemId)
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<StockroomDbContext>().Items
            .Where(item => item.Id == itemId).Select(item => item.StockRevision).SingleAsync();
    }

    private async Task<int> MovementCountAsync(int itemId)
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<StockroomDbContext>().StockMovements
            .CountAsync(movement => movement.ItemId == itemId);
    }

    private async Task<HttpResponseMessage[]> OverlapAsync(
        int itemId, Func<Task<HttpResponseMessage>> firstPost, Func<Task<HttpResponseMessage>> secondPost)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await using var scope = database.App.Services.CreateAsyncScope();
        await using var observerScope = database.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var observer = observerScope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        await db.Database.OpenConnectionAsync(timeout.Token);
        await observer.Database.OpenConnectionAsync(timeout.Token);
        var pid = ((NpgsqlConnection)db.Database.GetDbConnection()).ProcessID;
        await using var gate = await db.Database.BeginTransactionAsync(timeout.Token);
        await db.Database.ExecuteSqlAsync($"SELECT * FROM inventory.\"Items\" WHERE \"Id\" = {itemId} FOR UPDATE", timeout.Token);
        var first = firstPost();
        await WaitForBlockedAsync(1, first);
        var requests = Task.WhenAll(first, secondPost());
        await WaitForBlockedAsync(2, requests);
        await gate.RollbackAsync();
        return await requests.WaitAsync(timeout.Token);

        async Task WaitForBlockedAsync(int count, Task activeRequests)
        {
            // A waiting request can itself be blocking another request to the same row.
            while (await observer.Database.SqlQuery<int>($"""
                WITH RECURSIVE waiting(pid) AS (
                    SELECT {pid}
                    UNION
                    SELECT activity.pid FROM pg_stat_activity activity
                    JOIN waiting ON waiting.pid = ANY(pg_blocking_pids(activity.pid))
                )
                SELECT (count(*) - 1)::int AS "Value" FROM waiting
                """).SingleAsync(timeout.Token) < count)
            {
                Assert.False(activeRequests.IsCompleted);
                await Task.Delay(25, timeout.Token);
            }
        }
    }

    private static void AssertOrder(string html, params string[] values)
    {
        var offset = 0;
        foreach (var value in values)
        {
            var index = html.IndexOf(value, offset, StringComparison.Ordinal);
            Assert.True(index >= 0, $"Expected {value} after offset {offset}.");
            offset = index + value.Length;
        }
    }

    private static ItemBalance Balance(int onHand, long reserved, long available, long shortage = 0) =>
        new() { OnHand = onHand, Reserved = reserved, Available = available, Shortage = shortage };

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FailCommit : DbTransactionInterceptor
    {
        public bool Enabled { get; set; }
        public bool Triggered { get; private set; }

        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (Enabled)
            {
                Triggered = true;
                throw new InvalidOperationException("Injected failure before pickup commit.");
            }

            return ValueTask.FromResult(result);
        }
    }

    private sealed class GateOperationInserts : DbCommandInterceptor
    {
        private int arrivals;
        private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (!command.CommandText.Contains("""INSERT INTO inventory."SuccessfulOperations" """.TrimEnd(), StringComparison.Ordinal))
                return result;

            if (Interlocked.Increment(ref arrivals) == 2)
                ready.SetResult();

            await ready.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            return result;
        }
    }
}

using InventoryReservation.Tests.Fixtures;
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace InventoryReservation.Tests.Persistence;

public sealed class InventoryRulesTests(StockroomFixture database) : IClassFixture<StockroomFixture>
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Balances_IncludeEveryOpenHoldAndClampAvailability()
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var item = NewItem("BALANCE", 5);
        db.Add(item);
        await db.SaveChangesAsync();

        var upcoming = Hold(item.Id, 1, Now.AddDays(1));
        var overdue = Hold(item.Id, 2, Now.AddDays(-1));
        var closed = Hold(item.Id, 2, Now.AddDays(-1));
        closed.Status = ReservationStatus.Cancelled;
        closed.ClosedByStaffId = database.StaffId;
        closed.ClosedAtUtc = Now;
        db.AddRange(upcoming, overdue, closed);
        await db.SaveChangesAsync();

        var query = db.Items.Where(value => value.Id == item.Id).WithBalances();
        Assert.Equal(new ItemBalance { OnHand = 5, Reserved = 3, Available = 2 }, (await query.SingleAsync()).Balance);
        item.OnHand = 2;
        await db.SaveChangesAsync();
        Assert.Equal(new ItemBalance { OnHand = 2, Reserved = 3, Shortage = 1 }, (await query.SingleAsync()).Balance);
    }

    [Fact]
    public async Task Deadline_RoundTripsUtcAndIsOverdueOnlyAfterItPasses()
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var clock = new StockroomClock(new FixedClock(Now), TimeZoneInfo.FindSystemTimeZoneById("Asia/Bangkok"));
        Assert.True(clock.TryToUtc(new DateTime(2026, 12, 9, 10, 0, 0), out var deadline));
        Assert.Equal(Now, deadline);
        Assert.Equal(TimeSpan.Zero, deadline.Offset);

        var item = NewItem("DEADLINE", 1);
        db.Add(item);
        await db.SaveChangesAsync();
        var hold = Hold(item.Id, 1, deadline);
        db.Add(hold);
        await db.SaveChangesAsync();

        var saved = await db.Reservations.AsNoTracking().SingleAsync(reservation => reservation.Id == hold.Id);
        Assert.Equal(10, clock.ToLocal(saved.DeadlineUtc).Hour);
        Assert.False(saved.IsOverdue(clock.UtcNow.AddSeconds(-1)));
        Assert.False(saved.IsOverdue(clock.UtcNow));
        Assert.True(saved.IsOverdue(clock.UtcNow.AddSeconds(1)));
        Assert.Equal(1L, (await db.Items.Where(value => value.Id == item.Id).WithBalances().SingleAsync()).Balance.Reserved);
    }

    [Fact]
    public async Task Save_RejectsInvalidQuantitiesDuplicateSkuAndMissingItem()
    {
        await using var scope = database.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var item = NewItem("CHECK", 0, 0);
        db.AddRange(item, NewItem("NO-THRESHOLD", 0));
        await db.SaveChangesAsync();

        await RejectAsync(NewItem("CHECK", 1), PostgresErrorCodes.UniqueViolation);
        await RejectAsync(NewItem("BAD-STOCK", -1), PostgresErrorCodes.CheckViolation);
        await RejectAsync(NewItem("BAD-POINT", 1, -1), PostgresErrorCodes.CheckViolation);
        await RejectAsync(Hold(item.Id, 0, Now), PostgresErrorCodes.CheckViolation);
        await RejectAsync(Hold(int.MaxValue, 1, Now), PostgresErrorCodes.ForeignKeyViolation);

        async Task RejectAsync(object entity, string expectedCode)
        {
            db.Add(entity);
            var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(expectedCode, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
            db.ChangeTracker.Clear();
        }
    }

    [Fact]
    public async Task ItemLock_SerializesWritesPerItemAndRollsBackFailure()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = timeout.Token;
        await using var first = database.App.Services.CreateAsyncScope();
        await using var second = database.App.Services.CreateAsyncScope();
        await using var independent = database.App.Services.CreateAsyncScope();
        var firstDb = first.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var secondDb = second.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var observer = independent.ServiceProvider.GetRequiredService<StockroomDbContext>();
        var itemA = NewItem("LOCK-A", 5);
        var itemB = NewItem("LOCK-B", 5);
        firstDb.AddRange(itemA, itemB);
        await firstDb.SaveChangesAsync(token);
        await secondDb.Database.OpenConnectionAsync(token);
        var blockedPid = ((NpgsqlConnection)secondDb.Database.GetDbConnection()).ProcessID;

        var hasLock = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failing = first.ServiceProvider.GetRequiredService<ItemWriteTransaction>().RunAsync(itemA.Id, async (item, ct) =>
        {
            Assert.Equal(System.Data.IsolationLevel.ReadCommitted,
                firstDb.Database.CurrentTransaction!.GetDbTransaction().IsolationLevel);
            item.OnHand = 4;
            item.StockRevision++;
            firstDb.StockMovements.Add(new StockMovement
            {
                ItemId = item.Id,
                Action = StockMovementAction.ShelfCount,
                QuantityChange = -1,
                StaffId = database.StaffId,
                RecordedAtUtc = Now
            });
            await firstDb.SaveChangesAsync(ct);
            hasLock.SetResult();
            await finish.Task.WaitAsync(ct);
            throw new InvalidOperationException("Injected failure before commit");
        }, token);

        Task<CommandOutcome>? waiting = null;
        try
        {
            await hasLock.Task.WaitAsync(token);
            waiting = second.ServiceProvider.GetRequiredService<ItemWriteTransaction>().RunAsync(itemA.Id, (item, _) =>
            {
                Assert.Equal(5, item.OnHand);
                Assert.Equal(0, item.StockRevision);
                item.StockRevision++;
                return Task.FromResult(new CommandOutcome(CommandStatus.Conflict));
            }, token);

            while (await observer.Database.SqlQuery<int>(
                $"""SELECT cardinality(pg_blocking_pids({blockedPid})) AS "Value" """).SingleAsync(token) == 0)
                await Task.Delay(20, token);

            Assert.False(waiting.IsCompleted);
            var result = await independent.ServiceProvider.GetRequiredService<ItemWriteTransaction>().RunAsync(
                itemB.Id, (item, _) =>
                {
                    item.StockRevision++;
                    return Task.FromResult(new CommandOutcome(CommandStatus.Saved));
                }, token);
            Assert.Equal(CommandStatus.Saved, result.Status);
        }
        finally
        {
            finish.TrySetResult();
            await Assert.ThrowsAsync<InvalidOperationException>(() => failing);
            if (waiting is not null)
                Assert.Equal(CommandStatus.Conflict, (await waiting).Status);
        }

        Assert.Equal(CommandStatus.NotFound, (await independent.ServiceProvider.GetRequiredService<ItemWriteTransaction>()
            .RunAsync(int.MaxValue, (_, _) => throw new InvalidOperationException("Unknown item reached the callback"), token)).Status);
        Assert.False(await observer.StockMovements.AnyAsync(movement => movement.ItemId == itemA.Id, token));
        Assert.Equal(0, await observer.Items.Where(item => item.Id == itemA.Id).Select(item => item.StockRevision).SingleAsync(token));
        Assert.Equal(1, await observer.Items.Where(item => item.Id == itemB.Id).Select(item => item.StockRevision).SingleAsync(token));
    }

    private static Item NewItem(string sku, int onHand, int? reorderPoint = null) =>
        new() { Sku = sku, Name = sku, ShelfLocation = "A1", OnHand = onHand, ReorderPoint = reorderPoint };

    private Reservation Hold(int itemId, int quantity, DateTimeOffset deadline) => new()
    {
        ItemId = itemId,
        RequesterName = "Casey",
        Quantity = quantity,
        DeadlineUtc = deadline,
        CreatedByStaffId = database.StaffId,
        CreatedAtUtc = Now
    };

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

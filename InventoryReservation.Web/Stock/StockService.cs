using System.Data;
using System.Text.Json;
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InventoryReservation.Web.Stock;

public sealed class StockService(StockroomDbContext db, ItemWriteTransaction itemWrites, StockroomClock clock)
{
    public Task<ItemStock?> FindAsync(int itemId, CancellationToken cancellationToken) =>
        db.Items.AsNoTracking().Where(item => item.Id == itemId).WithBalances().SingleOrDefaultAsync(cancellationToken);

    public async Task<(ItemStock Item, IReadOnlyList<StockHistoryEntry> Movements)?> HistoryAsync(
        int itemId, CancellationToken cancellationToken, int? limit = null)
    {
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        if (await FindAsync(itemId, cancellationToken) is not { } item)
            return null;

        var query = from movement in db.StockMovements
                    join user in db.Users on movement.StaffId equals user.Id
                    where movement.ItemId == itemId
                    orderby movement.RecordedAtUtc descending, movement.Id descending
                    select new StockHistoryEntry(movement.Id, movement.Action, movement.QuantityChange,
                        user.UserName ?? movement.StaffId, movement.RecordedAtUtc, movement.Reason, movement.ReservationId);
        if (limit is { } maximum)
            query = query.Take(maximum);

        var movements = await query.ToListAsync(cancellationToken);
        await snapshot.CommitAsync(cancellationToken);
        return (item, movements);
    }

    public async Task<CommandOutcome> ReceiveAsync(int itemId, Guid operationId, StockInput input, string staffId,
        CancellationToken cancellationToken)
    {
        try
        {
            return await itemWrites.RunAsync(itemId, async (item, token) =>
            {
                var prior = await FindOperationAsync(operationId, token);
                if (prior is not null)
                    return Replay(prior, itemId, input, staffId);

                var errors = Validate(input, minimum: 1);
                if (operationId == Guid.Empty)
                    errors[nameof(operationId)] = "Reopen the receipt form before recording stock.";
                if (input.Quantity > int.MaxValue - item.OnHand)
                    errors[nameof(input.Quantity)] = "These units would exceed the maximum on-hand quantity.";
                if (errors.Count != 0)
                    return new(CommandStatus.InvalidInput, FieldErrors: errors);

                var savedInput = input with { Reason = input.Reason!.Trim() };
                var now = clock.UtcNow;
                var result = await SaveMovementAsync(item, item.OnHand + savedInput.Quantity!.Value,
                    StockMovementAction.Receipt, savedInput.Reason, staffId, now, token);

                db.SuccessfulOperations.Add(new SuccessfulOperation
                {
                    Id = operationId, ItemId = itemId, StaffId = staffId, Action = OperationAction.ReceiveStock,
                    SavedInput = JsonSerializer.Serialize(savedInput), SavedOutcome = JsonSerializer.Serialize(result),
                    SavedAtUtc = now
                });
                return result;
            }, cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "PK_SuccessfulOperations"
        })
        {
            // Another item write may have claimed the ID. Read the winner after rollback.
            var prior = await FindOperationAsync(operationId, cancellationToken);
            if (prior is null)
                throw;

            return Replay(prior, itemId, input, staffId);
        }
    }

    public Task<CommandOutcome> CountAsync(int itemId, long? expectedRevision, StockInput input, string staffId,
        CancellationToken cancellationToken) => itemWrites.RunAsync(itemId, async (item, token) =>
    {
        var errors = Validate(input, minimum: 0);
        if (expectedRevision is null or < 0)
            errors[nameof(expectedRevision)] = "Reopen the shelf count form before saving a count.";
        if (errors.Count != 0)
            return new(CommandStatus.InvalidInput, FieldErrors: errors);

        if (item.StockRevision != expectedRevision)
        {
            var current = (await FindAsync(itemId, token))!;
            return new(CommandStatus.Conflict, CurrentBalance: current.Balance, CurrentRevision: current.StockRevision);
        }

        return await SaveMovementAsync(item, input.Quantity!.Value, StockMovementAction.ShelfCount,
            input.Reason!.Trim(), staffId, clock.UtcNow, token);
    }, cancellationToken);

    private async Task<CommandOutcome> SaveMovementAsync(Item item, int newOnHand, StockMovementAction action,
        string reason, string staffId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var movement = new StockMovement
        {
            ItemId = item.Id, Action = action, QuantityChange = newOnHand - item.OnHand,
            StaffId = staffId, Reason = reason, RecordedAtUtc = now
        };
        item.OnHand = newOnHand;
        item.StockRevision++;
        db.StockMovements.Add(movement);

        // Generate the movement ID for the saved result without committing the item transaction.
        await db.SaveChangesAsync(cancellationToken);
        var saved = (await FindAsync(item.Id, cancellationToken))!;
        return new(CommandStatus.Saved, movement.Id, CurrentBalance: saved.Balance, CurrentRevision: saved.StockRevision);
    }

    private Task<SuccessfulOperation?> FindOperationAsync(Guid operationId, CancellationToken cancellationToken) =>
        db.SuccessfulOperations.AsNoTracking().SingleOrDefaultAsync(operation => operation.Id == operationId, cancellationToken);

    private static CommandOutcome Replay(SuccessfulOperation prior, int itemId, StockInput input, string staffId)
    {
        if (prior.Action == OperationAction.ReceiveStock && prior.ItemId == itemId && prior.StaffId == staffId &&
            JsonSerializer.Deserialize<StockInput>(prior.SavedInput) == (input with { Reason = input.Reason?.Trim() }))
            return JsonSerializer.Deserialize<CommandOutcome>(prior.SavedOutcome)!;

        return new(CommandStatus.Conflict, FieldErrors: new Dictionary<string, string>
        {
            ["operationId"] = "This receipt form was already used. Reopen the form to record another receipt."
        });
    }

    private static Dictionary<string, string> Validate(StockInput input, int minimum)
    {
        var errors = new Dictionary<string, string>();
        if (input.Quantity is null || input.Quantity < minimum)
            errors[nameof(input.Quantity)] = minimum == 0
                ? "Enter a whole number of units, zero or more."
                : "Enter a whole number of units greater than zero.";
        if (string.IsNullOrWhiteSpace(input.Reason))
            errors[nameof(input.Reason)] = minimum == 0 ? "Enter a reason." : "Enter a reason or reference.";
        else if (input.Reason.Trim().Length > StockInput.ReasonLength)
            errors[nameof(input.Reason)] = $"Use {StockInput.ReasonLength} characters or fewer.";
        return errors;
    }
}

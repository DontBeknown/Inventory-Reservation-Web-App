using System.ComponentModel.DataAnnotations;
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InventoryReservation.Web.Catalog;

public sealed class CatalogService(StockroomDbContext db, StockroomClock clock, ItemWriteTransaction itemWrites)
{
    public Task<List<ItemStock>> SearchAsync(string? search, CancellationToken cancellationToken)
    {
        var items = db.Items.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var literal = search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            var pattern = $"%{literal}%";
            items = items.Where(item => EF.Functions.ILike(item.Sku, pattern, "\\")
                || EF.Functions.ILike(item.Name, pattern, "\\"));
        }

        return items.OrderBy(item => item.Name).ThenBy(item => item.Sku)
            .WithBalances().ToListAsync(cancellationToken);
    }

    public Task<List<ItemStock>> LowStockAsync(CancellationToken cancellationToken) =>
        db.Items.AsNoTracking().Where(item => item.ReorderPoint.HasValue).WithBalances()
            .Where(item => item.Balance.Available <= item.ReorderPoint)
            .OrderBy(item => item.Balance.Available).ThenBy(item => item.Name).ThenBy(item => item.Sku)
            .ToListAsync(cancellationToken);

    public Task<ItemStock?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Items.AsNoTracking().Where(item => item.Id == id).WithBalances().SingleOrDefaultAsync(cancellationToken);

    public Task<OpeningCountEntry?> OpeningCountAsync(int id, CancellationToken cancellationToken) =>
        (from movement in db.StockMovements
         join staff in db.Users on movement.StaffId equals staff.Id
         where movement.ItemId == id && movement.Action == StockMovementAction.OpeningCount
         select new OpeningCountEntry(movement.QuantityChange, staff.UserName ?? staff.Id, movement.RecordedAtUtc))
        .SingleOrDefaultAsync(cancellationToken);

    public async Task<CommandOutcome> CreateAsync(
        OpeningCountInput input, string staffId, CancellationToken cancellationToken)
    {
        if (Validate(input) is { } invalid)
            return invalid;

        var item = new Item
        {
            Sku = NormalizeSku(input.Sku),
            Name = input.Name.Trim(),
            ShelfLocation = input.ShelfLocation.Trim(),
            ReorderPoint = input.ReorderPoint,
            OnHand = input.OpeningCount!.Value,
            StockRevision = 1
        };
        var opening = new StockMovement
        {
            Item = item,
            Action = StockMovementAction.OpeningCount,
            QuantityChange = item.OnHand,
            StaffId = staffId,
            RecordedAtUtc = clock.UtcNow
        };

        db.StockMovements.Add(opening);
        try
        {
            // EF saves the item and its opening movement in one transaction.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception error)
        {
            db.Entry(opening).State = EntityState.Detached;
            db.Entry(item).State = EntityState.Detached;
            if (error is DbUpdateException updateError && IsDuplicateSku(updateError))
                return DuplicateSku();

            throw;
        }

        return new(CommandStatus.Saved, item.Id);
    }

    public async Task<CommandOutcome> EditAsync(int id, ItemInput input, CancellationToken cancellationToken)
    {
        if (Validate(input) is { } invalid)
            return invalid;

        try
        {
            return await itemWrites.RunAsync(id, (item, _) =>
            {
                item.Sku = NormalizeSku(input.Sku);
                item.Name = input.Name.Trim();
                item.ShelfLocation = input.ShelfLocation.Trim();
                item.ReorderPoint = input.ReorderPoint;
                return Task.FromResult(new CommandOutcome(CommandStatus.Saved, item.Id));
            }, cancellationToken);
        }
        catch (DbUpdateException error) when (IsDuplicateSku(error))
        {
            return DuplicateSku();
        }
    }

    private static string NormalizeSku(string sku) => sku.Trim().ToUpperInvariant();

    private static CommandOutcome? Validate(ItemInput input)
    {
        var results = new List<ValidationResult>();
        if (Validator.TryValidateObject(input, new ValidationContext(input), results, validateAllProperties: true))
            return null;

        return new(CommandStatus.InvalidInput, FieldErrors: results
            .SelectMany(result => result.MemberNames.Select(member => (Member: member, Error: result.ErrorMessage!)))
            .GroupBy(result => result.Member)
            .ToDictionary(group => group.Key, group => group.First().Error));
    }

    private static bool IsDuplicateSku(DbUpdateException error) =>
        error.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: InventoryModel.SkuIndex
        };

    private static CommandOutcome DuplicateSku() => new(CommandStatus.InvalidInput, FieldErrors:
        new Dictionary<string, string> { [nameof(ItemInput.Sku)] = "This SKU is already in the catalog." });
}

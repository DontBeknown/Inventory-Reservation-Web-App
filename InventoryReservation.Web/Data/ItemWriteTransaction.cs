using System.Data;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.EntityFrameworkCore;

namespace InventoryReservation.Web.Data;

public sealed class ItemWriteTransaction(StockroomDbContext db)
{
    public async Task<CommandOutcome> RunAsync(
        int itemId,
        Func<Item, CancellationToken, Task<CommandOutcome>> write,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);
        var committed = false;
        try
        {
            var locked = await db.Items
                .FromSql($"""SELECT * FROM inventory."Items" WHERE "Id" = {itemId} FOR UPDATE""")
                .AsNoTracking()
                .ToListAsync(cancellationToken);
            var current = locked.SingleOrDefault();
            if (current is null)
                return new(CommandStatus.NotFound);

            var item = db.Items.Local.FirstOrDefault(value => value.Id == itemId);
            if (item is null)
            {
                item = current;
                db.Items.Attach(item);
            }
            else
            {
                await db.Entry(item).ReloadAsync(cancellationToken);
            }

            var result = await write(item, cancellationToken);
            if (result.Status == CommandStatus.Saved)
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                committed = true;
            }

            return result;
        }
        finally
        {
            if (!committed)
                db.ChangeTracker.Clear();
        }
    }
}

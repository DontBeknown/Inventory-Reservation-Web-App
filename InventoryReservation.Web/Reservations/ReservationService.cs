using InventoryReservation.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace InventoryReservation.Web.Reservations;

public class ReservationService(InventoryDbContext db)
{
    public async Task<string?> ReserveAsync(int quantity)
    {
        var item = await db.InventoryItems
            .SingleAsync(item => item.Id == InventoryDbContext.DemoItemId);
        var error = ReservationRules.GetError(item.AvailableQuantity, quantity);
        if (error is not null)
        {
            return error;
        }

        item.AvailableQuantity -= quantity;
        db.Reservations.Add(new Reservation
        {
            InventoryItemId = item.Id,
            Quantity = quantity
        });

        try
        {
            await db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return "Stock changed. Check the available quantity and try again.";
        }
    }
}

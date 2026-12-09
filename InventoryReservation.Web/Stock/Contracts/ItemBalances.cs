using InventoryReservation.Web.Data;

namespace InventoryReservation.Web.Stock.Contracts;

public static class ItemBalances
{
    public static IQueryable<ItemStock> WithBalances(this IQueryable<Item> items) =>
        from item in items
        let reserved = item.Reservations.Where(hold => hold.Status == ReservationStatus.Open)
            .Sum(hold => (long?)hold.Quantity) ?? 0L
        select new ItemStock
        {
            Id = item.Id,
            Sku = item.Sku,
            Name = item.Name,
            ShelfLocation = item.ShelfLocation,
            ReorderPoint = item.ReorderPoint,
            StockRevision = item.StockRevision,
            Balance = new ItemBalance
            {
                OnHand = item.OnHand,
                Reserved = reserved,
                Available = Math.Max(0L, item.OnHand - reserved),
                Shortage = Math.Max(0L, reserved - item.OnHand)
            }
        };
}

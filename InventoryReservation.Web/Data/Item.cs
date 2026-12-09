namespace InventoryReservation.Web.Data;

public sealed class Item
{
    public int Id { get; set; }
    public required string Sku { get; set; }
    public required string Name { get; set; }
    public required string ShelfLocation { get; set; }
    public int? ReorderPoint { get; set; }
    public int OnHand { get; set; }
    public long StockRevision { get; set; }
    public ICollection<Reservation> Reservations { get; } = new List<Reservation>();
}

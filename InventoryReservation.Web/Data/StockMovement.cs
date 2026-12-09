namespace InventoryReservation.Web.Data;

public sealed class StockMovement
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public Item? Item { get; set; }
    public StockMovementAction Action { get; set; }
    public int QuantityChange { get; set; }
    public required string StaffId { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
    public string? Reason { get; set; }
    public int? ReservationId { get; set; }
}

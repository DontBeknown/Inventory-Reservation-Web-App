using InventoryReservation.Web.Data;

namespace InventoryReservation.Web.Stock;

public sealed record StockHistoryEntry(
    int Id, StockMovementAction Action, int QuantityChange, string StaffName,
    DateTimeOffset RecordedAtUtc, string? Reason, int? ReservationId)
{
    public string ActionLabel => Action switch
    {
        StockMovementAction.OpeningCount => "Opening count",
        StockMovementAction.ShelfCount => "Shelf count",
        _ => Action.ToString()
    };
}

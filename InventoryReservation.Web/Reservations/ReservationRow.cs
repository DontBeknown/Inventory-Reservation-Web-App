using InventoryReservation.Web.Stock.Contracts;

namespace InventoryReservation.Web.Reservations;

public sealed record ReservationRow
{
    public int Id { get; init; }
    public int ItemId { get; init; }
    public required string ItemName { get; init; }
    public required string ItemSku { get; init; }
    public required string RequesterName { get; init; }
    public int Quantity { get; init; }
    public DateTimeOffset DeadlineUtc { get; init; }
    public ReservationStatus Status { get; init; }
    public DateTimeOffset? ClosedAtUtc { get; init; }
    public string? ClosedBy { get; init; }

    public static string StatusLabel(ReservationStatus status) => status switch
    {
        ReservationStatus.PickedUp => "Picked up",
        ReservationStatus.Cancelled => "Cancelled",
        ReservationStatus.Released => "Released",
        _ => "Open"
    };
}

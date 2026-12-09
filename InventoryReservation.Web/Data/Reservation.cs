using InventoryReservation.Web.Stock.Contracts;

namespace InventoryReservation.Web.Data;

public sealed class Reservation
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public required string RequesterName { get; set; }
    public int Quantity { get; set; }
    public DateTimeOffset DeadlineUtc { get; set; }
    public ReservationStatus Status { get; set; }
    public required string CreatedByStaffId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string? ClosedByStaffId { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }

    public bool IsOverdue(DateTimeOffset now) => Status == ReservationStatus.Open && now > DeadlineUtc;
}

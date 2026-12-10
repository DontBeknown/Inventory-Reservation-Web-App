namespace InventoryReservation.Web.Reservations;

public sealed class CreateReservationInput
{
    public Guid OperationId { get; set; }
    public string RequesterName { get; set; } = "";
    public int? Quantity { get; set; }
    public DateTime? Deadline { get; set; }
}

namespace InventoryReservation.Web.Data;

public sealed class SuccessfulOperation
{
    public Guid Id { get; set; }
    public int ItemId { get; set; }
    public required string StaffId { get; set; }
    public OperationAction Action { get; set; }
    public required string SavedInput { get; set; }
    public required string SavedOutcome { get; set; }
    public DateTimeOffset SavedAtUtc { get; set; }
}

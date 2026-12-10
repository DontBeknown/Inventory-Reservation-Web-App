namespace InventoryReservation.Web.Stock;

public sealed record StockInput
{
    public const int ReasonLength = 500;

    public int? Quantity { get; init; }
    public string? Reason { get; init; }
}

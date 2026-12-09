namespace InventoryReservation.Web.Stock.Contracts;

public sealed record ItemBalance
{
    public int OnHand { get; init; }
    public long Reserved { get; init; }
    public long Available { get; init; }
    public long Shortage { get; init; }
}

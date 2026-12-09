namespace InventoryReservation.Web.Stock.Contracts;

public sealed record ItemStock
{
    public required int Id { get; init; }
    public required string Sku { get; init; }
    public required string Name { get; init; }
    public required string ShelfLocation { get; init; }
    public int? ReorderPoint { get; init; }
    public long StockRevision { get; init; }
    public required ItemBalance Balance { get; init; }
}

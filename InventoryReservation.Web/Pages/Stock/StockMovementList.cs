using InventoryReservation.Web.Stock;

namespace InventoryReservation.Web.Pages.Stock;

public sealed record StockMovementList(IReadOnlyList<StockHistoryEntry> Movements, string? Search, bool FromLowStock);

using InventoryReservation.Web.Catalog;
using InventoryReservation.Web.Data;
using InventoryReservation.Web.Stock;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages.Catalog;

public sealed class DetailsModel(CatalogService catalog, StockService stock, StockroomClock clock) : PageModel
{
    public ItemStock Item { get; private set; } = null!;
    public OpeningCountEntry? OpeningCount { get; private set; }
    public DateTimeOffset? OpeningLocalTime { get; private set; }
    public IReadOnlyList<StockHistoryEntry> Movements { get; private set; } = [];

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool FromLowStock { get; set; }

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        if (id <= 0 || await stock.HistoryAsync(id, cancellationToken, limit: 6) is not { } history)
            return NotFound();

        Item = history.Item;
        Movements = history.Movements.Where(movement => movement.Action != StockMovementAction.OpeningCount)
            .Take(5).ToList();
        OpeningCount = await catalog.OpeningCountAsync(id, cancellationToken);
        if (OpeningCount is { } opening)
            OpeningLocalTime = clock.ToLocal(opening.RecordedAtUtc);

        return Page();
    }
}

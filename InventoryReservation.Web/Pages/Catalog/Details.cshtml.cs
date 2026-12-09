using InventoryReservation.Web.Catalog;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages.Catalog;

public sealed class DetailsModel(CatalogService catalog, StockroomClock clock) : PageModel
{
    public ItemStock Item { get; private set; } = null!;
    public OpeningCountEntry? OpeningCount { get; private set; }
    public DateTimeOffset? OpeningLocalTime { get; private set; }

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool FromLowStock { get; set; }

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        if (id <= 0 || await catalog.FindAsync(id, cancellationToken) is not { } item)
            return NotFound();

        Item = item;
        OpeningCount = await catalog.OpeningCountAsync(id, cancellationToken);
        if (OpeningCount is { } opening)
            OpeningLocalTime = clock.ToLocal(opening.RecordedAtUtc);

        return Page();
    }
}

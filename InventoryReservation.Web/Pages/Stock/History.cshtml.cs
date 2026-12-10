using InventoryReservation.Web.Stock;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages.Stock;

public sealed class HistoryModel(StockService stock, StockroomClock clock) : PageModel
{
    public ItemStock Item { get; private set; } = null!;
    public IReadOnlyList<StockHistoryEntry> Movements { get; private set; } = [];
    public string TimeZoneId => clock.TimeZoneId;
    public DateTimeOffset LocalTime(DateTimeOffset time) => clock.ToLocal(time);

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool FromLowStock { get; set; }

    public async Task<IActionResult> OnGetAsync([FromQuery] int itemId, CancellationToken cancellationToken)
    {
        if (itemId <= 0 || await stock.HistoryAsync(itemId, cancellationToken) is not { } history)
            return NotFound();

        Item = history.Item;
        Movements = history.Movements;
        return Page();
    }
}

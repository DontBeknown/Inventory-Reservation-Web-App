using System.Globalization;
using InventoryReservation.Web.Reservations;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages.Reservations;

public sealed class IndexModel(ReservationQueries queries, StockroomClock clock) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? ItemId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? View { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Sort { get; set; }

    public ItemStock? FilteredItem { get; private set; }
    public bool Closed => View == "closed";
    public string SortKey => Sort ?? "deadline";
    public List<ReservationRow> Overdue { get; private set; } = [];
    public List<ReservationRow> Upcoming { get; private set; } = [];
    public List<ReservationRow> ClosedRows { get; private set; } = [];
    public string TimeZoneId => clock.TimeZoneId;

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return NotFound();

        if (ItemId is { } itemId)
        {
            FilteredItem = await queries.FindItemAsync(itemId, cancellationToken);
            if (FilteredItem is null)
                return NotFound();
        }

        var column = Sort?.TrimStart('-');
        if (column is not ("id" or "requester" or "item" or "quantity" or "deadline")
            && !(Closed && column is "status" or "closer" or "closed"))
            Sort = "deadline";

        var now = clock.UtcNow;
        var rows = await queries.ListAsync(ItemId, Closed, Search, SortKey, cancellationToken);
        if (Closed)
            ClosedRows = rows;
        else
        {
            Overdue = rows.Where(row => row.DeadlineUtc < now).ToList();
            Upcoming = rows.Where(row => row.DeadlineUtc >= now).ToList();
        }
        return Page();
    }

    public string DisplayTime(DateTimeOffset utc) =>
        clock.ToLocal(utc).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    public string? SortDirection(string column) =>
        SortKey == column ? "ascending" : SortKey == $"-{column}" ? "descending" : null;
}

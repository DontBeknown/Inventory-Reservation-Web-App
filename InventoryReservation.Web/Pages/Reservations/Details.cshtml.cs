using System.Globalization;
using System.Security.Claims;
using InventoryReservation.Web.Reservations;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages.Reservations;

public sealed class DetailsModel(ReservationQueries queries, ReservationService service, StockroomClock clock) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public int Id { get; set; }

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? ItemId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? View { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Sort { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? CatalogSearch { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool FromLowStock { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? HistoryMovementId { get; set; }

    public ReservationDetails Details { get; private set; } = null!;
    public bool Overdue { get; private set; }
    public string TimeZoneId => clock.TimeZoneId;

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken) =>
        await LoadAsync(cancellationToken) ? Page() : NotFound();

    public Task<IActionResult> OnPostPickupAsync(CancellationToken cancellationToken) =>
        CloseAsync(ReservationStatus.PickedUp, cancellationToken);

    public Task<IActionResult> OnPostCancelAsync(CancellationToken cancellationToken) =>
        CloseAsync(ReservationStatus.Cancelled, cancellationToken);

    public Task<IActionResult> OnPostReleaseAsync(CancellationToken cancellationToken) =>
        CloseAsync(ReservationStatus.Released, cancellationToken);

    public string DisplayTime(DateTimeOffset utc) =>
        clock.ToLocal(utc).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private async Task<IActionResult> CloseAsync(ReservationStatus status, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return NotFound();

        var staffId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (staffId is null)
            return Forbid();

        var result = await service.CloseAsync(Id, status, staffId, cancellationToken);
        if (result.Status == CommandStatus.Saved)
        {
            TempData["ReservationNotice"] = status switch
            {
                ReservationStatus.PickedUp => "Pickup confirmed.",
                ReservationStatus.Cancelled => "Reservation cancelled.",
                _ => "Reservation released."
            };
            return RedirectToPage(InventoryRoutes.ReservationDetails, new
            {
                id = Id, q = Search, itemId = ItemId, view = View, sort = Sort,
                catalogSearch = CatalogSearch, fromLowStock = FromLowStock
            });
        }

        if (result.Status == CommandStatus.NotFound || !await LoadAsync(cancellationToken))
            return NotFound();

        var message = result.Status == CommandStatus.AlreadyClosed
            ? $"This reservation is already closed. Status: {ReservationRow.StatusLabel(result.FinalStatus!.Value)}."
            : status switch
            {
                ReservationStatus.PickedUp => $"Pickup requires all {Details.Hold.Quantity} reserved units. There were {result.CurrentBalance!.OnHand} on hand when pickup was attempted.",
                ReservationStatus.Released => "Release is available after the pickup deadline.",
                _ => "This reservation could not be closed."
            };
        ModelState.AddModelError(string.Empty, message);
        return Page();
    }

    private async Task<bool> LoadAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return false;

        var details = await queries.FindDetailsAsync(Id, cancellationToken);
        if (details is null)
            return false;

        Details = details;
        Overdue = details.Hold.IsOverdue(clock.UtcNow);
        return true;
    }
}

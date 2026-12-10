using System.Globalization;
using System.Security.Claims;
using InventoryReservation.Web.Reservations;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages.Reservations;

public sealed class CreateModel(ReservationQueries queries, ReservationService service, StockroomClock clock) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public int ItemId { get; set; }

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool FromLowStock { get; set; }

    [BindProperty]
    public ReservationForm Input { get; set; } = new();

    public ItemStock Item { get; private set; } = null!;
    public string TimeZoneId => clock.TimeZoneId;

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var item = await queries.FindItemAsync(ItemId, cancellationToken);
        if (item is null)
            return NotFound();

        Item = item;
        Input.OperationId = Guid.NewGuid();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var item = await queries.FindItemAsync(ItemId, cancellationToken);
        if (item is null)
            return NotFound();

        Item = item;
        var staffId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (staffId is null)
            return Forbid();

        int? quantity = int.TryParse(Input.Quantity, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedQuantity)
            ? parsedQuantity : null;
        DateTime? deadline = null;
        if (!string.IsNullOrWhiteSpace(Input.Deadline))
        {
            if (DateTime.TryParseExact(Input.Deadline, ["yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDeadline))
                deadline = parsedDeadline;
            else
                ModelState.AddModelError("Input.Deadline", "Enter a valid pickup deadline.");
        }

        if (!ModelState.IsValid)
            return Page();

        var result = await service.CreateAsync(ItemId, new CreateReservationInput
        {
            OperationId = Input.OperationId,
            RequesterName = Input.RequesterName ?? "",
            Quantity = quantity,
            Deadline = deadline
        }, staffId, cancellationToken);

        if (result.Status == CommandStatus.NotFound)
            return NotFound();

        if (result.Status == CommandStatus.Saved)
        {
            TempData["ReservationNotice"] = $"Reservation #{result.RecordId} saved.";
            return RedirectToPage(InventoryRoutes.ReservationDetails,
                new { id = result.RecordId, itemId = ItemId, catalogSearch = Search, fromLowStock = FromLowStock });
        }

        if (result.Status == CommandStatus.Conflict)
        {
            Item = Item with { Balance = result.CurrentBalance! };
            ModelState.AddModelError("Input.Quantity", $"There are {Item.Balance.Available} units available now. Review the quantity and try again.");
        }

        if (result.FieldErrors is { } errors)
        {
            foreach (var error in errors)
            {
                if (error.Key == nameof(Input.OperationId))
                {
                    Input.OperationId = Guid.NewGuid();
                    ModelState.Remove("Input.OperationId");
                    ModelState.AddModelError(string.Empty, error.Value);
                }
                else
                    ModelState.AddModelError($"Input.{error.Key}", error.Value);
            }
        }

        return Page();
    }

    public sealed class ReservationForm
    {
        public Guid OperationId { get; set; }
        public string? RequesterName { get; set; }
        public string? Quantity { get; set; }
        public string? Deadline { get; set; }
    }
}

using System.Security.Claims;
using InventoryReservation.Web.Stock;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages.Stock;

public abstract class StockWritePage(StockService stock) : PageModel
{
    public abstract bool IsReceipt { get; }
    public ItemStock Item { get; private set; } = null!;
    public bool RequiresReview { get; private set; }

    [BindProperty]
    public StockInput Input { get; set; } = new();

    [BindProperty]
    public Guid OperationId { get; set; }

    [BindProperty]
    public long? ExpectedRevision { get; set; }

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool FromLowStock { get; set; }

    public async Task<IActionResult> OnGetAsync([FromQuery] int itemId, CancellationToken cancellationToken)
    {
        if (itemId <= 0 || await stock.FindAsync(itemId, cancellationToken) is not { } item)
            return NotFound();

        Item = item;
        OperationId = Guid.NewGuid();
        ExpectedRevision = item.StockRevision;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync([FromQuery] int itemId, CancellationToken cancellationToken)
    {
        var staffId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (staffId is null)
            return Forbid();
        if (itemId <= 0 || await stock.FindAsync(itemId, cancellationToken) is not { } item)
            return NotFound();

        Item = item;
        if (!ModelState.IsValid)
            return Page();

        var result = IsReceipt
            ? await stock.ReceiveAsync(itemId, OperationId, Input, staffId, cancellationToken)
            : await stock.CountAsync(itemId, ExpectedRevision, Input, staffId, cancellationToken);
        if (result.Status == CommandStatus.NotFound)
            return NotFound();

        if (result.Status == CommandStatus.Saved)
        {
            var balance = result.CurrentBalance!;
            var action = IsReceipt ? "receipt" : "shelf count";
            var notice = $"{(IsReceipt ? "Receipt" : "Shelf count")} saved. On hand after {action} was {balance.OnHand}.";
            if (balance.Shortage > 0)
                notice += $" Shortage after {action} was {balance.Shortage}.";

            TempData["StockNotice"] = notice;
            TempData["StockMovementId"] = result.RecordId;
            return RedirectToPage(InventoryRoutes.History, pageHandler: null,
                new { itemId, q = Search, fromLowStock = FromLowStock }, $"movement-{result.RecordId}");
        }

        if (result.Status == CommandStatus.Conflict)
        {
            Response.StatusCode = StatusCodes.Status409Conflict;
            if (result.CurrentBalance is { } balance && result.CurrentRevision is { } revision)
            {
                Item = Item with { Balance = balance, StockRevision = revision };
                RequiresReview = true;
                ModelState.Remove(nameof(ExpectedRevision));
                ExpectedRevision = revision;
            }
        }

        if (result.FieldErrors is { } errors)
        {
            foreach (var error in errors)
            {
                var key = error.Key is nameof(StockInput.Quantity) or nameof(StockInput.Reason)
                    ? $"Input.{error.Key}"
                    : string.Empty;
                ModelState.AddModelError(key, error.Value);
            }
        }
        return Page();
    }
}

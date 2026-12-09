using System.Security.Claims;
using InventoryReservation.Web.Catalog;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages.Catalog;

public sealed class CreateModel(CatalogService catalog) : PageModel
{
    [BindProperty]
    public OpeningCountInput Input { get; set; } = new();

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Search { get; set; }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return Page();

        var staffId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (staffId is null)
            return Forbid();

        var result = await catalog.CreateAsync(Input, staffId, cancellationToken);
        if (result.Status == CommandStatus.Saved)
        {
            TempData["CatalogNotice"] = "Item added and opening count recorded.";
            return RedirectToPage(InventoryRoutes.ItemDetails, new { id = result.RecordId, q = Search });
        }

        foreach (var error in result.FieldErrors!)
            ModelState.AddModelError($"Input.{error.Key}", error.Value);

        return Page();
    }
}

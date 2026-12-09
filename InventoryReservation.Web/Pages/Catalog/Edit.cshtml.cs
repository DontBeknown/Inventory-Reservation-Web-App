using InventoryReservation.Web.Catalog;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages.Catalog;

public sealed class EditModel(CatalogService catalog) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public int Id { get; set; }

    [BindProperty]
    public ItemInput Input { get; set; } = new();

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool FromLowStock { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (Id <= 0 || await catalog.FindAsync(Id, cancellationToken) is not { } item)
            return NotFound();

        Input = new()
        {
            Sku = item.Sku,
            Name = item.Name,
            ShelfLocation = item.ShelfLocation,
            ReorderPoint = item.ReorderPoint
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (Id <= 0 || await catalog.FindAsync(Id, cancellationToken) is null)
            return NotFound();

        if (!ModelState.IsValid)
            return Page();

        var result = await catalog.EditAsync(Id, Input, cancellationToken);
        if (result.Status == CommandStatus.NotFound)
            return NotFound();

        if (result.Status == CommandStatus.Saved)
        {
            TempData["CatalogNotice"] = "Item details saved.";
            return RedirectToPage(InventoryRoutes.ItemDetails, new { id = Id, q = Search, fromLowStock = FromLowStock });
        }

        foreach (var error in result.FieldErrors!)
            ModelState.AddModelError($"Input.{error.Key}", error.Value);

        return Page();
    }
}

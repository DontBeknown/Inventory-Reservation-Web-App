using InventoryReservation.Web.Catalog;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages.Catalog;

public sealed class IndexModel(CatalogService catalog) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Search { get; set; }

    public IReadOnlyList<ItemStock> Items { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Items = await catalog.SearchAsync(Search, cancellationToken);
}

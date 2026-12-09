using InventoryReservation.Web.Catalog;
using InventoryReservation.Web.Stock.Contracts;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryReservation.Web.Pages.LowStock;

public sealed class IndexModel(CatalogService catalog) : PageModel
{
    public IReadOnlyList<ItemStock> Items { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Items = await catalog.LowStockAsync(cancellationToken);
}

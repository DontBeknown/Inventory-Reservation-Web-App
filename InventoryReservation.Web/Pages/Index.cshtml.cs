using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using InventoryReservation.Web.Reservations;
using InventoryReservation.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace InventoryReservation.Web.Pages;

public class IndexModel : PageModel
{
    public string ItemName { get; private set; } = "";
    public int AvailableQuantity { get; private set; } = 5;

    [BindProperty]
    public int? Quantity { get; set; }

    private readonly InventoryDbContext _db;
    private readonly ReservationService _reservations;

    public IndexModel(InventoryDbContext db, ReservationService reservations)
    {
        _db = db;
        _reservations = reservations;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (ModelState.IsValid && Quantity is int quantity)
        {
            var error = await _reservations.ReserveAsync(quantity);
            if (error is null)
            {
                return RedirectToPage();
            }

            ModelState.AddModelError(nameof(Quantity), error);
        }
        else if (ModelState.IsValid)
        {
            ModelState.AddModelError(nameof(Quantity), "Enter a whole number.");
        }

        await LoadItemAsync();
        return Page();
    }

    public Task OnGetAsync() => LoadItemAsync();

    private async Task LoadItemAsync()
    {
        var item = await _db.InventoryItems.AsNoTracking()
            .SingleAsync(item => item.Id == InventoryDbContext.DemoItemId);
        ItemName = item.Name;
        AvailableQuantity = item.AvailableQuantity;
    }
}


using System.ComponentModel.DataAnnotations;
using InventoryReservation.Web.Data;

namespace InventoryReservation.Web.Catalog;

public class ItemInput
{
    [Display(Name = "SKU"), Required, StringLength(InventoryModel.SkuLength)]
    public string Sku { get; set; } = "";

    [Required, StringLength(InventoryModel.NameLength)]
    public string Name { get; set; } = "";

    [Display(Name = "Shelf location"), Required, StringLength(InventoryModel.ShelfLocationLength)]
    public string ShelfLocation { get; set; } = "";

    [Display(Name = "Reorder point"), Range(0, int.MaxValue, ErrorMessage = "Enter a nonnegative whole number.")]
    public int? ReorderPoint { get; set; }
}

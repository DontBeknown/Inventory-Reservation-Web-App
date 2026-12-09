using System.ComponentModel.DataAnnotations;

namespace InventoryReservation.Web.Catalog;

public sealed class OpeningCountInput : ItemInput
{
    [Display(Name = "Verified opening count"), Required, Range(0, int.MaxValue, ErrorMessage = "Enter a nonnegative whole number.")]
    public int? OpeningCount { get; set; }
}

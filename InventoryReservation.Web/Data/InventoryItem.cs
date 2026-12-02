namespace InventoryReservation.Web.Data;

public class InventoryItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int AvailableQuantity { get; set; }
}
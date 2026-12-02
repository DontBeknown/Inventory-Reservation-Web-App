namespace InventoryReservation.Web.Data;

public class Reservation
{
    public int Id { get; set; }
    public int InventoryItemId { get; set; }
    public int Quantity { get; set; }
}
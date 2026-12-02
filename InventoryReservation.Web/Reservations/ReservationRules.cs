namespace InventoryReservation.Web.Reservations;

public static class ReservationRules
{
    public static string? GetError(int availableQuantity, int requestedQuantity)
    {
        if (requestedQuantity <= 0)
        {
            return "Please enter a positive number.";
        }

        if (requestedQuantity > availableQuantity)
        {
            return $"Only {availableQuantity} units are available.";
        }

        return null;
    }
}


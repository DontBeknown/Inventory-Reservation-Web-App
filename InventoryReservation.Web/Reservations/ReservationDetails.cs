using InventoryReservation.Web.Data;
using InventoryReservation.Web.Stock.Contracts;

namespace InventoryReservation.Web.Reservations;

public sealed record ReservationDetails(
    Reservation Hold, ItemStock Item, string CreatedBy, string? ClosedBy);

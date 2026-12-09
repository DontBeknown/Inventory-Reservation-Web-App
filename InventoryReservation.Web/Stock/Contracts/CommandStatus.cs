namespace InventoryReservation.Web.Stock.Contracts;

public enum CommandStatus
{
    Saved,
    InvalidInput,
    Conflict,
    AlreadyClosed,
    NotFound
}

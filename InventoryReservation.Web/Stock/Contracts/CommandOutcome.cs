namespace InventoryReservation.Web.Stock.Contracts;

public sealed record CommandOutcome(
    CommandStatus Status,
    int? RecordId = null,
    IReadOnlyDictionary<string, string>? FieldErrors = null,
    ItemBalance? CurrentBalance = null,
    long? CurrentRevision = null,
    ReservationStatus? FinalStatus = null);

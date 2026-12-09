namespace InventoryReservation.Web.Catalog;

public sealed record OpeningCountEntry(int Quantity, string StaffName, DateTimeOffset RecordedAtUtc);

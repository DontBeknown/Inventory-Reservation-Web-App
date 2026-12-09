namespace InventoryReservation.Web.Stock.Contracts;

public sealed class StockroomClock(TimeProvider timeProvider, TimeZoneInfo zone)
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
    public string TimeZoneId => zone.Id;

    public DateTimeOffset ToLocal(DateTimeOffset timestamp) => TimeZoneInfo.ConvertTime(timestamp, zone);

    public bool TryToUtc(DateTime localTime, out DateTimeOffset utcTime)
    {
        localTime = DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(localTime) || zone.IsAmbiguousTime(localTime))
        {
            utcTime = default;
            return false;
        }

        utcTime = TimeZoneInfo.ConvertTimeToUtc(localTime, zone);
        return true;
    }
}

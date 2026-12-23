namespace ModaFacil.Sales;

public sealed class StoreOptions
{
    public const string SectionName = "Store";
    public string TimeZoneId { get; set; } = "America/Porto_Velho";
    public string WhatsAppNumber { get; set; } = "5569992117425";

    public TimeZoneInfo GetTimeZone() => TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    public static DateTime CalculateEndOfDayUtc(DateTime utcNow, TimeZoneInfo timeZone)
    {
        var utc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone);
        var localEndOfDay = new DateTime(local.Year, local.Month, local.Day, 23, 59, 59, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(localEndOfDay, timeZone);
    }
}

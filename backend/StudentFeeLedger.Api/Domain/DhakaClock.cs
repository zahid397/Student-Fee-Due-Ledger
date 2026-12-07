namespace StudentFeeLedger.Api.Domain;

/// <summary>
/// Explicit Asia/Dhaka (UTC+06:00) calendar-day conversions independent of host OS timezone.
/// Bangladesh does not observe DST; fixed +06:00 offset is authoritative.
/// </summary>
public static class DhakaClock
{
    public static readonly TimeSpan DhakaOffset = TimeSpan.FromHours(6);

    public static DateTimeOffset ToDhaka(DateTimeOffset utcTimestamp)
    {
        return utcTimestamp.ToOffset(DhakaOffset);
    }

    /// <summary>
    /// Returns the inclusive start UTC and exclusive end UTC for a given Bangladesh calendar date (YYYY-MM-DD).
    /// Example: 2026-12-07 in Dhaka -> [2026-12-06T18:00:00Z, 2026-12-07T18:00:00Z).
    /// </summary>
    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetDhakaDayUtcRange(DateOnly dhakaDate)
    {
        var startDhaka = new DateTimeOffset(dhakaDate.Year, dhakaDate.Month, dhakaDate.Day, 0, 0, 0, DhakaOffset);
        var endDhaka = startDhaka.AddDays(1);
        return (startDhaka.ToUniversalTime(), endDhaka.ToUniversalTime());
    }

    public static DateOnly GetDhakaDate(DateTimeOffset timestamp)
    {
        var dhaka = timestamp.ToOffset(DhakaOffset);
        return DateOnly.FromDateTime(dhaka.DateTime);
    }

    public static DateOnly TodayInDhaka(DateTimeOffset? utcNow = null)
    {
        return GetDhakaDate(utcNow ?? DateTimeOffset.UtcNow);
    }
}

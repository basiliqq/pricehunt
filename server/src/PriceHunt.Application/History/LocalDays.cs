namespace PriceHunt.Application.History;

/// <summary>
/// Translates calendar days in the user's time zone into instants. A "day" in a filter is the user's day:
/// someone in Tel Aviv who searched at 00:30 expects to find that search under today, although in UTC it was yesterday.
/// </summary>
internal static class LocalDays
{
    /// <summary>
    /// Converts an inclusive range of calendar days into a half-open UTC interval: from the start of
    /// <paramref name="startDate"/> up to, but not including, the start of the day after <paramref name="endDate"/>.
    /// </summary>
    public static (DateTimeOffset? From, DateTimeOffset? Until) ToInterval(DateOnly? startDate, DateOnly? endDate, TimeZoneInfo zone) =>
        (startDate is { } start ? StartOfDay(start, zone) : null,
         endDate is { } end ? StartOfDay(end.AddDays(1), zone) : null);

    private static DateTimeOffset StartOfDay(DateOnly date, TimeZoneInfo zone)
    {
        var midnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);

        // Clocks went back across midnight, so it happens twice: the day starts at the earlier instant (the larger offset).
        if (zone.IsAmbiguousTime(midnight))
        {
            return new DateTimeOffset(midnight, zone.GetAmbiguousTimeOffsets(midnight).Max());
        }

        // If clocks jumped forward across midnight, that local time does not exist. GetUtcOffset then returns the
        // standard-time offset, which pins "midnight" to the instant of the jump: the first moment of that day.
        return new DateTimeOffset(midnight, zone.GetUtcOffset(midnight));
    }
}

using PriceHunt.Application.History;

namespace PriceHunt.UnitTests.History;

public sealed class LocalDaysTests
{
    [Fact]
    public void A_day_range_becomes_a_half_open_interval_that_includes_the_whole_last_day()
    {
        var (from, until) = LocalDays.ToInterval(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 3), TimeZoneInfo.Utc);

        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), from);
        Assert.Equal(new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero), until);
    }

    [Fact]
    public void Open_ended_bounds_stay_open()
    {
        var (from, until) = LocalDays.ToInterval(null, null, TimeZoneInfo.Utc);

        Assert.Null(from);
        Assert.Null(until);
    }

    [Fact]
    public void Days_are_the_users_days_not_utc_days()
    {
        // A fixed UTC+2 zone: the local day starts two hours before the UTC day does.
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test/Plus2", TimeSpan.FromHours(2), "UTC+2", "UTC+2");

        var (from, until) = LocalDays.ToInterval(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1), zone);

        Assert.Equal(new DateTimeOffset(2026, 11, 30, 22, 0, 0, TimeSpan.Zero), from);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 22, 0, 0, TimeSpan.Zero), until);
    }

    [Fact]
    public void A_day_whose_midnight_is_skipped_starts_at_the_clock_change()
    {
        // 00:00 on 1 March does not exist here: the clock jumps straight to 01:00.
        var zone = ZoneWithClockChangesAtMidnight();

        var (from, _) = LocalDays.ToInterval(new DateOnly(2026, 3, 1), null, zone);

        // 00:00 at the standard offset (-05:00) is the instant of the jump.
        Assert.Equal(new DateTimeOffset(2026, 3, 1, 5, 0, 0, TimeSpan.Zero), from);
    }

    [Fact]
    public void A_day_whose_midnight_happens_twice_starts_at_the_first_one()
    {
        // On 1 November the clock goes from 01:00 back to 00:00, so 00:00-01:00 happens twice.
        var zone = ZoneWithClockChangesAtMidnight();

        var (from, _) = LocalDays.ToInterval(new DateOnly(2026, 11, 1), null, zone);

        // The first midnight is still on daylight time (-04:00).
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 4, 0, 0, TimeSpan.Zero), from);
    }

    private static TimeZoneInfo ZoneWithClockChangesAtMidnight()
    {
        var daylightSaving = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            dateStart: DateTime.MinValue.Date,
            dateEnd: DateTime.MaxValue.Date,
            daylightDelta: TimeSpan.FromHours(1),
            daylightTransitionStart: TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0), month: 3, day: 1),
            daylightTransitionEnd: TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 1, 0, 0), month: 11, day: 1));

        return TimeZoneInfo.CreateCustomTimeZone(
            "Test/MidnightChanges", TimeSpan.FromHours(-5), "Midnight changes", "Standard", "Daylight", [daylightSaving]);
    }
}

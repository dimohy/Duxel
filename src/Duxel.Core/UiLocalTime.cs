namespace Duxel.Core;

/// <summary>Local wall time for clocks and calendars on the current device.</summary>
public static class UiLocalTime
{
    // The browser runtime omits the time zone database. Ask the host for the
    // offset at the sampled instant so an open tab follows DST and zone changes.
    internal static Func<double, int>? BrowserOffsetMinutes { get; set; }

    /// <summary>The current instant with the device's UTC offset.</summary>
    public static DateTimeOffset Now => At(DateTimeOffset.UtcNow);

    /// <summary>The local calendar date at midnight, with no time zone attached.</summary>
    public static DateTime Today => Now.Date;

    /// <summary>Display an instant with the device's UTC offset at that instant.</summary>
    public static DateTimeOffset At(DateTimeOffset instant) =>
        BrowserOffsetMinutes is { } offset
            ? instant.ToOffset(TimeSpan.FromMinutes(offset(instant.ToUnixTimeMilliseconds())))
            : instant.ToLocalTime();
}

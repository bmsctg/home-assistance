using System.Globalization;
using Microsoft.Extensions.Options;
using P1Watch.Alerting;
using P1Watch.Meter;

namespace P1Watch.Notifications;

/// <summary>Builds human-readable notifications. Times are shown in the container's time zone (TZ).</summary>
public sealed class AlertNotificationFactory(
    TimeProvider timeProvider,
    IOptions<AlertOptions> alertOptions,
    IOptions<MeterOptions> meterOptions)
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    private readonly AlertOptions _alert = alertOptions.Value;
    private readonly MeterOptions _meter = meterOptions.Value;

    /// <returns>A notification, or <see langword="null"/> when the decision requires none.</returns>
    public Notification? ForDecision(AlertDecision decision) => decision switch
    {
        AlertDecision.Raised raised => new Notification(
            Title: $"High power usage: {Kw(raised.CurrentW)} kW",
            Message: $"Usage has been above {Kw(_alert.TriggerKw * 1000)} kW since {LocalTime(raised.AboveSince)} " +
                     $"({FormatDuration(timeProvider.GetUtcNow() - raised.AboveSince)}). Current draw: {Kw(raised.CurrentW)} kW.",
            Severity: NotificationSeverity.Warning),

        AlertDecision.Cleared cleared => new Notification(
            Title: $"Power usage back to normal: {Kw(cleared.CurrentW)} kW",
            Message: $"Dropped below {Kw(_alert.ClearKw * 1000)} kW. The high-usage period started at " +
                     $"{LocalTime(cleared.EpisodeStartedAt)}, lasted {FormatDuration(cleared.Duration)} and peaked at {Kw(cleared.PeakW)} kW.",
            Severity: NotificationSeverity.Info),

        _ => null,
    };

    public Notification MeterOffline(DateTimeOffset failingSince) => new(
        Title: "P1 meter unreachable",
        Message: $"No readings from {_meter.BaseAddress.Host} since {LocalTime(failingSince)}. " +
                 "Check the meter's Wi-Fi and that the local API is still enabled.",
        Severity: NotificationSeverity.Warning);

    public static Notification MeterRecovered() => new(
        Title: "P1 meter reachable again",
        Message: "Readings have resumed; monitoring is active.",
        Severity: NotificationSeverity.Info);

    internal static string FormatDuration(TimeSpan duration) => duration switch
    {
        { TotalMinutes: < 1 } => "under 1 min",
        { TotalHours: < 1 } => $"{(int)duration.TotalMinutes} min",
        _ => $"{(int)duration.TotalHours} h {duration.Minutes:00} min",
    };

    private static string Kw(double watts) => (watts / 1000d).ToString("0.0", Culture);

    private string LocalTime(DateTimeOffset timestamp) =>
        TimeZoneInfo.ConvertTime(timestamp, timeProvider.LocalTimeZone).ToString("HH:mm", Culture);
}

using Microsoft.Extensions.Options;

namespace P1Watch.Meter;

public enum MeterHealthTransition
{
    None,
    WentOffline,
    Recovered,
}

/// <summary>
/// Debounces read failures so a single dropped Wi-Fi packet does not page anyone.
/// Reports <see cref="MeterHealthTransition.WentOffline"/> once, after failures have persisted
/// for <see cref="MeterOptions.OfflineAfter"/>, and <see cref="MeterHealthTransition.Recovered"/> on the next success.
/// Not thread-safe: owned by the single polling loop.
/// </summary>
public sealed class MeterHealthMonitor(IOptions<MeterOptions> options)
{
    private readonly TimeSpan _offlineAfter = options.Value.OfflineAfter;
    private bool _offlineReported;

    public DateTimeOffset? FailingSince { get; private set; }

    public MeterHealthTransition RecordFailure(DateTimeOffset at)
    {
        FailingSince ??= at;

        if (_offlineReported || at - FailingSince.Value < _offlineAfter)
        {
            return MeterHealthTransition.None;
        }

        _offlineReported = true;
        return MeterHealthTransition.WentOffline;
    }

    public MeterHealthTransition RecordSuccess()
    {
        var wasReportedOffline = _offlineReported;
        FailingSince = null;
        _offlineReported = false;

        return wasReportedOffline ? MeterHealthTransition.Recovered : MeterHealthTransition.None;
    }
}

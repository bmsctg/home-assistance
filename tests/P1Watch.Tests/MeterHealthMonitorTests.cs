using Microsoft.Extensions.Options;
using P1Watch.Meter;

namespace P1Watch.Tests;

public sealed class MeterHealthMonitorTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    private static MeterHealthMonitor CreateMonitor() =>
        new(Options.Create(new MeterOptions { OfflineAfter = TimeSpan.FromMinutes(2) }));

    [Fact]
    public void Brief_failures_do_not_report_offline()
    {
        var monitor = CreateMonitor();

        Assert.Equal(MeterHealthTransition.None, monitor.RecordFailure(T0));
        Assert.Equal(MeterHealthTransition.None, monitor.RecordFailure(T0.AddSeconds(90)));
        Assert.Equal(MeterHealthTransition.None, monitor.RecordSuccess());
    }

    [Fact]
    public void Persistent_failure_reports_offline_once_then_recovery_once()
    {
        var monitor = CreateMonitor();

        monitor.RecordFailure(T0);
        Assert.Equal(MeterHealthTransition.WentOffline, monitor.RecordFailure(T0.AddMinutes(2)));
        Assert.Equal(MeterHealthTransition.None, monitor.RecordFailure(T0.AddMinutes(10)));
        Assert.Equal(T0, monitor.FailingSince);

        Assert.Equal(MeterHealthTransition.Recovered, monitor.RecordSuccess());
        Assert.Equal(MeterHealthTransition.None, monitor.RecordSuccess());
        Assert.Null(monitor.FailingSince);
    }

    [Fact]
    public void Success_resets_the_failure_window()
    {
        var monitor = CreateMonitor();

        monitor.RecordFailure(T0);
        monitor.RecordSuccess();

        Assert.Equal(MeterHealthTransition.None, monitor.RecordFailure(T0.AddMinutes(2)));
    }
}

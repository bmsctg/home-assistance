using Microsoft.Extensions.Options;
using P1Watch.Alerting;
using P1Watch.Domain;
using P1Watch.Meter;
using P1Watch.Notifications;

namespace P1Watch.Worker;

/// <summary>
/// Orchestrates polling only: read → evaluate → notify. All decisions live in the collaborators.
/// Unexpected exceptions intentionally stop the host so Docker's restart policy recovers the process.
/// </summary>
public sealed partial class PowerMonitorWorker(
    IMeterReader meterReader,
    IAlertPolicy alertPolicy,
    MeterHealthMonitor healthMonitor,
    INotifier notifier,
    AlertNotificationFactory notificationFactory,
    IOptions<MeterOptions> meterOptions,
    TimeProvider timeProvider,
    ILogger<PowerMonitorWorker> logger) : BackgroundService
{
    private readonly MeterOptions _meterOptions = meterOptions.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(_meterOptions.BaseAddress, _meterOptions.PollInterval);

        // PeriodicTimer does not overlap ticks: if a poll (or a slow notification) overruns, missed ticks coalesce.
        using var timer = new PeriodicTimer(_meterOptions.PollInterval, timeProvider);

        try
        {
            do
            {
                await PollOnceAsync(stoppingToken).ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Graceful shutdown.
        }
    }

    internal async Task PollOnceAsync(CancellationToken cancellationToken)
    {
        PowerReading reading;
        try
        {
            reading = await meterReader.ReadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (MeterReadException ex)
        {
            await HandleReadFailureAsync(ex, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (healthMonitor.RecordSuccess() == MeterHealthTransition.Recovered)
        {
            LogMeterRecovered();
            await notifier.SendAsync(AlertNotificationFactory.MeterRecovered(), cancellationToken).ConfigureAwait(false);
        }

        LogReading(reading.ActivePowerW);

        var decision = alertPolicy.Evaluate(reading);
        if (notificationFactory.ForDecision(decision) is { } notification)
        {
            LogAlertDecision(decision.GetType().Name, reading.ActivePowerW);
            await notifier.SendAsync(notification, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task HandleReadFailureAsync(MeterReadException exception, CancellationToken cancellationToken)
    {
        // Per-tick failures are Debug to avoid log spam during an outage; the transition is a Warning.
        LogReadFailed(exception.Message);

        if (healthMonitor.RecordFailure(timeProvider.GetUtcNow()) != MeterHealthTransition.WentOffline)
        {
            return;
        }

        var failingSince = healthMonitor.FailingSince ?? timeProvider.GetUtcNow();
        LogMeterOffline(failingSince);
        await notifier.SendAsync(notificationFactory.MeterOffline(failingSince), cancellationToken).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Polling {BaseAddress} every {Interval}")]
    private partial void LogStarted(Uri baseAddress, TimeSpan interval);

    [LoggerMessage(Level = LogLevel.Trace, Message = "Active power {ActivePowerW} W")]
    private partial void LogReading(double activePowerW);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Alert decision {Decision} at {ActivePowerW} W")]
    private partial void LogAlertDecision(string decision, double activePowerW);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Meter read failed: {Reason}")]
    private partial void LogReadFailed(string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Meter unreachable since {FailingSince:u}")]
    private partial void LogMeterOffline(DateTimeOffset failingSince);

    [LoggerMessage(Level = LogLevel.Information, Message = "Meter reachable again")]
    private partial void LogMeterRecovered();
}

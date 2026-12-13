using System.Diagnostics;
using Microsoft.Extensions.Options;
using P1Watch.Domain;

namespace P1Watch.Alerting;

/// <summary>
/// Threshold policy with minimum duration, hysteresis and cooldown.
/// <code>
///            p ≥ trigger                 held ≥ MinDuration
///   Idle ─────────────────► Pending ─────────────────────► Active ── (Raised, unless in cooldown)
///    ▲                        │ p &lt; trigger                │
///    └────────────────────────┘                            │ p &lt; clear  (Cleared, if notified)
///    └─────────────────────────────────────────────────────┘
/// </code>
/// Pure with respect to time: it relies only on <see cref="PowerReading.Timestamp"/>, which keeps it
/// deterministic and trivially testable. Not thread-safe: owned by the single polling loop.
/// </summary>
public sealed class ThresholdAlertPolicy : IAlertPolicy
{
    private readonly AlertOptions _options;
    private readonly double _triggerW;
    private readonly double _clearW;

    private State _state = Idle.Instance;
    private DateTimeOffset? _lastRaisedAt;

    public ThresholdAlertPolicy(IOptions<AlertOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        _triggerW = _options.TriggerKw * 1000d;
        _clearW = _options.ClearKw * 1000d;
    }

    public AlertDecision Evaluate(PowerReading reading)
    {
        (_state, var decision) = _state switch
        {
            Idle => FromIdle(reading),
            Pending pending => FromPending(pending, reading),
            Active active => FromActive(active, reading),
            _ => throw new UnreachableException($"Unknown state {_state}."),
        };

        return decision;
    }

    private (State, AlertDecision) FromIdle(PowerReading reading) =>
        reading.ActivePowerW >= _triggerW
            ? FromPending(new Pending(reading.Timestamp, reading.Timestamp), reading)
            : (Idle.Instance, AlertDecision.None);

    private (State, AlertDecision) FromPending(Pending pending, PowerReading reading)
    {
        if (reading.ActivePowerW < _triggerW)
        {
            return (Idle.Instance, AlertDecision.None);
        }

        if (reading.Timestamp - pending.LastSampleAt > _options.MaxSampleGap)
        {
            // We have no evidence usage stayed high during the gap; start counting again.
            pending = new Pending(reading.Timestamp, reading.Timestamp);
        }

        if (reading.Timestamp - pending.Since < _options.MinDuration)
        {
            return (pending with { LastSampleAt = reading.Timestamp }, AlertDecision.None);
        }

        var notify = IsOutsideCooldown(reading.Timestamp);
        if (notify)
        {
            _lastRaisedAt = reading.Timestamp;
        }

        // Enter Active even when suppressed so hysteresis still applies and we don't re-trigger every tick.
        var active = new Active(pending.Since, reading.ActivePowerW, Notified: notify);
        return (active, notify ? new AlertDecision.Raised(reading.ActivePowerW, pending.Since) : AlertDecision.None);
    }

    private (State, AlertDecision) FromActive(Active active, PowerReading reading)
    {
        if (reading.ActivePowerW >= _clearW)
        {
            return (active with { PeakW = Math.Max(active.PeakW, reading.ActivePowerW) }, AlertDecision.None);
        }

        AlertDecision decision = active.Notified && _options.NotifyOnClear
            ? new AlertDecision.Cleared(reading.ActivePowerW, active.Since, reading.Timestamp - active.Since, active.PeakW)
            : AlertDecision.None;

        return (Idle.Instance, decision);
    }

    private bool IsOutsideCooldown(DateTimeOffset now) =>
        _lastRaisedAt is not { } last || now - last >= _options.Cooldown;

    private abstract record State;

    private sealed record Idle : State
    {
        public static readonly Idle Instance = new();
    }

    private sealed record Pending(DateTimeOffset Since, DateTimeOffset LastSampleAt) : State;

    private sealed record Active(DateTimeOffset Since, double PeakW, bool Notified) : State;
}

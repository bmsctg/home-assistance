using Microsoft.Extensions.Options;
using P1Watch.Alerting;
using P1Watch.Domain;

namespace P1Watch.Tests;

public sealed class ThresholdAlertPolicyTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(5);

    private static ThresholdAlertPolicy CreatePolicy(Action<AlertOptions>? configure = null)
    {
        var options = new AlertOptions
        {
            TriggerKw = 4.0,
            ClearKw = 3.0,
            MinDuration = TimeSpan.FromMinutes(3),
            Cooldown = TimeSpan.FromMinutes(30),
            MaxSampleGap = TimeSpan.FromSeconds(30),
            NotifyOnClear = true,
        };
        configure?.Invoke(options);
        return new ThresholdAlertPolicy(Options.Create(options));
    }

    /// <summary>Feeds a constant value every <see cref="Tick"/> and returns all non-None decisions.</summary>
    private static List<AlertDecision> Feed(ThresholdAlertPolicy policy, ref DateTimeOffset clock, double watts, TimeSpan duration)
    {
        var decisions = new List<AlertDecision>();
        var end = clock + duration;
        for (; clock < end; clock += Tick)
        {
            var decision = policy.Evaluate(new PowerReading(watts, clock));
            if (decision is not AlertDecision.NoAction)
            {
                decisions.Add(decision);
            }
        }
        return decisions;
    }

    [Fact]
    public void Normal_usage_never_alerts()
    {
        var policy = CreatePolicy();
        var clock = T0;

        Assert.Empty(Feed(policy, ref clock, 1_200, TimeSpan.FromHours(2)));
    }

    [Fact]
    public void Short_cooking_peak_above_threshold_does_not_alert()
    {
        var policy = CreatePolicy();
        var clock = T0;

        Assert.Empty(Feed(policy, ref clock, 4_500, TimeSpan.FromMinutes(2)));
        Assert.Empty(Feed(policy, ref clock, 2_000, TimeSpan.FromMinutes(10)));
    }

    [Fact]
    public void Sustained_load_raises_once_after_min_duration()
    {
        var policy = CreatePolicy();
        var clock = T0;

        var decisions = Feed(policy, ref clock, 6_000, TimeSpan.FromMinutes(20));

        var raised = Assert.IsType<AlertDecision.Raised>(Assert.Single(decisions));
        Assert.Equal(T0, raised.AboveSince);
        Assert.Equal(6_000, raised.CurrentW);
    }

    [Fact]
    public void Raises_exactly_when_min_duration_elapses()
    {
        var policy = CreatePolicy();

        Assert.IsType<AlertDecision.NoAction>(policy.Evaluate(new PowerReading(6_000, T0)));
        for (var t = T0 + Tick; t < T0 + TimeSpan.FromMinutes(3); t += Tick)
        {
            Assert.IsType<AlertDecision.NoAction>(policy.Evaluate(new PowerReading(6_000, t)));
        }

        Assert.IsType<AlertDecision.Raised>(policy.Evaluate(new PowerReading(6_000, T0 + TimeSpan.FromMinutes(3))));
    }

    [Fact]
    public void Dip_below_trigger_while_pending_restarts_the_window()
    {
        var policy = CreatePolicy();
        var clock = T0;

        Feed(policy, ref clock, 6_000, TimeSpan.FromMinutes(2));
        Feed(policy, ref clock, 3_900, Tick);

        Assert.Empty(Feed(policy, ref clock, 6_000, TimeSpan.FromMinutes(2)));
        Assert.Single(Feed(policy, ref clock, 6_000, TimeSpan.FromMinutes(2)));
    }

    [Fact]
    public void Hysteresis_keeps_episode_active_between_clear_and_trigger()
    {
        var policy = CreatePolicy();
        var clock = T0;

        Assert.Single(Feed(policy, ref clock, 6_000, TimeSpan.FromMinutes(5)));

        // Oscillating between 3.5 and 4.5 kW must neither clear nor re-raise.
        for (var i = 0; i < 100; i++, clock += Tick)
        {
            var decision = policy.Evaluate(new PowerReading(i % 2 == 0 ? 3_500 : 4_500, clock));
            Assert.IsType<AlertDecision.NoAction>(decision);
        }
    }

    [Fact]
    public void Dropping_below_clear_reports_duration_and_peak()
    {
        var policy = CreatePolicy();
        var clock = T0;

        Feed(policy, ref clock, 5_000, TimeSpan.FromMinutes(5));
        Feed(policy, ref clock, 6_300, TimeSpan.FromMinutes(5));
        var clearedAt = clock;

        var cleared = Assert.IsType<AlertDecision.Cleared>(policy.Evaluate(new PowerReading(800, clearedAt)));
        Assert.Equal(T0, cleared.EpisodeStartedAt);
        Assert.Equal(clearedAt - T0, cleared.Duration);
        Assert.Equal(6_300, cleared.PeakW);
        Assert.Equal(800, cleared.CurrentW);
    }

    [Fact]
    public void Clear_notification_can_be_disabled()
    {
        var policy = CreatePolicy(o => o.NotifyOnClear = false);
        var clock = T0;

        Feed(policy, ref clock, 6_000, TimeSpan.FromMinutes(5));

        Assert.Empty(Feed(policy, ref clock, 500, TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void Second_episode_within_cooldown_is_suppressed_including_its_clear()
    {
        var policy = CreatePolicy();
        var clock = T0;

        Assert.Single(Feed(policy, ref clock, 6_000, TimeSpan.FromMinutes(5)));   // raised at 12:03
        Assert.Single(Feed(policy, ref clock, 500, TimeSpan.FromMinutes(1)));     // cleared

        // Second episode raises at ~12:09, well inside the 30 min cooldown.
        Assert.Empty(Feed(policy, ref clock, 6_000, TimeSpan.FromMinutes(5)));
        Assert.Empty(Feed(policy, ref clock, 500, TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void Episode_after_cooldown_alerts_again()
    {
        var policy = CreatePolicy();
        var clock = T0;

        Feed(policy, ref clock, 6_000, TimeSpan.FromMinutes(5));
        Feed(policy, ref clock, 500, TimeSpan.FromMinutes(40));

        var decisions = Feed(policy, ref clock, 6_000, TimeSpan.FromMinutes(5));
        Assert.IsType<AlertDecision.Raised>(Assert.Single(decisions));
    }

    [Fact]
    public void Sample_gap_while_pending_restarts_the_window()
    {
        var policy = CreatePolicy();

        policy.Evaluate(new PowerReading(6_000, T0));

        // Meter offline for 5 minutes; the next reading must not be treated as 5 minutes of high usage.
        var clock = T0 + TimeSpan.FromMinutes(5);
        Assert.IsType<AlertDecision.NoAction>(policy.Evaluate(new PowerReading(6_000, clock)));

        // The window restarted at the reading after the gap, so a full MinDuration of samples is needed again.
        clock += Tick;
        var decisions = Feed(policy, ref clock, 6_000, TimeSpan.FromMinutes(3));
        var raised = Assert.IsType<AlertDecision.Raised>(Assert.Single(decisions));
        Assert.Equal(T0 + TimeSpan.FromMinutes(5), raised.AboveSince);
    }

    [Fact]
    public void Zero_min_duration_raises_immediately()
    {
        var policy = CreatePolicy(o => o.MinDuration = TimeSpan.Zero);

        Assert.IsType<AlertDecision.Raised>(policy.Evaluate(new PowerReading(4_000, T0)));
    }

    [Fact]
    public void Solar_export_negative_power_is_treated_as_low_usage()
    {
        var policy = CreatePolicy();
        var clock = T0;

        Assert.Empty(Feed(policy, ref clock, -3_000, TimeSpan.FromMinutes(10)));
    }
}

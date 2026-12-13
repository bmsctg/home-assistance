namespace P1Watch.Alerting;

/// <summary>Closed set of outcomes from an <see cref="IAlertPolicy"/>.</summary>
public abstract record AlertDecision
{
    public static readonly AlertDecision None = new NoAction();

    private AlertDecision() { }

    public sealed record NoAction : AlertDecision;

    /// <summary>Usage has been above the trigger threshold for the minimum duration.</summary>
    public sealed record Raised(double CurrentW, DateTimeOffset AboveSince) : AlertDecision;

    /// <summary>A previously notified episode has dropped below the clear threshold.</summary>
    public sealed record Cleared(double CurrentW, DateTimeOffset EpisodeStartedAt, TimeSpan Duration, double PeakW) : AlertDecision;
}

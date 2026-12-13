using System.ComponentModel.DataAnnotations;

namespace P1Watch.Alerting;

public sealed class AlertOptions : IValidatableObject
{
    public const string SectionName = "P1Watch:Alert";

    /// <summary>Usage at or above this starts an episode.</summary>
    [Range(0.1, 100)]
    public double TriggerKw { get; set; } = 4.0;

    /// <summary>Hysteresis: an active episode ends only when usage drops below this.</summary>
    [Range(0, 100)]
    public double ClearKw { get; set; } = 3.0;

    /// <summary>Usage must stay at or above <see cref="TriggerKw"/> this long before alerting.</summary>
    [Range(typeof(TimeSpan), "00:00:00", "01:00:00")]
    public TimeSpan MinDuration { get; set; } = TimeSpan.FromMinutes(3);

    /// <summary>At most one alert per this period, even across separate episodes.</summary>
    [Range(typeof(TimeSpan), "00:00:00", "1.00:00:00")]
    public TimeSpan Cooldown { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// If consecutive samples are further apart than this (meter offline), a pending episode restarts
    /// rather than assuming usage was high during the gap. Must be larger than the poll interval.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:05", "00:30:00")]
    public TimeSpan MaxSampleGap { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Also notify when a notified episode ends.</summary>
    public bool NotifyOnClear { get; set; } = true;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ClearKw >= TriggerKw)
        {
            yield return new ValidationResult(
                $"{nameof(ClearKw)} ({ClearKw}) must be lower than {nameof(TriggerKw)} ({TriggerKw}) to provide hysteresis.",
                [nameof(ClearKw), nameof(TriggerKw)]);
        }
    }
}

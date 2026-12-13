using System.ComponentModel.DataAnnotations;

namespace P1Watch.Meter;

public sealed class MeterOptions
{
    public const string SectionName = "P1Watch:Meter";

    /// <summary>Base URL of the HomeWizard P1 meter. Give it a DHCP reservation on the router.</summary>
    [Required]
    public Uri BaseAddress { get; set; } = new("http://192.168.0.23/");

    [Range(typeof(TimeSpan), "00:00:01", "00:10:00")]
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);

    [Range(typeof(TimeSpan), "00:00:01", "00:00:30")]
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>How long reads must keep failing before a "meter unreachable" notification is sent.</summary>
    [Range(typeof(TimeSpan), "00:00:10", "1.00:00:00")]
    public TimeSpan OfflineAfter { get; set; } = TimeSpan.FromMinutes(2);
}

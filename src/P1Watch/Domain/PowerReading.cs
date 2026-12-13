namespace P1Watch.Domain;

/// <summary>
/// A single sample of net active power at the grid connection.
/// Positive = importing from the grid, negative = exporting (e.g. solar).
/// </summary>
public readonly record struct PowerReading(double ActivePowerW, DateTimeOffset Timestamp)
{
    public double ActivePowerKw => ActivePowerW / 1000d;
}

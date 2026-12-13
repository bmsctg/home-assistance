using P1Watch.Domain;

namespace P1Watch.Meter;

public interface IMeterReader
{
    /// <summary>Reads the current net active power.</summary>
    /// <exception cref="MeterReadException">The meter could not be reached or returned an unusable response.</exception>
    Task<PowerReading> ReadAsync(CancellationToken cancellationToken);
}

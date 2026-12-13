namespace P1Watch.Meter;

/// <summary>
/// Raised for any transport or payload failure when reading the meter, so callers
/// do not depend on HTTP/JSON specifics of a particular <see cref="IMeterReader"/>.
/// </summary>
public sealed class MeterReadException : Exception
{
    public MeterReadException() { }

    public MeterReadException(string message) : base(message) { }

    public MeterReadException(string message, Exception innerException) : base(message, innerException) { }
}

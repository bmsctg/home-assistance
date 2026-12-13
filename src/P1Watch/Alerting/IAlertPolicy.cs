using P1Watch.Domain;

namespace P1Watch.Alerting;

/// <summary>Turns a stream of readings into alert decisions. Implementations may be stateful.</summary>
public interface IAlertPolicy
{
    AlertDecision Evaluate(PowerReading reading);
}

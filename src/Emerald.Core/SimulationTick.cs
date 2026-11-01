namespace Emerald.Core;

public readonly record struct SimulationTick(long Frame, InputSnapshot Input);

/// <summary>Deterministic frame source; wall-clock time is intentionally absent.</summary>
public sealed class DeterministicClock
{
    public long Frame { get; private set; }
    public SimulationTick Advance(InputSnapshot input) => new(++Frame, input);
    public void Reset() => Frame = 0;
}

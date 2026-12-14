namespace Emerald.World;

public enum EventWildBattleOutcome { Pending, Won, Lost, Escaped, Captured, Interrupted }

public readonly record struct EventWildBattleRequest(ushort Species, byte Level, bool AllowEscape, bool AllowCapture, bool ContinueOnLoss);

public sealed record EventWildBattlePlan(EventWildBattleRequest Request, int Won, int? Lost, int Escaped, int Captured)
{
    public int ContinueAt(EventWildBattleOutcome outcome) => outcome switch
    {
        EventWildBattleOutcome.Won => Won,
        EventWildBattleOutcome.Lost when Lost is { } target => target,
        EventWildBattleOutcome.Escaped => Escaped,
        EventWildBattleOutcome.Captured => Captured,
        _ => throw new InvalidOperationException("The authored wild encounter has no settled continuation.")
    };
}

public interface IEventWildBattles
{
    EventWildBattleOutcome Update(string executionId, EventWildBattleRequest request);
    void Cancel(string executionId);
}

namespace Emerald.World;

public enum EventWildBattleOutcome { Pending, Won, Lost, Escaped, Captured, Interrupted, OpponentFled }

public readonly record struct EventWildBattleRequest(ushort Species, byte Level, bool AllowEscape, bool AllowCapture, bool ContinueOnLoss,
    bool AllowBag = true, bool AllowPartySwitch = true, bool FleeOnLowPlayerHp = false, bool FirstBattle = false);

public sealed record EventWildBattlePlan(EventWildBattleRequest Request, int Won, int? Lost, int Escaped, int Captured, int? OpponentFled = null)
{
    public int ContinueAt(EventWildBattleOutcome outcome) => outcome switch
    {
        EventWildBattleOutcome.Won => Won,
        EventWildBattleOutcome.Lost when Lost is { } target => target,
        EventWildBattleOutcome.OpponentFled => OpponentFled ?? Escaped,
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

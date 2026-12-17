using Emerald.Core;
namespace Emerald.Battle;

public sealed partial class TrainerBattleSession
{
    private int? SelectTrainerSwitch()=>_actionPolicy is SourceBackedTrainerActionPolicy source?source.SelectSingleReserveSwitch(Battle,TrainerParty):null;

    private TurnResult ResolveTrainerSwitch(int slot,MoveId playerMove,ref Sfc32Random random,bool reportRejectedAction)
    {
        Battle.ValidateVoluntarySwitch(false);
        MoveId move;
        try { move = Battle.PreparePlayerResponse(playerMove, TrainerParty.Slots[slot]!); }
        catch (NotSupportedException exception) when (reportRejectedAction)
        {
            throw new BattleMoveRejectedException(exception);
        }
        int outgoing=TrainerActiveSlot;
        var pursuit = Battle.BeginPursuitSwitch(move, player: true, ref random);
        LastTrainerSwitch = null;
        if (Battle.Status == BattleStatus.AwaitingAction)
        {
            Battle.ApplySwitchOut(false);SynchronizeTrainer();
            Battle.SwitchOpponent(TrainerParty.Slots[slot]!);TrainerParty.SelectActive(slot);
            BeginTrainerMatchup();
            LastTrainerSwitch = new(outgoing,slot,"source-all-moves-bad-single-reserve-known-state-v2");
        }
        var result = pursuit is { } interception
            ? Battle.FinishPursuitSwitch(interception, player: true, ref random)
            : Battle.ResolvePlayerResponse(move, ref random);
        LastTrainerDecision=null;LastResolvedTurn=result;
        CompleteTurn(result);return result;
    }
}

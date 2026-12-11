using Emerald.Core;
namespace Emerald.Battle;

public sealed partial class TrainerBattleSession
{
    private int? SelectTrainerSwitch002()=>_actionPolicy is SourceBackedTrainerActionPolicy source?source.SelectSingleReserveSwitch002(Battle,TrainerParty):null;

    private TurnResult ResolveTrainerSwitch002(int slot,MoveId playerMove,ref Sfc32Random random,bool reportRejectedAction)
    {
        Battle.ValidateVoluntarySwitch002(false);
        MoveId move;
        try { move = Battle.PreparePlayerResponse002(playerMove, TrainerParty.Slots[slot]!); }
        catch (NotSupportedException exception) when (reportRejectedAction)
        {
            throw new BattleMoveRejectedException(exception);
        }
        int outgoing=TrainerActiveSlot;
        var pursuit = Battle.BeginPursuitSwitch(move, player: true, ref random);
        LastTrainerSwitch002 = null;
        if (Battle.Status == BattleStatus.AwaitingAction)
        {
            Battle.ApplySwitchOut002(false);SynchronizeTrainer();
            Battle.SwitchOpponent(TrainerParty.Slots[slot]!);TrainerParty.SelectActive(slot);
            _sentOutTrainerSlots112.Add(slot);_participatingPlayerSlots.Clear();_participatingPlayerSlots.Add(PlayerActiveSlot);
            LastTrainerSwitch002 = new(outgoing,slot,"source-all-moves-bad-single-reserve-known-state-v2");
        }
        var result = pursuit is { } interception
            ? Battle.FinishPursuitSwitch(interception, player: true, ref random)
            : Battle.ResolvePlayerResponse002(move, ref random);
        LastTrainerDecision=null;LastResolvedTurn=result;
        CompleteTurn(result);return result;
    }
}

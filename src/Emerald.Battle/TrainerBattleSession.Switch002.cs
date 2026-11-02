using Emerald.Core;
namespace Emerald.Battle;

public sealed partial class TrainerBattleSession
{
    private int? SelectTrainerSwitch002()=>_actionPolicy is SourceBackedTrainerActionPolicy source?source.SelectSingleReserveSwitch002(Battle,TrainerParty):null;

    private TurnResult ResolveTrainerSwitch002(int slot,MoveId playerMove,ref Sfc32Random random)
    {
        Battle.ValidateVoluntarySwitch002(false);
        var move=Battle.PreparePlayerResponse002(playerMove,TrainerParty.Slots[slot]!);
        int outgoing=TrainerActiveSlot;
        Battle.ApplySwitchOut002(false);SynchronizeTrainer();
        Battle.SwitchOpponent(TrainerParty.Slots[slot]!);TrainerParty.SelectActive(slot);
        _sentOutTrainerSlots112.Add(slot);_participatingPlayerSlots.Clear();_participatingPlayerSlots.Add(PlayerActiveSlot);
        var result=Battle.ResolvePlayerResponse002(move,ref random);
        LastTrainerDecision=null;LastTrainerSwitch002=new(outgoing,slot,"source-all-moves-bad-single-reserve-known-state-v2");LastResolvedTurn=result;
        CompleteTurn(result);return result;
    }
}

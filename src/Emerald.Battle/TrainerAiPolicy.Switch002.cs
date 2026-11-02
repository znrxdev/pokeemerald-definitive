using Emerald.Core;
namespace Emerald.Battle;

public sealed partial class SourceBackedTrainerActionPolicy
{
    /// <summary>Source ALL_MOVES_BAD branch, bounded to one eligible reserve
    /// with an effective attack and ordinary known-state singles. The configured
    ///100% check does not draw. Other branches and multi-reserve selection remain partial.</summary>
    public int? SelectSingleReserveSwitch002(BattleState battle,PartyState trainerParty)
    {
        if(!SourceCheckBadMoveV2||Flags!=TrainerAiFlags.CheckBadMove||battle.HasPendingEntryEffects109)return null;
        var reserves=trainerParty.UsableSlots(includeActive:false);
        if(Enumerable.Range(0,2).Any(side=>battle.HasStealthRock067(side)||battle.HasStickyWeb067(side)||battle.SpikesLayers067(side)>0||battle.ToxicSpikesLayers067(side)>0))return null;
        if(reserves.Count!=1||battle.OpponentStatus.Condition!=PrimaryStatusCondition.None
            ||battle.OpponentHeldItem is not null||battle.PlayerHeldItem is not null)return null;
        // Avoid skipping higher-precedence native branches such as WonderGuard,
        // absorbers and Truant. This is not a replacement for the full switch AI.
        if(battle.Player.AbilityId is not(0 or 35 or 65 or 66 or 67)||battle.Opponent.AbilityId is not(0 or 19 or 50 or 53))return null;
        var incoming=trainerParty.Slots[reserves[0]]!;
        if(incoming.HeldItem is not null||incoming.Pokemon.AbilityId is not(0 or 19 or 50 or 53))return null;
        var types=SpeciesCatalog.Get(battle.Player.Species).Types;
        bool Fails(MoveId move)
        {
            var data=MoveCatalog.Get(move);
            return data.Category!=MoveCategory.Status&&data.Power>0&&TypeEffectiveness.Multiplier(data.Type,types)==0;
        }
        if(battle.OpponentPp.Count==0||!battle.OpponentPp.Keys.All(Fails))return null;
        if(!incoming.Moves.Any(m=>m.CurrentPp>0&&MoveCatalog.Get((MoveId)m.MoveId) is{Category:not MoveCategory.Status,Power:>0} data&&TypeEffectiveness.Multiplier(data.Type,types)>=1))return null;
        try{battle.ValidateVoluntarySwitch002(false);}catch(InvalidOperationException){return null;}
        return reserves[0];
    }
}
public sealed record TrainerSwitchDecision002(int OutgoingSlot,int IncomingSlot,string Reason);

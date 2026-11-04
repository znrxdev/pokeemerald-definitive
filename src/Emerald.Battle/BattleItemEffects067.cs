using Emerald.Core;
namespace Emerald.Battle;

public readonly record struct BattleItemEffect(bool Applied,PartyPokemon Pokemon,string Reason);
public readonly record struct BattleItemCommit103(bool Applied,string Reason,MoveId? OpponentMove=null);
public static class BattleItemEffects
{
    /// <summary>Shared player bag transaction. The caller owns its session/revision
    /// and resolves the prepared opposing action through that session's lifecycle.</summary>
    public static BattleItemCommit103 CommitPlayerItem(ItemId item,int slot,int moveSlot,PartyState party,InventoryState inventory,BattleState battle,Func<MoveId> prepareResponse)
    {
        if(inventory.Count(item)==0)return new(false,"Item is not in the owned inventory");
        if(slot<0||slot>=PartyState.MaxPartySize||party.Slots[slot] is not{} member)return new(false,"Invalid item target");
        var effect=Apply(item,member,moveSlot);if(!effect.Applied)return new(false,effect.Reason);
        // The response preflight must precede inventory/HP/PP/status mutation.
        var response=prepareResponse();
        if(!inventory.TryRemove(item,1))return new(false,"Item became unavailable before confirmation");
        party.UpdateSlot(slot,_=>effect.Pokemon);
        if(slot==party.ActiveSlot)
        {
            if(RestoresPp(item))battle.ApplyPlayerPpRecovery(effect.Pokemon.Moves);
            else battle.ApplyPlayerRecovery(effect.Pokemon.CurrentHp,effect.Pokemon.Status);
        }
        return new(true,effect.Reason,response);
    }
    public static bool RestoresPp(ItemId item)=>item is ItemId.Ether or ItemId.MaxEther or ItemId.Elixir or ItemId.MaxElixir;
    public static bool NeedsMoveTarget(ItemId item)=>item is ItemId.Ether or ItemId.MaxEther;
    public static BattleItemEffect Apply(ItemId item,PartyPokemon member,int moveSlot=-1)
    {
        if(RestoresPp(item))
        {
            bool one=NeedsMoveTarget(item),full=item is ItemId.MaxEther or ItemId.MaxElixir;
            if(one&&(moveSlot<0||moveSlot>=member.Moves.Count))return new(false,member,"Select a valid move");
            var restored=member.Moves.Select((move,index)=>one&&index!=moveSlot?move:move with{CurrentPp=full?move.MaxPp:(byte)Math.Min(move.MaxPp,move.CurrentPp+10)}).ToArray();
            bool changed=!restored.SequenceEqual(member.Moves);
            return changed?new(true,member with{Moves=restored},"PP restored"):new(false,member,"PP already full");
        }
        if(item==ItemId.Revive)
            return member.IsFainted?new(true,member with{CurrentHp=(ushort)(member.MaxHp/2)},"Revived"):new(false,member,"Target is not fainted");
        if(member.IsFainted)return new(false,member,"Target is fainted");
        if(item==ItemId.Potion)
            return member.CurrentHp<member.MaxHp?new(true,member with{CurrentHp=(ushort)Math.Min(member.MaxHp,member.CurrentHp+BattleConfiguration067.PotionHp)},"HP restored"):new(false,member,"HP already full");
        if(item==ItemId.FullHeal||item==ItemId.ParalyzeHeal&&member.Status.Condition==PrimaryStatusCondition.Paralysis
            ||item==ItemId.Antidote&&member.Status.Condition is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison
            ||item==ItemId.Awakening&&member.Status.Condition==PrimaryStatusCondition.Sleep)
            return member.Status.Condition!=PrimaryStatusCondition.None?new(true,member with{Status=default},"Status cured"):new(false,member,"No matching persistent status");
        return new(false,member,"Item effect is not implemented for this target");
    }
}

using Emerald.Core;
namespace Emerald.Battle;

public readonly record struct BattleItemEffect(bool Applied,PartyPokemon Pokemon,string Reason);
public sealed record PlayerBagItem002(ItemId Item,int PartySlot,bool Active,ushort HpBefore,ushort HpAfter,
    PrimaryStatusCondition StatusBefore,PrimaryStatusCondition StatusAfter,SecondaryStatResult? StatChange);
public readonly record struct BattleItemCommit103(bool Applied,string Reason,MoveId? OpponentMove=null)
{
    public PlayerBagItem002? Presentation { get; init; }
}
public static class BattleItemEffects
{
    /// <summary>Shared player bag transaction. The caller owns its session/revision
    /// and resolves the prepared opposing action through that session's lifecycle.</summary>
    public static BattleItemCommit103 CommitPlayerItem(ItemId item,int slot,int moveSlot,PartyState party,InventoryState inventory,
        BattleState battle,Func<MoveId> prepareResponse,ushort? regionMapSection=null)
    {
        if (battle.RequiredMove(true) is not null)
            return new(false,"The current move must finish before using an item.");
        if(inventory.Count(item)==0)return new(false,"Item is not in the owned inventory");
        if(slot<0||slot>=PartyState.MaxPartySize||party.Slots[slot] is not{} member)return new(false,"Invalid item target");
        SecondaryStatResult? stat=null;
        var effect=new BattleItemEffect(false,member,"Item effect is unavailable.");
        if(StatBoost(item) is not null)
        {
            if(slot!=party.ActiveSlot || member.IsFainted)return new(false,"This item can only target an active Pokémon.");
            stat=battle.PreparePlayerStatItem002(item);
            if(stat.Failure!=SecondaryEffectFailure.None)return new(false,"It won't have any effect.");
        }
        else
        {
            effect=Apply(item,member,moveSlot);
            if(!effect.Applied)return new(false,effect.Reason);
        }
        // The response preflight must precede inventory/HP/PP/status mutation.
        var response=prepareResponse();
        if(!inventory.TryRemove(item,1))return new(false,"Item became unavailable before confirmation");
        if(stat is not null)
        {
            battle.ApplyPlayerStatItem002(stat);
            // The source applies its threshold before the gain. Soothe Bell's
            // integer 150 * 1 / 100 is also 1 for this particular event.
            // A legacy origin or unresolved section cannot certify this gain.
            if (regionMapSection is { } section && member.Origin005 is { Friendship: < 200 } origin)
            {
                const byte LuxuryBall = 14; // BALL_LUXURY, the saved ball identity
                int gain = 1 + (origin.BallId == LuxuryBall ? 1 : 0) + (origin.MetLocationId == section ? 1 : 0);
                party.UpdateSlot(slot, current => current with
                {
                    Origin005 = origin with { Friendship = (byte)(origin.Friendship + gain) }
                });
            }
        }
        else party.UpdateSlot(slot,_=>effect.Pokemon);
        if(stat is null && slot==party.ActiveSlot)
        {
            if(RestoresPp(item))battle.ApplyPlayerPpRecovery(effect.Pokemon.Moves);
            else battle.ApplyPlayerRecovery(effect.Pokemon.CurrentHp,effect.Pokemon.Status);
        }
        return new(true,stat is null?effect.Reason:"Stat changed.",response)
        {
            Presentation=new(item,slot,slot==party.ActiveSlot,member.CurrentHp,stat is null?effect.Pokemon.CurrentHp:member.CurrentHp,
                member.Status.Condition,stat is null?effect.Pokemon.Status.Condition:member.Status.Condition,stat)
        };
    }
    public static Stat? StatBoost(ItemId item)=>item switch
    {
        ItemId.XAttack=>Stat.Attack,ItemId.XDefense=>Stat.Defense,ItemId.XSpeed=>Stat.Speed,_=>null
    };
    public static bool RestoresPp(ItemId item)=>item is ItemId.Ether or ItemId.MaxEther or ItemId.Elixir or ItemId.MaxElixir;
    public static bool NeedsMoveTarget(ItemId item)=>item is ItemId.Ether or ItemId.MaxEther;
    public static bool IsBagMedicine(ItemId item)=>RestoresPp(item) ||
        item is ItemId.Potion or ItemId.SuperPotion or ItemId.Antidote or ItemId.ParalyzeHeal or ItemId.Awakening
            or ItemId.FullHeal or ItemId.Revive or ItemId.OranBerry or ItemId.SitrusBerry or ItemId.PechaBerry;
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
        if(item is ItemId.Potion or ItemId.SuperPotion or ItemId.OranBerry or ItemId.SitrusBerry)
        {
            int hp=item switch
            {
                ItemId.Potion=>BattleConfiguration067.PotionHp,
                ItemId.SuperPotion=>SourceTurnOrderRules067.Parameter(item),
                _=>Math.Max(1,BattleState.HpBerryBaseRecovery108(item,member.MaxHp))
            };
            return member.CurrentHp<member.MaxHp?new(true,member with{CurrentHp=(ushort)Math.Min(member.MaxHp,member.CurrentHp+hp)},"HP restored"):new(false,member,"HP already full");
        }
        if(item==ItemId.FullHeal||item==ItemId.ParalyzeHeal&&member.Status.Condition==PrimaryStatusCondition.Paralysis
            ||(item is ItemId.Antidote or ItemId.PechaBerry)&&(member.Status.Condition is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison)
            ||item==ItemId.Awakening&&member.Status.Condition==PrimaryStatusCondition.Sleep)
            return member.Status.Condition!=PrimaryStatusCondition.None?new(true,member with{Status=default},"Status cured"):new(false,member,"No matching persistent status");
        return new(false,member,"Item effect is not implemented for this target");
    }
}

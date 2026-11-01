using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class HitStats067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,ItemId? item=null,ushort? hp=null,SpeciesId species=SpeciesId.Mudkip)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item,currentHp:hp);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(192,MoveId.DoubleKick,7,8)][InlineData(133,MoveId.DoubleKick,5,4)][InlineData(195,MoveId.SurgingStrikes,8,10)]
    public void DamageStatsAffectTheFollowingStrikeNotTheHitAlreadyResolved(ushort ability,MoveId move,byte first,byte second)
    {
        var s=Single(Mon(1,move,species:SpeciesId.Treecko),Mon(2,ability:ability));var r=new Sfc32Random(1);var t=s.ResolveTurn(move,ref r,MoveId.Withdraw);var hits=t.Player.FixedStrikes!.Strikes;
        Assert.Equal(first,hits[0].Result.HitStats![0].Changes[0].After);Assert.Equal(second,hits[1].Result.HitStats![0].Changes[0].After);Assert.All(hits,h=>Assert.Equal(h.Before.Counter+(move==MoveId.SurgingStrikes?1u:2u),h.After.Counter));Assert.Equal(hits.Count,t.Player.HitStats!.Count);
        if(ability==133)Assert.True(hits[1].Result.Damage!.Value.Damage>hits[0].Result.Damage!.Value.Damage);
        else if(ability==192)Assert.True(hits[1].Result.Damage!.Value.Damage<hits[0].Result.Damage!.Value.Damage);
        else Assert.All(hits,h=>Assert.True(h.Result.Critical!.Value.IsCritical)); // Crits ignore the positive Defense stages.
    }
    [Fact] public void WeakArmorHerbRestoresBetweenStrikesOnlyOnceAndSpeedStillStacks()
    {
        var s=Single(Mon(1,MoveId.DoubleKick,species:SpeciesId.Treecko),Mon(2,ability:133,item:ItemId.WhiteHerb));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleKick,ref r,MoveId.Withdraw);var hits=t.Player.FixedStrikes!.Strikes;
        Assert.Equal("AfterHit",Assert.Single(hits[0].Result.StatItems!).Timing);Assert.Null(hits[1].Result.StatItems);Assert.Single(t.Player.StatItems!);Assert.Null(s.OpponentHeldItem);Assert.Equal(10,s.OpponentStages[Stat.Speed]);Assert.Equal(6,s.OpponentStages[Stat.Defense]); // Second drop then foe Withdraw.
    }
    [Theory][InlineData(154,MoveId.FeintAttack,Stat.Attack,7)][InlineData(155,MoveId.XScissor,Stat.Speed,7)][InlineData(192,MoveId.TwinBeam,Stat.Defense,9)]
    public void TypeAndCategoryGatesReuseSingleHitAndSpecialAttackPaths(ushort ability,MoveId move,Stat stat,byte after)
    {
        var s=Single(Mon(1,move,species:SpeciesId.Treecko),Mon(2,ability:ability));var r=new Sfc32Random(1);var t=s.ResolveTurn(move,ref r,MoveId.Withdraw);Assert.NotNull(t.Player.HitStats);Assert.Equal(after,s.OpponentStages[stat]);
    }
    [Theory][InlineData(154)][InlineData(155)][InlineData(195)]
    public void WrongMoveTypeDoesNotActivate(ushort ability)
    {var s=Single(Mon(1,MoveId.DoubleKick,species:SpeciesId.Treecko),Mon(2,ability:ability));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleKick,ref r,MoveId.Withdraw);Assert.Null(t.Player.HitStats);}
    [Fact] public void WeakArmorDoesNotReactToSpecialDamageAndFaintedTargetsDoNotGainStats()
    {
        var s=Single(Mon(1,MoveId.TwinBeam,species:SpeciesId.Treecko),Mon(2,ability:133));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.TwinBeam,ref r,MoveId.Withdraw);Assert.Null(t.Player.HitStats);
        s=Single(Mon(1,MoveId.DoubleKick,species:SpeciesId.Treecko),Mon(2,ability:192,hp:1));r=new(1);t=s.ResolveTurn(MoveId.DoubleKick,ref r,MoveId.Withdraw);Assert.Null(t.Player.HitStats);Assert.Equal(6,s.OpponentStages[Stat.Defense]);
    }
    [Fact] public void StatCapsDoNotCreateExtraActivationAndClearAmuletDoesNotBlockSelfLoss()
    {
        var s=Single(Mon(1,MoveId.DoubleKick,species:SpeciesId.Treecko),Mon(2,ability:192));s.OpponentStages[Stat.Defense]=12;var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleKick,ref r,MoveId.Withdraw);Assert.Null(t.Player.HitStats);
        s=Single(Mon(1,MoveId.DoubleKick,species:SpeciesId.Treecko),Mon(2,ability:133,item:ItemId.ClearAmulet));r=new(1);t=s.ResolveTurn(MoveId.DoubleKick,ref r,MoveId.Withdraw);Assert.Equal(4,t.Player.HitStats![1].Changes[0].After);Assert.Equal(ItemId.ClearAmulet,s.OpponentHeldItem);
    }
    [Theory][InlineData(104)][InlineData(256)]
    public void UnreviewedBypassSuppressionRejectsAtomically(ushort ability)
    {
        var s=Single(Mon(1,MoveId.Tackle,ability,species:SpeciesId.Treecko),Mon(2,ability:192));var r=new Sfc32Random(1);var before=r.Capture();var snapshot=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(MoveId.Tackle,ref r,MoveId.Withdraw));Assert.Equal(before,r.Capture());Assert.Equal(snapshot,JsonSerializer.Serialize(s.ParticipantSnapshots()));
    }
}

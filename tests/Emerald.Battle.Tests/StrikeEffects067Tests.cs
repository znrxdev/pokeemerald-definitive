using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class StrikeEffects067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,ItemId? item=null,ushort? hp=null,SpeciesId species=SpeciesId.Mudkip,byte level=30)
        =>PartyPokemon.Create(id,new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item,currentHp:hp);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(MoveId.Twineedle,20,20)][InlineData(MoveId.DoubleIronBash,5,30)]
    public void NativeAdditionalRunsPerImpactAndActionReportsBothEvents(MoveId move,byte pp,byte chance)
    {
        var s=Single(Mon(1,move,species:SpeciesId.Treecko),Mon(2));var r=new Sfc32Random(1);var t=s.ResolveTurn(move,ref r,MoveId.Withdraw);var hits=t.Player.FixedStrikes!;
        Assert.Equal(2,hits.Applied);Assert.Equal(2,t.Player.SecondaryEffects!.Count);Assert.All(hits.Strikes,h=>{Assert.Equal(chance,Assert.Single(h.Result.SecondaryEffects!).Chance);Assert.Equal(h.Before.Counter+3,h.After.Counter);});Assert.Equal(pp-1,s.PlayerPp[move]);
    }
    [Theory][InlineData(19,null)][InlineData(0,ItemId.CovertCloak)][InlineData(39,null)]
    public void FlinchChanceDrawPrecedesNativeAbilityAndItemBlocking(ushort ability,ItemId? item)
    {
        for(uint seed=0;seed<24;seed++)
        {
            var s=Single(Mon(1,MoveId.DoubleIronBash,species:SpeciesId.Treecko),Mon(2,ability:ability,item:item));var r=new Sfc32Random(seed);var t=s.ResolveTurn(MoveId.DoubleIronBash,ref r,MoveId.Withdraw);
            Assert.False(t.Opponent.PreventedByFlinch);Assert.All(t.Player.SecondaryEffects!,e=>Assert.False(e.Applied));Assert.All(t.Player.FixedStrikes!.Strikes,h=>Assert.Equal(h.Before.Counter+3,h.After.Counter));
        }
    }
    [Fact] public void KlutzDisablesCloakAndDuplicateSuccessfulFlinchDoesNotReapply()
    {
        bool observed=false;
        for(uint seed=0;seed<128;seed++)
        {
            var s=Single(Mon(1,MoveId.DoubleIronBash,32,species:SpeciesId.Treecko),Mon(2,ability:103,item:ItemId.CovertCloak));var r=new Sfc32Random(seed);var t=s.ResolveTurn(MoveId.DoubleIronBash,ref r,MoveId.Withdraw);
            var effects=t.Player.SecondaryEffects!;if(effects[0].Applied&&effects[1].Failure==SecondaryEffectFailure.AlreadyAffected){Assert.True(t.Opponent.PreventedByFlinch);observed=true;break;}
        }
        Assert.True(observed);
    }
    [Fact] public void FlinchCannotCancelTheAlreadyActedTarget()
    {
        bool reached=false;
        for(uint seed=0;seed<32;seed++)
        {
            var s=Single(Mon(1,MoveId.DoubleIronBash),Mon(2,species:SpeciesId.Treecko));var r=new Sfc32Random(seed);var t=s.ResolveTurn(MoveId.DoubleIronBash,ref r,MoveId.Withdraw);
            Assert.All(t.Player.SecondaryEffects!,e=>Assert.False(e.Applied));reached|=t.Player.SecondaryEffects!.Any(e=>e.Failure==SecondaryEffectFailure.TargetAlreadyActed);
        }
        Assert.True(reached);
    }
    [Fact] public void SuccessfulPoisonReflectsOnceAndIsAttributedToTheCorrectStrike()
    {
        bool observed=false;
        for(uint seed=0;seed<64;seed++)
        {
            var s=Single(Mon(1,MoveId.Twineedle,species:SpeciesId.Treecko),Mon(2,ability:28));var r=new Sfc32Random(seed);var t=s.ResolveTurn(MoveId.Twineedle,ref r,MoveId.Withdraw);
            if(t.Player.SynchronizeReactions is not{} reactions)continue;
            Assert.Single(reactions);Assert.Single(t.Player.FixedStrikes!.Strikes,h=>h.Result.SynchronizeReactions is not null);Assert.Equal(PrimaryStatusCondition.Poison,s.PlayerStatus.Condition);Assert.Equal(PrimaryStatusCondition.Poison,s.OpponentStatus.Condition);Assert.All(t.Player.FixedStrikes.Strikes,h=>Assert.Equal(h.Before.Counter+3,h.After.Counter));observed=true;break;
        }
        Assert.True(observed);
    }
    [Fact] public void CorrosionBypassesPoisonTypeButNotImmunityOrDamageImmunity()
    {
        foreach(ushort ability in new ushort[]{0,17})
        {
            bool poisoned=false;
            for(uint seed=0;seed<64;seed++)
            {
                var s=Single(Mon(1,MoveId.Twineedle,212,species:SpeciesId.Treecko),Mon(2,ability:ability,species:SpeciesId.Gulpin));var r=new Sfc32Random(seed);var t=s.ResolveTurn(MoveId.Twineedle,ref r,MoveId.Withdraw);poisoned|=s.OpponentStatus.Condition==PrimaryStatusCondition.Poison;
            }
            Assert.Equal(ability==0,poisoned);
        }
    }
    [Fact] public void KnockoutKeepsSecondaryChanceDrawButStopsBeforeAnotherStrike()
    {
        var s=Single(Mon(1,MoveId.Twineedle,species:SpeciesId.Treecko),Mon(2,hp:1));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.Twineedle,ref r,MoveId.Withdraw);var hit=Assert.Single(t.Player.FixedStrikes!.Strikes);Assert.Equal(hit.Before.Counter+4,hit.After.Counter);Assert.Single(t.Player.SecondaryEffects!);Assert.Equal(PrimaryStatusCondition.None,s.OpponentStatus.Condition);Assert.Equal(19,s.PlayerPp[MoveId.Twineedle]);
    }
    [Theory][InlineData(125)][InlineData(256)]
    public void UnreviewedForceOrSuppressionRejectsBeforeCommit(ushort ability)
    {
        var s=Single(Mon(1,MoveId.DoubleIronBash,ability),Mon(2));var r=new Sfc32Random(1);var before=r.Capture();var state=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(MoveId.DoubleIronBash,ref r,MoveId.Withdraw));Assert.Equal(before,r.Capture());Assert.Equal(state,JsonSerializer.Serialize(s.ParticipantSnapshots()));
    }
}

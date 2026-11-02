using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class ConfusionBreakthroughTests
{
    private static PersistentPokemon Mon(SpeciesId species=SpeciesId.Mudkip,ushort ability=0)=>new(species,20,
        ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,20),NatureId.Hardy,IndividualValues.Max,new(),ability);
    private static BattleState Battle(ushort ability=0)=>new(Mon(ability:ability),Mon(SpeciesId.Zigzagoon),[MoveId.Tackle,MoveId.ConfuseRay],[MoveId.Growl],deferVictoryRewards:true);
    private static Sfc32Random Sample(ushort sample){var r=new Sfc32Random(0);r.Restore(new Sfc32State((uint)sample<<16,0,0,0,1));return r;}
    [Theory]
    [InlineData(0,false)] [InlineData(43909,false)] [InlineData(43910,true)] [InlineData(65535,true)]
    public void ConfusionChanceUsesConfiguredThirtyThreePercentFinalBucket(ushort sample,bool hit)
    {
        var r=Sample(sample);Assert.Equal(hit,SecondaryEffectRules.ChancePasses(33,ref r,out _));
        // Independent SFC state: v=sample<<16; a=0,b=0,c=v,counter=1.
        Assert.Equal(new Sfc32State(0,0,(uint)sample<<16,1,1),r.Capture());
    }
    [Fact] public void SelfHitCostsNoPpCriticalOrDamageDrawAndUsesOwnPhysicalStats()
    {
        var b=Battle();Assert.True(b.PlayerVolatile.TryApplyConfusion(5));var r=Sample(65535);ushort hp=b.PlayerHp;
        var action=b.UseMove(MoveId.Tackle,r);
        // Mudkip L20, IV31: Atk39/Def31; floor(floor(10*40*39/31)/50)+2=12.
        Assert.Equal((ushort)(hp-12),b.PlayerHp);Assert.Equal((byte)35,b.PlayerPp[MoveId.Tackle]);
        Assert.Equal((byte)4,b.PlayerVolatile.ConfusionTurns);Assert.Equal((0u,0u,0xffff0000u,1u),action.RandomState);
    }
    [Fact] public void StagesAffectSelfHitButHugePowerDoesNotModifyItsBaseDamage()
    {
        foreach(ushort ability in new ushort[]{0,37,74,62})
        {
            var b=Battle(ability);b.PlayerStages[Stat.Attack]=8;b.PlayerStages[Stat.Defense]=4;
            b.PlayerVolatile.TryApplyConfusion(5);ushort hp=b.PlayerHp;b.UseMove(MoveId.Tackle,Sample(65535));
            Assert.Equal((ushort)(hp-43),b.PlayerHp);
        }
    }
    [Fact] public void SelfKoStopsTheOtherActionAndPreservesItsPp()
    {
        var b=Battle();var mon=Mon();b.SwitchPlayer(PartyPokemon.Create(1,mon,[new((int)MoveId.Tackle,35,35)],currentHp:1));
        b.PlayerVolatile.TryApplyConfusion(5);var r=new Sfc32Random(7);
        // Opponent response is isolated from order RNG. Its own confusion self-KO follows the same canceler.
        b.SwitchOpponent(PartyPokemon.Create(2,Mon(SpeciesId.Zigzagoon),[new((int)MoveId.Growl,40,40)],currentHp:1));
        b.OpponentVolatile.TryApplyConfusion(5);
        for(uint seed=0;seed<100&&b.Status==BattleStatus.AwaitingAction;seed++)
        {
            var next=Battle();next.SwitchOpponent(PartyPokemon.Create(2,Mon(SpeciesId.Zigzagoon),[new((int)MoveId.Growl,40,40)],currentHp:1));next.OpponentVolatile.TryApplyConfusion(5);
            r=new(seed);var t=next.ResolveOpponentResponse(MoveId.Growl,ref r);
            if(!t.Opponent.PreventedByConfusion)continue;
            Assert.Equal(BattleStatus.Won,t.Status);Assert.Equal((ushort)0,t.OpponentHp);Assert.Equal((byte)40,next.OpponentPp[MoveId.Growl]);return;
        }
        Assert.Fail("Expected an independently checked confusion self-hit branch in the bounded seed set.");
    }
    [Fact] public void PrimaryImmunityAndDuplicateRejectBeforeAccuracyOrDurationDraw()
    {
        var b=Battle();b.SwitchOpponent(PartyPokemon.Create(2,Mon(SpeciesId.Zigzagoon,20),[new((int)MoveId.Growl,40,40)]));
        var r=Sample(10000);var before=r.State;var action=b.UseMove(MoveId.ConfuseRay,r);
        Assert.Equal((byte)0,b.OpponentVolatile.ConfusionTurns);Assert.Equal(before,action.RandomState);
        b=Battle();b.OpponentVolatile.TryApplyConfusion(3);r=Sample(10000);action=b.UseMove(MoveId.ConfuseRay,r);
        Assert.Equal(before,action.RandomState);Assert.Equal((byte)3,b.OpponentVolatile.ConfusionTurns);
    }
    [Fact] public void FlinchPrecedesConfusionAndSwitchClearsIt()
    {
        var b=Battle();b.PlayerVolatile.TryApplyConfusion(5);b.PlayerVolatile.TryApplyFlinch(false);
        var r=Sample(65535);var before=r.State;var action=b.UseMove(MoveId.Tackle,r);
        Assert.Equal(before,action.RandomState);Assert.Equal((byte)5,b.PlayerVolatile.ConfusionTurns);
        b.SwitchPlayer(PartyPokemon.Create(8,Mon(),[new((int)MoveId.Tackle,35,35)]));Assert.Equal((byte)0,b.PlayerVolatile.ConfusionTurns);
    }
    [Fact] public void DurationIsTwoToFiveAndNoTurnEndDecrement()
    {
        var v=new BattleVolatileState();Assert.True(v.TryApplyConfusion(2));Assert.False(v.TryApplyConfusion(5));
        v.ClearTurnEnd();Assert.Equal((byte)2,v.ConfusionTurns);Assert.True(v.AdvanceConfusion());Assert.False(v.AdvanceConfusion());
    }
    [Fact] public void DamagingConfusionNowDeclaresTheSourceTenPercentAdditionalEffect()
    {
        var effect=Assert.Single(MoveCatalog.Get(MoveId.Confusion).SecondaryEffects!);
        Assert.Equal(SecondaryEffectKind.Confusion,effect.Kind);Assert.Equal((byte)10,effect.Chance);
    }
    [Fact] public void FourActiveUsesTheSamePrimaryApplicationAndOwnedPpBoundary()
    {
        static PartyPokemon Member(uint id,MoveId move)
        {var m=MoveCatalog.Get(move);return PartyPokemon.Create(id,Mon(),[new((int)move,m.Pp,m.Pp)]);}
        var b=new BattleState(new[]{Member(1,MoveId.ConfuseRay),Member(2,MoveId.Withdraw),Member(3,MoveId.Withdraw),Member(4,MoveId.Withdraw)});
        var r=new Sfc32Random(1);var turn=b.ResolveDoublesTurn(new[]{new DoublesMoveChoice067(0,MoveId.ConfuseRay,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)},ref r);
        var action=turn.Actions.Single(a=>a.Actor==0).Result;
        Assert.True(Assert.Single(action.SecondaryEffects!).Applied);
        Assert.Equal((byte)9,b.ParticipantSnapshots()[0].Member.Moves[0].CurrentPp);
        Assert.Equal(0,turn.Actions.Count(a=>a.Result.ConfusionDamage>0&&a.Actor!=1));
    }
    [Fact] public void ExpirationDoesNotRollAndDoesNotSkipNormalActionOrResiduals()
    {
        var a=Battle();var b=Battle();a.PlayerVolatile.TryApplyConfusion(2);a.PlayerVolatile.AdvanceConfusion();
        var x=a.UseMove(MoveId.Tackle,Sample(65535));var y=b.UseMove(MoveId.Tackle,Sample(65535));
        Assert.Equal(x,y);Assert.Equal((byte)0,a.PlayerVolatile.ConfusionTurns);Assert.Equal((byte)34,a.PlayerPp[MoveId.Tackle]);
    }
}

using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class SpreadDamage067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.WorkUp,byte level=100,ushort? hp=null,ushort ability=0,SpeciesId species=SpeciesId.Mudkip)
        =>PartyPokemon.Create(id,new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp);
    private static DoublesMoveChoice067[] Choices(MoveId move,int actor=0)
        =>Enumerable.Range(0,4).Select(id=>new DoublesMoveChoice067(id,id==actor?move:MoveId.WorkUp,id==actor?(actor&1)^1:id)).ToArray();
    [Theory]
    [InlineData(MoveId.RazorLeaf)] [InlineData(MoveId.Swift)] [InlineData(MoveId.AirCutter)]
    [InlineData(MoveId.PetalBlizzard)] [InlineData(MoveId.DazzlingGleam)] [InlineData(MoveId.LandsWrath)]
    [InlineData(MoveId.OriginPulse)] [InlineData(MoveId.PrecipiceBlades)] [InlineData(MoveId.BrutalSwing)]
    [InlineData(MoveId.GlacialLance)] [InlineData(MoveId.AstralBarrage)]
    public void OriginalEffectFreeSpreadRowsHaveOneActorActionAndIndependentRecipientRecords(MoveId move)
    {
        var battle=new BattleState(new[]{Mon(1,move,5),Mon(2),Mon(3),Mon(4)});var random=new Sfc32Random(39);
        var turn=battle.ResolveDoublesTurn(Choices(move),ref random);var result=turn.Actions.Single(a=>a.Actor==0).Result;
        Assert.True(result.Executed);Assert.Equal(BattleStatus.AwaitingAction,turn.Status);Assert.Equal(4,turn.Actions.Count);
        Assert.Equal(BattleSourceRules.Target(move)=="TARGET_BOTH"?new[]{1,3}:new[]{2,1,3},result.SpreadTargets!.Select(t=>t.Target));
        Assert.Equal(MoveCatalog.Get(move).Pp-1,turn.Participants[0].Member.Moves[0].CurrentPp);Assert.All(result.SpreadTargets!,t=>Assert.True(t.HpAfter<=t.HpBefore));
        Assert.Contains(result.SpreadTargets!,t=>t.Damage is{} d&&d.Damage>0);
    }
    [Theory]
    [InlineData(1u,1u)] [InlineData(2u,1u)] [InlineData(3u,2u)] [InlineData(4u,3u)]
    [InlineData(5u,4u)] [InlineData(6u,4u)] [InlineData(7u,5u)] [InlineData(8u,6u)]
    public void SpreadUsesSourceNearestHalfDownRatherThanFloorOrFinalDamageScaling(uint input,uint expected)
    {
        Assert.Equal(expected,SourceDamagePhaseRules067.ApplyTargetModifier(input,2));Assert.Equal(expected,SourceDamagePhaseRules067.ApplyTargetModifier(input,3));Assert.Equal(input,SourceDamagePhaseRules067.ApplyTargetModifier(input,1));
    }
    [Fact]
    public void SharedDamageCalculatorAppliesSpreadRoundingBeforeCriticalAndRoll()
    {
        var move=new MoveData(MoveId.Tackle,"Vector",40,100,35,PokemonType.Normal,MoveCategory.Physical);
        // Base damage5 -> spread4 -> critical6. Scaling the final critical7 would give5.
        var value=DamageCalculator.CalculateRaw(5,20,20,move,true,false,1,randomize:false,presentTargets:2);Assert.Equal(6u,value.Damage);
        Assert.Equal(7u,DamageCalculator.CalculateRaw(5,20,20,move,true,false,1,randomize:false).Damage);
    }
    [Fact]
    public void ImmuneFoeStillCountsAsPresentButConsumesNoAccuracyCriticalOrDamageDraw()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.LandsWrath,30),Mon(2,species:SpeciesId.Wingull),Mon(3),Mon(4,species:SpeciesId.Nosepass)});var random=new Sfc32Random(39);var oracle=random;for(int i=0;i<8;i++)oracle.Next16();
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.LandsWrath),ref random);var targets=turn.Actions.Single(a=>a.Actor==0).Result.SpreadTargets!;
        Assert.Null(targets[0].Accuracy);Assert.Null(targets[0].Damage);Assert.Equal(targets[0].HpBefore,targets[0].HpAfter);Assert.Equal(oracle.Capture(),random.Capture());
        var damage=targets[1].Damage!.Value;
        // Mudkip30 Attack56 against Nosepass100 Defense306 gives base6; two
        // present foes produce half-down4 even though Wingull is immune.
        uint beforeRoll=targets[1].Critical!.Value.IsCritical?6u:4u;Assert.Equal(beforeRoll*damage.RollPercent/100*2,damage.Damage);
    }
    [Fact]
    public void AccuracyIsPreparedForAllTargetsBeforeTheFirstDamageRoll()
    {
        bool found=false;
        for(uint seed=0;seed<128&&!found;seed++)
        {
            var random=new Sfc32Random(seed);var oracle=random;for(int i=0;i<5;i++)oracle.Next16();
            byte a=(byte)(100u*oracle.Next16()>>16),b=(byte)(100u*oracle.Next16()>>16);if((a>=15)==(b>=15))continue;
            found=true;oracle.Next16();oracle.Next16();oracle.Next16();
            var battle=new BattleState(new[]{Mon(1,MoveId.OriginPulse,5),Mon(2),Mon(3),Mon(4)});var turn=battle.ResolveDoublesTurn(Choices(MoveId.OriginPulse),ref random);var targets=turn.Actions.Single(t=>t.Actor==0).Result.SpreadTargets!;
            Assert.Equal(a,targets[0].Accuracy!.Value.Roll);Assert.Equal(b,targets[1].Accuracy!.Value.Roll);Assert.Single(targets,t=>t.Damage is not null);Assert.Equal(oracle.Capture(),random.Capture());
            Assert.Equal(24u,targets.Single(t=>t.Damage is not null).Critical!.Value.Before.Counter);
        }
        Assert.True(found);
    }
    [Fact]
    public void FoesAndAllyDamageUsesAbsoluteCalcOrderAndRelativeHpEventOrder()
    {
        var battle=new BattleState(new[]{Mon(1),Mon(2),Mon(3),Mon(4,MoveId.PetalBlizzard,5)});var random=new Sfc32Random(39);var oracle=random;for(int i=0;i<12;i++)oracle.Next16();
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.PetalBlizzard,3),ref random);var targets=turn.Actions.Single(a=>a.Actor==3).Result.SpreadTargets!;
        Assert.Equal(new[]{1,0,2},targets.Select(t=>t.Target));Assert.Equal(new[]{22u,24u,26u},targets.OrderBy(t=>t.Target).Select(t=>t.Critical!.Value.Before.Counter));Assert.Equal(oracle.Capture(),random.Capture());
    }
    [Fact]
    public void BothKoCommitInOneActionWithPreparedDamageAndBothLethalDraws()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.DazzlingGleam,100),Mon(2,level:1,hp:1),Mon(3,level:1),Mon(4,level:1,hp:1)});var random=new Sfc32Random(39);var oracle=random;for(int i=0;i<11;i++)oracle.Next16();
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.DazzlingGleam),ref random);var action=Assert.Single(turn.Actions);Assert.Equal(0,action.Actor);Assert.Equal(BattleStatus.Won,turn.Status);Assert.Equal(oracle.Capture(),random.Capture());
        Assert.All(action.Result.SpreadTargets!,t=>{Assert.Equal(0,t.HpAfter);Assert.NotNull(t.Survival);});Assert.Equal(25u,action.Result.SpreadTargets![1].Critical!.Value.Before.Counter);Assert.Null(turn.NextTieIndex);
        Assert.Equal(30,turn.Participants[1].Member.Moves[0].CurrentPp);Assert.Equal(30,turn.Participants[3].Member.Moves[0].CurrentPp);
    }
    [Fact]
    public void SpreadPpCountsBothOpposingPressureAbilitiesOnlyOncePerAction()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.Swift,5),Mon(2,ability:46),Mon(3,ability:46),Mon(4,ability:46)});var random=new Sfc32Random(39);
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.Swift),ref random);Assert.Equal(MoveCatalog.Get(MoveId.Swift).Pp-3,turn.Participants[0].Member.Moves[0].CurrentPp);
    }
    [Theory]
    [InlineData(0)] [InlineData(5)]
    public void LethalBoundaryAlwaysDrawsEvenWithoutSurvivalAndSturdyNeedsFullHp(ushort ability)
    {
        var random=new Sfc32Random(39);var oracle=random;ushort expected=oracle.Next16();
        var result=SourceDamagePhaseRules067.AdjustLethal(100,30,30,ability,ref random)!;
        Assert.Equal(expected,result.Sample);Assert.Equal(expected%100,result.Roll);Assert.Equal(ability==5?29u:100u,result.Adjusted);Assert.Equal(oracle.Capture(),random.Capture());
        random=new(39);Assert.Equal(100u,SourceDamagePhaseRules067.AdjustLethal(100,29,30,5,ref random)!.Adjusted);
        random=new(39);var before=random.Capture();Assert.Null(SourceDamagePhaseRules067.AdjustLethal(29,30,30,5,ref random));Assert.Equal(before,random.Capture());
    }
    [Fact]
    public void SturdyPersistsInTheSharedSingleBattleAndCannotSaveAnAlreadyDamagedTarget()
    {
        var player=Mon(1,MoveId.Tackle,100);var foe=Mon(2,level:1,ability:5);var battle=new BattleState(player.Pokemon,foe.Pokemon,[MoveId.Tackle],[MoveId.WorkUp],deferVictoryRewards:true);battle.SwitchOpponent(foe);var random=new Sfc32Random(39);
        var first=battle.ResolveTurn(MoveId.Tackle,ref random);Assert.Equal(BattleStatus.AwaitingAction,first.Status);Assert.Equal(1,battle.OpponentHp);Assert.True(first.Player.Survival!.Sturdy);Assert.True(first.Opponent.Executed);
        var second=battle.ResolveTurn(MoveId.Tackle,ref random);Assert.Equal(BattleStatus.Won,second.Status);Assert.False(second.Player.Survival!.Sturdy);Assert.False(second.Opponent.Executed);
    }
}

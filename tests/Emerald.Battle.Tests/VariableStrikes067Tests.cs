using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class VariableStrikes067Tests
{
    private static Sfc32Random Sample(ushort value){Sfc32Random r=default;r.Restore(new Sfc32State((uint)value<<16,0,0,0,1));return r;}
    [Theory][InlineData(0,2)][InlineData(22937,2)][InlineData(22938,3)][InlineData(45875,3)][InlineData(45876,4)][InlineData(55705,4)][InlineData(55706,5)][InlineData(65535,5)]
    public void NativeWeightedBucketEdgesConsumeOneSample(ushort sample,int count)
    {var rng=Sample(sample);var result=SourceVariableStrikes067.Roll(0,null,ref rng);Assert.Equal(count,result.Count);Assert.Equal("Weighted",result.Reason);Assert.Equal(result.Before.Counter+1,result.After.Counter);Assert.Equal(sample,result.Sample);}
    [Theory][InlineData(32767,4)][InlineData(32768,5)]
    public void LoadedDiceUsesNativeUniformAndDoesNotConsumeTheItem(ushort sample,int count)
    {var rng=Sample(sample);var result=SourceVariableStrikes067.Roll(0,ItemId.LoadedDice,ref rng);Assert.Equal(count,result.Count);Assert.Equal("LoadedDice",result.Reason);Assert.Equal(1u,rng.Capture().Counter);}
    [Fact] public void SkillLinkPrecedesDiceWithoutAnyDrawAndKlutzDisablesDice()
    {var r=Sample(26915);var original=r.Capture();Assert.Equal(5,SourceVariableStrikes067.Roll(92,ItemId.LoadedDice,ref r).Count);Assert.Equal(original,r.Capture());var klutz=SourceVariableStrikes067.Roll(103,ItemId.LoadedDice,ref r);Assert.Equal(3,klutz.Count);Assert.Equal("Weighted",klutz.Reason);}
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,SpeciesId species=SpeciesId.Mudkip,byte level=30,ItemId? item=null)
        =>PartyPokemon.Create(id,new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(MoveId.DoubleSlap)][InlineData(MoveId.CometPunch)][InlineData(MoveId.FuryAttack)][InlineData(MoveId.PinMissile)][InlineData(MoveId.SpikeCannon)][InlineData(MoveId.Barrage)][InlineData(MoveId.FurySwipes)][InlineData(MoveId.BoneRush)][InlineData(MoveId.ArmThrust)][InlineData(MoveId.BulletSeed)][InlineData(MoveId.IcicleSpear)][InlineData(MoveId.RockBlast)][InlineData(MoveId.TailSlap)]
    public void ThirteenMovesUseSharedFiveStrikeExecutorWithOnePressureCost(MoveId move)
    {
        var s=Single(Mon(1,move,92,item:ItemId.LoadedDice),Mon(2,ability:46,level:100));var r=new Sfc32Random(1);var t=s.ResolveTurn(move,ref r,MoveId.Withdraw);
        Assert.Equal(5,t.Player.FixedStrikes!.Applied);Assert.Equal("SkillLink",t.Player.StrikeCount!.Reason);Assert.Equal(t.Player.StrikeCount.Before,t.Player.StrikeCount.After);Assert.Equal(MoveCatalog.Get(move).Pp-2,s.PlayerPp[move]);Assert.Equal(ItemId.LoadedDice,s.PlayerHeldItem);
    }
    [Fact] public void CountDrawIsBeforeAccuracyAndStillOccursOnAMiss()
    {
        var s=Single(Mon(1,MoveId.FuryAttack,species:SpeciesId.Treecko),Mon(2));s.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;s.OpponentAccuracyStages[AccuracyStat.Evasion]=12;var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.FuryAttack,ref r,MoveId.Withdraw);
        Assert.False(t.Player.Hit);Assert.Null(t.Player.FixedStrikes);Assert.Equal("Weighted",t.Player.StrikeCount!.Reason);Assert.Equal(t.Player.StrikeCount.After.Counter+1,t.Player.Accuracy!.Value.RandomState.Counter);Assert.Equal(19,s.PlayerPp[MoveId.FuryAttack]);
    }
    [Fact] public void TypeImmunityPrecedesHitCountRng()
    {
        var s=Single(Mon(1,MoveId.BoneRush,species:SpeciesId.Treecko),Mon(2,species:SpeciesId.Taillow));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.BoneRush,ref r,MoveId.Withdraw);Assert.Null(t.Player.StrikeCount);Assert.Null(t.Player.FixedStrikes);Assert.Equal(0u,t.Player.Damage!.Value.Damage);Assert.Equal(9,s.PlayerPp[MoveId.BoneRush]);
    }
    [Fact] public void FixedStrikesIgnoreSkillLinkAndDice()
    {
        var s=Single(Mon(1,MoveId.DoubleKick,92,item:ItemId.LoadedDice),Mon(2));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleKick,ref r,MoveId.Withdraw);Assert.Equal(2,t.Player.FixedStrikes!.Applied);Assert.Null(t.Player.StrikeCount);Assert.Equal(ItemId.LoadedDice,s.PlayerHeldItem);
    }
}

using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class CurrentHpPower067Tests
{
    private static PersistentPokemon Mon()=>new(SpeciesId.Treecko,30,ExperienceTables.For(GrowthRate.MediumSlow,30),NatureId.Hardy,IndividualValues.Max,new(),0);
    private static DamageInput Input(MoveId move,ushort hp)=>new(Mon(),Mon(),move,Randomize:false,CurrentHp:hp);
    [Theory][InlineData(73,150)][InlineData(30,61)][InlineData(29,59)][InlineData(1,2)][InlineData(0,1)]
    public void UserHpRowsFloorCurrentHpAndPreserveMinimum(ushort hp,ushort expected)
    {foreach(var move in new[]{MoveId.Eruption,MoveId.WaterSpout,MoveId.DragonEnergy})Assert.Equal(expected,SourceConditionalPower067.Intrinsic(MoveCatalog.Get(move),Input(move,hp)).Power);}
    [Theory][InlineData(1,200)][InlineData(3,200)][InlineData(4,150)][InlineData(7,150)][InlineData(8,100)][InlineData(15,100)][InlineData(16,80)][InlineData(25,80)][InlineData(26,40)][InlineData(50,40)][InlineData(51,20)][InlineData(73,20)]
    public void FlailRowsUseInclusiveScaledFractionTable(ushort hp,ushort expected)
    {foreach(var move in new[]{MoveId.Flail,MoveId.Reversal})Assert.Equal(expected,SourceConditionalPower067.Intrinsic(MoveCatalog.Get(move),Input(move,hp)).Power);}
    [Theory][InlineData(29,88)][InlineData(30,61)]
    public void TechnicianUsesCurrentPowerDespiteDeclared150(ushort hp,ushort expected)
    {var move=SourceConditionalPower067.Intrinsic(MoveCatalog.Get(MoveId.Eruption),Input(MoveId.Eruption,hp));Assert.Equal(expected,SourcePowerRules067.Apply(move,101).Power);Assert.Equal(150,MoveCatalog.Get(MoveId.Eruption).Power);}
    [Fact]public void PositiveFractionBelowOneUsesFirstFlailBucket()
    {var mon=Mon() with{Level=100,Experience=ExperienceTables.For(GrowthRate.MediumSlow,100)};var input=Input(MoveId.Flail,1) with{Attacker=mon};Assert.True(mon.CalculateStats().Hp>48);Assert.Equal(200,SourceConditionalPower067.Intrinsic(MoveCatalog.Get(MoveId.Flail),input).Power);}
    [Theory][InlineData(MoveId.Eruption,104)][InlineData(MoveId.Flail,67)]
    public void ExistingAiUsesOwnedCurrentHpWithoutMutation(MoveId move,int expectedScore)
    {
        var actor=Mon() with{AbilityId=101};var state=new BattleState(Mon(),actor,[MoveId.Withdraw],[move]);state.SwitchOpponent(PartyPokemon.Create(2,actor,[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:1));
        var score=new SourceBackedTrainerActionPolicy((TrainerAiFlags)0).Decide(state).CandidateScores[move];Assert.Equal(expectedScore,score);Assert.Equal(1,state.OpponentHp);Assert.Equal(MoveCatalog.Get(move).Pp,state.OpponentPp[move]);
    }
}

using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class SpeedPower067Tests
{
    private static PersistentPokemon Mon(byte level=30)=>new(SpeciesId.Treecko,level,ExperienceTables.For(GrowthRate.MediumSlow,level),NatureId.Hardy,IndividualValues.Max,new(),0);
    private static DamageInput Input(MoveId move,ushort user,ushort target)=>new(Mon(),Mon(),move,Randomize:false,AttackerSpeed:user,DefenderSpeed:target);
    [Theory][InlineData(0,10,40)][InlineData(9,10,40)][InlineData(10,10,60)][InlineData(19,10,60)][InlineData(20,10,80)][InlineData(29,10,80)][InlineData(30,10,120)][InlineData(39,10,120)][InlineData(40,10,150)][InlineData(500,10,150)]
    public void ElectroBallUsesIntegerSpeedQuotientAndTable(ushort user,ushort target,ushort expected)
    {Assert.Equal(expected,SourceConditionalPower067.Intrinsic(MoveCatalog.Get(MoveId.ElectroBall),Input(MoveId.ElectroBall,user,target)).Power);}
    [Theory][InlineData(0,10,1)][InlineData(100,0,1)][InlineData(100,100,26)][InlineData(100,236,60)][InlineData(100,240,61)][InlineData(1,100,150)]
    public void GyroBallUsesFloorPlusOneCapAndZeroUser(ushort user,ushort target,ushort expected)
    {Assert.Equal(expected,SourceConditionalPower067.Intrinsic(MoveCatalog.Get(MoveId.GyroBall),Input(MoveId.GyroBall,user,target)).Power);}
    [Theory][InlineData(100,236,90)][InlineData(100,240,61)]
    public void GyroCurrentPowerControlsTechnician(ushort user,ushort target,ushort expected)
    {Assert.Equal(expected,SourcePowerRules067.Apply(SourceConditionalPower067.Intrinsic(MoveCatalog.Get(MoveId.GyroBall),Input(MoveId.GyroBall,user,target)),101).Power);}
    [Fact]public void ZeroSpeedIsPreservedAndDoesNotTieWithOne()
    {Assert.Equal(0,ActionOrderResolver.EffectiveSpeed(5,0,true));Assert.False(ActionOrderResolver.PlayerFirst(0,0,0,1,0));Assert.True(ActionOrderResolver.PlayerFirst(0,0,0,1,0,true));}
    [Fact]public void PureElectroBallRejectsZeroDivisorWithoutMutatingCatalog()
    {Assert.Throws<NotSupportedException>(()=>SourceConditionalPower067.Intrinsic(MoveCatalog.Get(MoveId.ElectroBall),Input(MoveId.ElectroBall,10,0)));Assert.Equal(1,MoveCatalog.Get(MoveId.ElectroBall).Power);}
    [Fact]public void PotentialZeroTargetIsRejectedBeforePpRngOrHpCommit()
    {var state=new BattleState(Mon(),Mon(1),[MoveId.ElectroBall],[MoveId.Withdraw]);var random=new Sfc32Random(0);var before=random.Capture();var hp=state.OpponentHp;Assert.Throws<NotSupportedException>(()=>state.ResolveTurn(MoveId.ElectroBall,ref random,MoveId.Withdraw));Assert.Equal(before,random.Capture());Assert.Equal(hp,state.OpponentHp);Assert.Equal(10,state.PlayerPp[MoveId.ElectroBall]);}
    [Fact]public void PotentialLowSpeedReserveIsRejectedBeforeDoublesCommit()
    {
        PartyPokemon Member(uint id,byte level,MoveId move)=>PartyPokemon.Create(id,Mon(level),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)]);
        var battle=new BattleState([Member(1,30,MoveId.ElectroBall),Member(2,30,MoveId.Withdraw),Member(3,30,MoveId.Withdraw),Member(4,30,MoveId.Withdraw)],opponentReserves:[Member(6,1,MoveId.Withdraw)]);
        var random=new Sfc32Random(0);var before=random.Capture();
        Assert.Throws<NotSupportedException>(()=>battle.ResolveDoublesTurn([new(0,MoveId.ElectroBall,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref random));Assert.Equal(before,random.Capture());Assert.Equal(10,battle.ParticipantSnapshots()[0].Member.Moves[0].CurrentPp);
    }
    [Theory][InlineData(MoveId.ThunderWave)][InlineData(MoveId.Toxic)][InlineData(MoveId.PoisonPowder)][InlineData(MoveId.SleepPowder)]
    public void TechnicianHasNoPrimaryStatusOrRngCallbackOnEitherSide(MoveId move)
    {
        var user=Mon() with{Species=SpeciesId.Torchic};var target=Mon() with{Species=SpeciesId.Mudkip};
        var ordinary=new BattleState(user,target,[move],[MoveId.Withdraw]);var technician=new BattleState(user with{AbilityId=101},target with{AbilityId=101},[move],[MoveId.Withdraw]);
        var left=new Sfc32Random(0);var right=new Sfc32Random(0);ordinary.ResolveTurn(move,ref left,MoveId.Withdraw);technician.ResolveTurn(move,ref right,MoveId.Withdraw);
        Assert.Equal(left.Capture(),right.Capture());Assert.Equal(ordinary.OpponentStatus.Persistent,technician.OpponentStatus.Persistent);Assert.Equal(ordinary.PlayerPp[move],technician.PlayerPp[move]);Assert.Equal(ordinary.OpponentHp,technician.OpponentHp);
    }
    [Theory][InlineData(MoveId.GyroBall,10)][InlineData(MoveId.ElectroBall,12)]
    public void ExistingAiEstimateUsesCurrentOwnedSpeedStages(MoveId move,int expectedScore)
    {
        var battle=new BattleState(Mon(),Mon() with{Species=SpeciesId.Mudkip,AbilityId=101},[MoveId.Withdraw],[move,MoveId.Agility]);var random=new Sfc32Random(0);
        battle.ResolveTurn(MoveId.Withdraw,ref random,MoveId.Agility);var hp=battle.PlayerHp;var pp=battle.OpponentPp[move];
        // Native integer goldens: speed76vs56; Gyro28 after Technician, Electro90.
        // Hardy/maxIV30 Treecko Def35/SpDef47; after Withdraw Def52, SpDef unchanged.
        var decision=new SourceBackedTrainerActionPolicy((TrainerAiFlags)0).Decide(battle);
        Assert.Equal(expectedScore,decision.CandidateScores[move]);Assert.Equal(hp,battle.PlayerHp);Assert.Equal(pp,battle.OpponentPp[move]);
    }
}

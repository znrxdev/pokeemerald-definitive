using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class AttackingStatOwnership067Tests
{
    private static PersistentPokemon Mon(SpeciesId species)=>new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),0);
    [Theory][InlineData(MoveId.FoulPlay,35)][InlineData(MoveId.BodyPress,19)]
    public void PlainAndStagedDamageUseTheReviewedRawStatOwner(MoveId move,uint expected)
    {
        var input=new DamageInput(Mon(SpeciesId.Treecko),Mon(SpeciesId.Mudkip),move,Randomize:false);
        Assert.Equal(expected,DamageCalculator.Calculate(input).Damage);Assert.Equal(expected,DamageCalculator.Calculate(input,6,6).Damage);Assert.Equal(MoveCategory.Physical,MoveCatalog.Get(move).Category);
    }
    [Fact]public void FoulPlayUsesTargetRawAttackAndUserBurn()
    {
        var input=new DamageInput(Mon(SpeciesId.Treecko),Mon(SpeciesId.Mudkip),MoveId.FoulPlay,Randomize:false);var changedUser=input with{Attacker=Mon(SpeciesId.Duskull)};
        Assert.Equal(35u,DamageCalculator.Calculate(changedUser).Damage);Assert.Equal(17u,DamageCalculator.Calculate(input with{Burned=true}).Damage);Assert.Equal(35u,DamageCalculator.Calculate(input with{DefenderStatus=PrimaryStatusCondition.Burn}).Damage);
    }
    [Theory][InlineData(MoveId.FoulPlay,24,52)][InlineData(MoveId.BodyPress,13,28)]
    public void CriticalIgnoresNegativeSelectedAttackStage(MoveId move,uint ordinary,uint critical)
    {var input=new DamageInput(Mon(SpeciesId.Treecko),Mon(SpeciesId.Mudkip),move,Randomize:false);Assert.Equal(ordinary,DamageCalculator.Calculate(input,5,6).Damage);Assert.Equal(critical,DamageCalculator.Calculate(input with{Critical=true},5,6).Damage);}
    [Theory][InlineData(109)]
    public void UnreviewedAttackModifierOwnerRejectsBeforeCommit(ushort ability)
    {var state=new BattleState(Mon(SpeciesId.Treecko) with{AbilityId=ability},Mon(SpeciesId.Mudkip),[MoveId.BodyPress],[MoveId.Withdraw]);var random=new Sfc32Random(0);var before=random.Capture();Assert.Throws<NotSupportedException>(()=>state.ResolveTurn(MoveId.BodyPress,ref random,MoveId.Withdraw));Assert.Equal(before,random.Capture());Assert.Equal(10,state.PlayerPp[MoveId.BodyPress]);}
    [Theory][InlineData(MoveId.BodyPress,MoveId.Growl,MoveId.IronDefense,58)][InlineData(MoveId.FoulPlay,MoveId.SwordsDance,MoveId.Withdraw,64)]
    public void AiSelectsOwnedCurrentStageWithoutMutatingTheBattle(MoveId move,MoveId playerSetup,MoveId opponentSetup,int expected)
    {var state=new BattleState(Mon(SpeciesId.Treecko),Mon(SpeciesId.Mudkip),[playerSetup],[move,opponentSetup]);var rng=new Sfc32Random(0);state.ResolveTurn(playerSetup,ref rng,opponentSetup);var hp=state.PlayerHp;var pp=state.OpponentPp[move];var choice=new SourceBackedTrainerActionPolicy((TrainerAiFlags)0).Decide(state);Assert.Equal(expected,choice.CandidateScores[move]);Assert.Equal(hp,state.PlayerHp);Assert.Equal(pp,state.OpponentPp[move]);}
}

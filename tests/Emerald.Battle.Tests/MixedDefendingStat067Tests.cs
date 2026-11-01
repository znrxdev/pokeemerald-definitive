using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class MixedDefendingStat067Tests
{
    private static PersistentPokemon Mon(SpeciesId species=SpeciesId.Treecko,ushort ability=0)=>new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability);
    [Theory][InlineData(MoveId.Psyshock,30)][InlineData(MoveId.Psystrike,37)][InlineData(MoveId.SecretSword,31)]
    public void SpecialAttackVersusDefenseRetainsSpecialCategory(MoveId move,uint expected)
    {
        var input=new DamageInput(Mon(SpeciesId.Mudkip),Mon(),move,Randomize:false);
        Assert.Equal(expected,DamageCalculator.Calculate(input).Damage);Assert.Equal(expected,DamageCalculator.Calculate(input,6,6).Damage);
        Assert.Equal(MoveCategory.Special,MoveCatalog.Get(move).Category);Assert.Equal(Stat.Defense,SourceDirectMoveCatalog067.DefendingStat(MoveCatalog.Get(move)));Assert.Equal(expected,DamageCalculator.Calculate(input with{Burned=true}).Damage);
    }
    [Fact]public void CriticalBypassesPositiveDefenseStageButNotRawDefense()
    {
        var input=new DamageInput(Mon(SpeciesId.Mudkip),Mon(),MoveId.Psyshock,Randomize:false);
        Assert.Equal(16u,DamageCalculator.Calculate(input,6,8).Damage);Assert.Equal(45u,DamageCalculator.Calculate(input with{Critical=true},6,8).Damage);
    }
    [Fact]public void OrdinarySpecialRowsStillUseSpecialDefense()
    {Assert.Equal(Stat.SpecialDefense,SourceDirectMoveCatalog067.DefendingStat(MoveCatalog.Get(MoveId.WaterGun)));Assert.Equal(Stat.Defense,SourceDirectMoveCatalog067.DefendingStat(MoveCatalog.Get(MoveId.Scratch)));}
    [Fact]public void UnreviewedDefensiveAbilityRejectsBeforeCommandCommit()
    {
        var battle=new BattleState(Mon(),Mon(SpeciesId.Mudkip,169),[MoveId.Psyshock],[MoveId.Withdraw]);var rng=new Sfc32Random(0);var before=rng.Capture();
        Assert.Throws<NotSupportedException>(()=>battle.ResolveTurn(MoveId.Psyshock,ref rng,MoveId.Withdraw));Assert.Equal(before,rng.Capture());Assert.Equal(10,battle.PlayerPp[MoveId.Psyshock]);
    }
    [Fact]public void ExistingAiUsesDefenseStageRatherThanAmnesiaStage()
    {
        var battle=new BattleState(Mon(),Mon(SpeciesId.Mudkip),[MoveId.Amnesia],[MoveId.Psyshock]);var rng=new Sfc32Random(0);battle.ResolveTurn(MoveId.Amnesia,ref rng,MoveId.Psyshock);
        var hp=battle.PlayerHp;var pp=battle.OpponentPp[MoveId.Psyshock];var choice=new SourceBackedTrainerActionPolicy((TrainerAiFlags)0).Decide(battle);
        Assert.Equal(30,choice.CandidateScores[MoveId.Psyshock]);Assert.Equal(hp,battle.PlayerHp);Assert.Equal(pp,battle.OpponentPp[MoveId.Psyshock]);
    }
}

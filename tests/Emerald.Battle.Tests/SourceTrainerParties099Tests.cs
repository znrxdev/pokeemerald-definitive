using Emerald.Core;
using Xunit;
namespace Emerald.Battle.Tests;

public sealed class SourceTrainerParties099Tests
{
    private static readonly Sfc32State Initial=new(2883870643,3693124400,886027643,17,1);
    private static readonly Sfc32State After=new(4219752482,3692078307,922528,21,1);
    [Theory]
    [InlineData("TRAINER_RICK",265,265,4,4,19,19)]
    [InlineData("TRAINER_ALLEN",263,276,4,3,53,62)]
    [InlineData("TRAINER_TIANA",263,285,4,4,53,27)]
    public void SourceProfilesUseOneIndependentLocalRngVectorAndNativePartyFacts(string symbol,int first,int second,int firstLevel,int secondLevel,int firstAbility,int secondAbility)
    {
        var projection=SourceTrainerParties099.GenerateFromVerifiedLocalState(symbol,Initial);
        Assert.Equal(symbol,projection.SourceTrainerSymbol);Assert.Equal(Initial,projection.LocalBefore);Assert.Equal(After,projection.LocalAfter);
        // Independent Python transcript of source SFC32 + native PID/nature adjustment, not calls to this generator.
        Assert.Equal(new[]{2282023650u,3454598700u},projection.Party.Slots.Take(2).Select(m=>m!.Personality));
        Assert.Equal(new[]{first,second},projection.Party.Slots.Take(2).Select(m=>(int)m!.Pokemon.Species));Assert.Equal(new[]{firstLevel,secondLevel},projection.Party.Slots.Take(2).Select(m=>(int)m!.Pokemon.Level));Assert.Equal(new[]{firstAbility,secondAbility},projection.Party.Slots.Take(2).Select(m=>(int)m!.Pokemon.AbilityId));
        int[][] moves=symbol switch{"TRAINER_RICK"=>[[33,81],[33,81]],"TRAINER_ALLEN"=>[[33,45,28],[64,45]],_=>[[33,45,28],[33,71]]};
        int[][] pp=symbol switch{"TRAINER_RICK"=>[[35,40],[35,40]],"TRAINER_ALLEN"=>[[35,40,15],[35,40]],_=>[[35,40,15],[35,25]]};
        for(int i=0;i<2;i++)
        {
            var member=projection.Party.Slots[i]!;Assert.Equal(moves[i],member.Moves.Select(m=>m.MoveId));Assert.Equal(pp[i],member.Moves.Select(m=>(int)m.CurrentPp));Assert.All(member.Moves,m=>Assert.Equal(m.MaxPp,m.CurrentPp));
            Assert.Equal(new IndividualValues(),member.Pokemon.IVs);Assert.Equal(new EffortValues(),member.Pokemon.EVs);Assert.Equal(NatureId.Hardy,member.Pokemon.Nature);Assert.Equal(member.MaxHp,member.CurrentHp);Assert.Null(member.HeldItem);Assert.Equal(PrimaryStatusCondition.None,member.Status.Condition);
        }
    }
    [Fact]public void MismatchedTrainerIdentityRejectsBeforeBorrowingOrMutatingPlayerParty()
    {
        var pokemon=new PersistentPokemon(SpeciesId.Treecko,30,21760,NatureId.Hardy,IndividualValues.Max,new(),0);var players=new PartyState([PartyPokemon.Create(100,pokemon,[new((int)MoveId.QuickAttack,30,30)])]);players.SelectActive(0);
        var tiana=SourceTrainerParties099.GenerateFromVerifiedLocalState("TRAINER_TIANA",Initial);var before=players.Active;
        Assert.Throws<InvalidDataException>(()=>new TrainerBattleSession(players,"TRAINER_ALLEN",tiana,new FirstAvailableDamagingMovePolicy()));
        Assert.Throws<InvalidDataException>(()=>new TrainerBattleSession(players,tiana,new FirstAvailableDamagingMovePolicy()));Assert.Same(before,players.Active);
    }
    [Fact]public void MissingProfileOrWrongStreamNeverInventsTeamOrReplacementSeed()
    {
        Assert.Throws<NotSupportedException>(()=>SourceTrainerParties099.GenerateFromVerifiedLocalState("TRAINER_NOT_IMPORTED",Initial));
        Assert.Throws<ArgumentException>(()=>SourceTrainerParties099.GenerateFromVerifiedLocalState("TRAINER_ALLEN",Initial with{Stream=29}));
        Assert.Equal(17u,Initial.Counter);
    }
    [Theory][InlineData("TRAINER_ALLEN")][InlineData("TRAINER_TIANA")]
    public void OtherSourceTrainersCanResolveSupportedBattleActionsThroughTheExistingSession(string symbol)
    {
        var pokemon=new PersistentPokemon(SpeciesId.Treecko,30,21760,NatureId.Hardy,IndividualValues.Max,new(),0);var players=new PartyState([PartyPokemon.Create(100,pokemon,[new((int)MoveId.QuickAttack,30,30)])]);players.SelectActive(0);
        var projection=SourceTrainerParties099.GenerateFromVerifiedLocalState(symbol,Initial);var session=new TrainerBattleSession(players,symbol,projection,new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove));var random=new Sfc32Random(1);
        session.ResolveTurn(MoveId.QuickAttack,ref random);session.ResolveTurn(MoveId.QuickAttack,ref random);
        Assert.Equal(TrainerBattlePhase.Won,session.Phase);Assert.Equal(28,players.Active!.Moves[0].CurrentPp);Assert.All(session.TrainerParty.Slots.Take(2),m=>Assert.True(m!.IsFainted));Assert.Equal(2,session.ExperienceAwards098.Count);
    }
}

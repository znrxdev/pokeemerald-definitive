using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class TrainerTeamClosure130Tests
{
    private static readonly Sfc32State Initial=new(2883870643,3693124400,886027643,17,1);
    [Theory]
    [InlineData("TRAINER_CALVIN_1",5,"33,336")]
    [InlineData("TRAINER_GRUNT_PETALBURG_WOODS",9,"33,336,28")]
    [InlineData("TRAINER_GRUNT_RUSTURF_TUNNEL",11,"33,336,28,44")]
    public void OrdinarySourceTeamsUseLiteralLevelsMovesAndSharedLocalPersonality(string symbol,byte level,string moves)
    {
        var projection=SourceTrainerParties099.GenerateFromVerifiedLocalState(symbol,Initial);var mon=projection.Party.Active!;
        Assert.Equal(1,projection.Party.Count);Assert.Equal(SpeciesId.Poochyena,mon.Pokemon.Species);Assert.Equal(level,mon.Pokemon.Level);Assert.Equal(50,mon.Pokemon.AbilityId);
        Assert.Equal(2282023650u,mon.Personality);Assert.Equal(19u,projection.LocalAfter.Counter);Assert.Equal(Initial,projection.LocalBefore);
        Assert.Equal(moves,string.Join(',',mon.Moves.Select(m=>m.MoveId)));Assert.All(mon.Moves,m=>Assert.Equal(m.MaxPp,m.CurrentPp));Assert.Null(mon.HeldItem);Assert.Equal(NatureId.Hardy,mon.Pokemon.Nature);Assert.Equal(new IndividualValues(),mon.Pokemon.IVs);
    }
    [Theory][InlineData("TRAINER_CALVIN_1")][InlineData("TRAINER_GRUNT_PETALBURG_WOODS")][InlineData("TRAINER_GRUNT_RUSTURF_TUNNEL")]
    public void EveryProjectedInitialMoveCanExecuteThroughTheExistingTrainerSession(string symbol)
    {
        var moves=SourceTrainerParties099.GenerateFromVerifiedLocalState(symbol,Initial).Party.Active!.Moves;
        foreach(var move in moves)
        {
            var pokemon=new PersistentPokemon(SpeciesId.Mudkip,80,ExperienceTables.For(GrowthRate.MediumSlow,80),NatureId.Hardy,IndividualValues.Max,new(),0);
            var players=new PartyState([PartyPokemon.Create(130,pokemon,[new((int)MoveId.Withdraw,40,40)])]);players.SelectActive(0);
            var session=new TrainerBattleSession(players,symbol,SourceTrainerParties099.GenerateFromVerifiedLocalState(symbol,Initial),new FixedPolicy((MoveId)move.MoveId));var rng=new Sfc32Random(1);session.PrepareEntryEvents109(ref rng);
            var turn=session.ResolveTurn(MoveId.Withdraw,ref rng);Assert.True(turn.Opponent.Executed);Assert.Equal((MoveId)move.MoveId,turn.Opponent.Move);Assert.Equal(TrainerBattlePhase.Active,session.Phase);
            Assert.Equal(move.CurrentPp-1,session.TrainerParty.Active!.Moves.Single(m=>m.MoveId==move.MoveId).CurrentPp);Assert.Equal(39,players.Active!.Moves[0].CurrentPp);Assert.Equal(2282023650u,session.TrainerParty.Active.Personality);
        }
    }
    [Fact]public void EddieRemainsBlockedBecauseCovetHasNoExecutablePrimaryHandler()
        =>Assert.Throws<NotSupportedException>(()=>SourceTrainerParties099.GenerateFromVerifiedLocalState("TRAINER_EDDIE",Initial));
    private sealed class FixedPolicy(MoveId move):ITrainerActionPolicy{public MoveId SelectMove(BattleState battle)=>move;}
}

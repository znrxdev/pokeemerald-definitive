using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;

public sealed class TrainerLegalChoice129Tests
{
    private static PersistentPokemon Mon(SpeciesId species=SpeciesId.Mudkip,ushort ability=0)=>new(species,30,21760,NatureId.Hardy,IndividualValues.Max,new(),ability);
    [Theory][InlineData(MoveId.Tackle,SpeciesId.Duskull,0)][InlineData(MoveId.MudShot,SpeciesId.Mudkip,26)][InlineData(MoveId.WaterGun,SpeciesId.Mudkip,11)][InlineData(MoveId.ThunderShock,SpeciesId.Mudkip,10)]
    public void AnImmuneButLegalAttackIsStillChosenWithoutMutatingAnything(MoveId move,SpeciesId target,ushort ability)
    {
        var battle=new BattleState(Mon(target,ability),Mon(),[MoveId.Growl],[move]);var before=JsonSerializer.Serialize(battle.ParticipantSnapshots());
        var decision=new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove).Decide(battle);
        Assert.Equal(move,decision.Move);Assert.Equal(-1000,decision.Score);Assert.Equal("highest-legal-score",decision.Reason);Assert.False(decision.CanFaint);
        Assert.True(battle.CanSelectMove(move,false));Assert.Equal(before,JsonSerializer.Serialize(battle.ParticipantSnapshots()));Assert.Empty(battle.LastOrderPreparation);
    }
    [Theory][InlineData((TrainerAiFlags)0)][InlineData(TrainerAiFlags.TryToFaint)][InlineData(TrainerAiFlags.CheckBadMove)]
    public void StatusOnlyLegalMovesRemainAvailableRegardlessOfScoringFlags(TrainerAiFlags flags)
    {
        var battle=new BattleState(Mon(),Mon(),[MoveId.Growl],[MoveId.Withdraw,MoveId.Growl]);
        var decision=new SourceBackedTrainerActionPolicy(flags).Decide(battle);Assert.Equal(MoveId.Withdraw,decision.Move);Assert.Equal(0,decision.Score);Assert.False(decision.CanFaint);
    }
    [Fact]public void AnImportedTrainerWithStatusPpSpentCanAttackAnImmunePlayer()
    {
        var party=new PartyState([PartyPokemon.Create(129,Mon(SpeciesId.Duskull),[new((int)MoveId.Growl,40,40)])]);party.SelectActive(0);
        var projection=SourceTrainerParties099.GenerateFromVerifiedLocalState("TRAINER_RICK",new Sfc32Random(771).Capture());
        var session=new TrainerBattleSession(party,"TRAINER_RICK",projection,new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove));var rng=new Sfc32Random(1);session.PrepareEntryEvents109(ref rng);
        var foe=session.TrainerParty.Active! with{Moves=session.TrainerParty.Active!.Moves.Select(m=>m.MoveId==(int)MoveId.StringShot?m with{CurrentPp=0}:m).ToArray()};session.TrainerParty.SetSlot(session.TrainerParty.ActiveSlot,foe);session.Battle.SwitchOpponent(foe);
        ushort hp=party.Active!.CurrentHp;var turn=session.ResolveTurn(MoveId.Growl,ref rng);
        Assert.Equal(TrainerBattlePhase.Active,session.Phase);Assert.Equal(MoveId.Tackle,session.LastTrainerDecision!.Value.Move);Assert.Equal(34,session.TrainerParty.Active!.Moves.Single(m=>m.MoveId==(int)MoveId.Tackle).CurrentPp);
        Assert.Equal(hp,party.Active.CurrentHp);Assert.Equal(39,party.Active.Moves[0].CurrentPp);Assert.Equal((uint)0,turn.Opponent.Damage!.Value.Damage);
    }
    [Fact]public void UtilityFallbackDoesNotOverrideTauntOrPpAndStruggleContracts()
    {
        var battle=new BattleState(Mon(SpeciesId.Duskull),Mon(),[MoveId.Growl],[MoveId.Growl,MoveId.Tackle]);battle.OpponentVolatile.TryApplyTaunt(false);
        var decision=new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove).Decide(battle);Assert.Equal(MoveId.Tackle,decision.Move);Assert.DoesNotContain(MoveId.Growl,decision.CandidateScores.Keys);
        foreach(var move in battle.OpponentPp.Keys.ToArray())battle.OpponentPp[move]=0;
        Assert.Equal(MoveId.Struggle,new SourceBackedTrainerActionPolicy().SelectMove(battle));
    }
}

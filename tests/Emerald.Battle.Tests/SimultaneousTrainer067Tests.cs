using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class SimultaneousTrainer067Tests
{
    private static PartyPokemon Mon(uint id)=>PartyPokemon.Create(id,new(SpeciesId.Mudkip,30,ExperienceTables.MediumSlow(30),NatureId.Hardy,IndividualValues.Max,new(),0),[new((int)MoveId.Tackle,35,35)]);
    private static TrainerBattleSession Setup(bool playerReserve,bool trainerReserve)
    {
        var party=new PartyState(playerReserve?[Mon(1),Mon(2)]:[Mon(1)]);party.SelectActive(0);
        var projection=SourceTrainerRick067.GenerateFromVerifiedLocalState(new Sfc32Random(0x6728).Capture());
        if(!trainerReserve)projection.Party.UpdateSlot(1,m=>m with{CurrentHp=0});
        var session=new TrainerBattleSession(party,projection,new FirstAvailableDamagingMovePolicy());
        session.Battle.SwitchPlayer(party.Active! with{CurrentHp=1,Moves=[new((int)MoveId.Tackle,0,35)]});
        session.Battle.SwitchOpponent(session.TrainerParty.Active! with{CurrentHp=1});return session;
    }
    [Theory]
    [InlineData(true,true,TrainerBattlePhase.AwaitingSimultaneousReplacement)]
    [InlineData(true,false,TrainerBattlePhase.Won)]
    [InlineData(false,true,TrainerBattlePhase.Lost)]
    [InlineData(false,false,TrainerBattlePhase.Draw)]
    public void TeamAvailabilityDeterminesReplacementOrFinalOutcomeWithoutRevivingFaintedExperienceRecipient(bool playerReserve,bool trainerReserve,TrainerBattlePhase expected)
    {
        var session=Setup(playerReserve,trainerReserve);var before=session.PlayerParty.Slots[0]!.Pokemon.Experience;
        var random=new Sfc32Random(67);var turn=session.ResolveTurn(MoveId.Struggle,ref random);
        Assert.Equal(BattleStatus.Draw,turn.Status);Assert.Equal(expected,session.Phase);
        Assert.True(session.PlayerParty.Active!.IsFainted);Assert.True(session.TrainerParty.Active!.IsFainted);
        Assert.Equal(before,session.PlayerParty.Active.Pokemon.Experience);Assert.Equal(0u,session.Battle.ExperienceGained);
        Assert.All(session.ExperienceAwardedByTrainerSlot,v=>Assert.Equal(0u,v.Value));
        Assert.Throws<InvalidOperationException>(()=>session.ResolveTurn(MoveId.Tackle,ref random));
    }
    [Fact]
    public void BothReservesCommitOnceThroughSharedBattleWithoutExtraTurnOrRng()
    {
        var session=Setup(true,true);var random=new Sfc32Random(67);session.ResolveTurn(MoveId.Struggle,ref random);
        var after=random.Capture();var pp=session.PlayerParty.Slots[1]!.Moves[0].CurrentPp;
        Assert.Throws<InvalidOperationException>(()=>session.ForceSwitchPlayer(0));Assert.Equal(0,session.TrainerActiveSlot);
        session.ForceSwitchPlayer(1);
        Assert.Equal(new[]{0,1},session.SentOutTrainerSlots112);
        Assert.Equal(TrainerBattlePhase.Active,session.Phase);Assert.Equal(BattleStatus.AwaitingAction,session.Battle.Status);
        Assert.Equal(1,session.PlayerActiveSlot);Assert.Equal(1,session.TrainerActiveSlot);Assert.Equal(after,random.Capture());
        Assert.Equal(pp,session.Battle.PlayerPp[MoveId.Tackle]);Assert.True(session.PlayerParty.Slots[0]!.IsFainted);Assert.True(session.TrainerParty.Slots[0]!.IsFainted);
        Assert.Throws<InvalidOperationException>(()=>session.ForceSwitchPlayer(1));
        var next=session.ResolveTurn(MoveId.Tackle,ref random);Assert.Equal(BattleStatus.Won,next.Status);Assert.Equal(TrainerBattlePhase.Won,session.Phase);
        Assert.Equal(0u,session.ExperienceAwardedByTrainerSlot[0]);Assert.True(session.ExperienceAwardedByTrainerSlot[1]>0);
    }
    [Fact]
    public void OnlyHealthyPreviouslySentParticipantReceivesDeferredExperienceAfterMutualFaint()
    {
        var session=Setup(true,true);var random=new Sfc32Random(0);
        // Restore the active fixture before the voluntary switch consumes a real opponent response.
        session.Battle.SwitchPlayer(session.PlayerParty.Active!);session.Battle.SwitchOpponent(session.TrainerParty.Active!);
        session.SwitchPlayer(1,ref random);
        var healthyBefore=session.PlayerParty.Slots[0]!.Pokemon.Experience;var faintedBefore=session.PlayerParty.Active!.Pokemon.Experience;
        session.Battle.SwitchPlayer(session.PlayerParty.Active! with{CurrentHp=1,Moves=[new((int)MoveId.Tackle,0,35)]});
        session.Battle.SwitchOpponent(session.TrainerParty.Active! with{CurrentHp=1});
        random=new(67);session.ResolveTurn(MoveId.Struggle,ref random);
        Assert.Equal(TrainerBattlePhase.AwaitingSimultaneousReplacement,session.Phase);
        Assert.True(session.PlayerParty.Slots[0]!.Pokemon.Experience>healthyBefore);
        Assert.Equal(faintedBefore,session.PlayerParty.Active!.Pokemon.Experience);Assert.True(session.PlayerParty.Active.IsFainted);
    }
    [Fact]
    public void InvalidSecondReplacementCannotPartiallyLoadPlayer()
    {
        var session=Setup(true,true);var random=new Sfc32Random(67);session.ResolveTurn(MoveId.Struggle,ref random);
        var player=session.Battle.Player;var opponent=session.Battle.Opponent;
        Assert.Throws<InvalidOperationException>(()=>session.Battle.ReplaceBothFainted(Mon(8),Mon(9) with{CurrentHp=0}));
        Assert.Equal(player,session.Battle.Player);Assert.Equal(opponent,session.Battle.Opponent);Assert.Equal(0,session.Battle.PlayerHp);Assert.Equal(BattleStatus.Draw,session.Battle.Status);
        Assert.Contains("caller-provided seed",session.PartyGenerationScope);
    }
}

using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;
namespace Emerald.Application.Tests;

public sealed class TrainerSwitchUi002Tests
{
    internal static TraversalSession Session(Action<ApplicationGameState>? prepare = null)
    {
        string Corpus(string name)=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus",name));
        var start=TrainerDevelopmentStart.Read(Corpus("win.json"));var state=start.CreateState();
        state.BeginNewGamePlayerIdentity(1);state.CompleteNewGamePlayerIdentity();
        var original=state.Party.Active!;state.Party.SetSlot(1,original with{Personality=101});
        prepare?.Invoke(state);
        var map=JsonSerializer.Deserialize<ImportedMap>(Corpus("route102.json"))!;
        var content=new EventContentCatalog(JsonSerializer.Deserialize<SourceEventBundle>(Corpus("trainer-events.json"),EventContentCatalog.JsonOptions)!,trainerBattlesEnabled:true);
        var session=new TraversalSession(new([ImportedWorldAdapter.Adapt(map)]),start.Map,start.X,start.Y,start.Facing,eventContent:content,gameState:state,trainers:TrainerCampaignConfiguration098.SemanticV1());
        Assert.True(session.Interact().Accepted);var d=session.Events!.Snapshot.Dialogue!;Assert.True(session.Events.Confirm(d.ExecutionId,d.Revision).Accepted);
        return session;
    }
    [Fact]
    public void RejectedTrappedSwitchIsNotReportedAsSuccessOrCancelledAsTechnicalFailure()
    {
        var session=Session();var events=session.Events!;var campaign=events.TrainerBattles!;var battle=campaign.ActiveSession!.Battle;
        var foe=campaign.ActiveSession.TrainerParty.Active!;
        // Directed adversarial trapping context; no claim that Rick owns it.
        battle.SwitchOpponent(foe with{Pokemon=foe.Pokemon with{AbilityId=23}});
        campaign.ActiveSession.PrepareEntryEvents109(ref session.GameState.Random);
        var menu=new TrainerBattleMenu098(events);
        void Send(CampaignBattleCommand command){var s=menu.Snapshot!;Assert.True(menu.Handle(s.ExecutionId,s.Revision,command));}
        Send(CampaignBattleCommand.Down);Send(CampaignBattleCommand.Confirm);
        Assert.Equal("Party",menu.Snapshot!.Phase);
        var rng=session.GameState.RandomState;string party=JsonSerializer.Serialize(session.Party.Snapshot());
        // Native party opens on the active row; select the reserve, then SHIFT.
        Send(CampaignBattleCommand.Down);Send(CampaignBattleCommand.Confirm);Send(CampaignBattleCommand.Confirm);
        Assert.Equal("The party change was rejected.",menu.Snapshot!.Message);
        Assert.Equal("PartyNotice",menu.Snapshot.Party005!.Page);
        Assert.True(events.IsActive);Assert.Equal(TrainerCampaignPhase098.Active,campaign.Phase);
        Assert.Equal(party,JsonSerializer.Serialize(session.Party.Snapshot()));Assert.Equal(rng,session.GameState.RandomState);
    }
    [Fact]
    public void NativeShiftCommitsOneTrainerResponseAndReopensInBattleOrderWithoutReorderingTheOwner()
    {
        var session=Session();var events=session.Events!;var menu=new TrainerBattleMenu098(events);
        void Send(CampaignBattleCommand command){var snapshot=menu.Snapshot!;Assert.True(menu.Handle(snapshot.ExecutionId,snapshot.Revision,command));}
        Send(CampaignBattleCommand.Down);Send(CampaignBattleCommand.Confirm);
        var before=session.GameState.RandomState;
        Send(CampaignBattleCommand.Down);Send(CampaignBattleCommand.Confirm);
        Assert.Equal(before,session.GameState.RandomState);Assert.Equal(0,session.Party.ActiveSlot);
        Send(CampaignBattleCommand.Confirm);
        Assert.Equal(1,session.Party.ActiveSlot);Assert.Equal(101u,session.Party.Active!.Personality);
        Assert.NotNull(events.TrainerBattles!.ActiveSession!.LastResolvedTurn);
        Assert.Equal(new uint[]{100,101},session.Party.Slots.OfType<PartyPokemon>().Select(mon=>mon.Personality));
        var after=session.GameState.RandomState;
        Send(CampaignBattleCommand.Confirm);Send(CampaignBattleCommand.Confirm);
        Assert.Equal(new uint[]{101,100},menu.Snapshot!.Party005!.Party.Select(mon=>mon.Personality));
        Assert.Equal(after,session.GameState.RandomState);
    }

    [Fact]
    public void CampaignCheckBadMoveConsumesTheNewExplicitScoringProfile()
    {
        var session=Session();var events=session.Events!;var owner=events.Snapshot.ExecutionId!;
        var result=events.SubmitTrainerMove098(owner,(MoveId)session.Party.Active!.Moves[0].MoveId);
        Assert.NotNull(result);
        var decision=events.TrainerBattles!.ActiveSession!.LastTrainerDecision!.Value;
        Assert.StartsWith("source-bad-move-known-state-v2:",decision.Reason);
        Assert.Equal(new[]{100,100},decision.CandidateScores.Values);
    }
}

using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SoakEncounter002Tests
{
    // Explicit ownership fixtures: they do not establish legal story progression.
    [Fact]
    public void CapturingASoakedTargetPersistsOnlyItsOriginalIdentityAndSpecies()
    {
        var world=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(world);
        var state=world.GameState;var random=new Sfc32Random(42);
        var player=SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Mudkip,5,ref random) with
        {
            Moves=[new((int)MoveId.Soak,20,20)],
            OriginalTrainerId=state.PlayerIdentity!.OriginalTrainerId,
            Origin005=new("HOENN",0,5,16,3,1,70,0,0,false,false)
        };
        state.Party.Add(player);state.Party.SelectActive(0);
        var wild=SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Zigzagoon,2,ref random) with
        {
            Moves=[new((int)MoveId.FocusEnergy,30,30)],
            OriginalTrainerId=state.PlayerIdentity.OriginalTrainerId,
            Origin005=new("HOENN",0,2,16,3,1,70,0,0,false,false)
        };
        var acquisition=state.CampaignServices005!.Acquisition006!;
        acquisition.ReceiveSourcePokedex();Assert.True(state.Inventory.TryAdd(ItemId.MasterBall,1));
        // The controlled fixture must keep acquisition and source World flags
        // consistent; the save validator correctly refuses an unpaired gift.
        var domain=world.CaptureGameSave();
        world=world.CreateGameSaveCandidate(domain with
            { World=domain.World with { Flags=domain.World.Flags.Append("FLAG_SYS_POKEDEX_GET").ToArray() } },
            state.PlayerIdentity,services:world.CaptureCampaignServices005(),
            acquisition:acquisition.Capture(),stacks008:state.Inventory.StackSnapshot008().ToArray(),
            campaignBerries002:world.CaptureCampaignStateV2(),advanceBerryTime002:false);
        state=world.GameState;
        var session=new EncounterBattleSession067("soak-capture",state,wild,new(0,1),captureAllowed:true);
        var soaked=session.Submit(new(session.Id,session.Revision,EncounterActionKind.Move,Move:MoveId.Soak));
        Assert.True(soaked.Accepted);Assert.True(soaked.Turn!.Value.Player.SoakApplied);
        Assert.Equal(PokemonType.Water,session.Battle.OpponentTypes.Single());
        Assert.Same(state.Party,session.Party);Assert.Equal(session.RandomState,state.RandomState);
        var captured=session.Submit(new(session.Id,session.Revision,EncounterActionKind.Item,Item:ItemId.MasterBall));
        Assert.True(captured.Accepted);Assert.True(captured.Capture!.Value.Success);
        Assert.Equal(EncounterOutcome.Captured,session.Outcome);
        var caught=state.Party.Slots[1]!;
        Assert.Equal(wild.Pokemon,caught.Pokemon);Assert.Equal(wild.Personality,caught.Personality);
        Assert.Equal(PokemonType.Normal,SpeciesCatalog.Get(caught.Pokemon.Species).Types.Single());
        Assert.Equal(wild.OriginalTrainerId,caught.OriginalTrainerId);
        Assert.Equal((byte)19,state.Party.Active!.Moves.Single().CurrentPp);
        var before=state.RandomState;
        var store=new GameSaveStore(Path.Combine(Path.GetTempPath(),"Soak002",Guid.NewGuid().ToString("N")));
        var saved=store.Save("campaign.json",world);Assert.True(saved.Success,saved.Reason);
        var loaded=store.Load("campaign.json",world);Assert.True(loaded.Success,loaded.Reason);
        Assert.Equal(JsonSerializer.Serialize(caught),JsonSerializer.Serialize(loaded.Candidate!.Party.Slots[1]));
        Assert.Equal(before,loaded.Candidate.GameState.RandomState);
        Assert.Equal(state.PlayerIdentity,loaded.Candidate.GameState.PlayerIdentity);
        Assert.Equal((byte)19,loaded.Candidate.Party.Active!.Moves.Single().CurrentPp);
    }
}

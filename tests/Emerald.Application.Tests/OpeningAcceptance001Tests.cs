using Emerald.Core;
using Emerald.World;
using Emerald.MapImport;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OpeningAcceptance001Tests
{
    internal static TraversalSession New(PlayerAvatar avatar=PlayerAvatar.Brendan,int seed=1)
    {
        var baseContent=LegalNewGameTests.Content();
        var maps=new WorldMapCatalogue(baseContent.Maps.Maps.Select(m=>PokemonCenterMaintenance001.Apply(m)));
        string[] names=["source-events.json","interior-events-054.json","movement-events-057.json","new-game-events-065.json","town-transition-events-065.json","mother-events-066.json","clock-events-066.json","story-events-066.json","rescue-events-066.json","lab-start-events-001.json","whiteout-events-067.json","route103-events-001.json","mom-heal-001.json","campaign-services-001.json","oldale-healing-005.json","pc-opening-005-r3.json","opening-accessible008.json","oldale-employee008.json","opening-source-npcs008.json","opening-boundaries008.json","opening-furniture008.json","opening-region-map008.json"];
        var bundles=names.Append("center-resume-002.json").Select(n=>JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(LegalNewGameTests.Root,"Events",n)),EventContentCatalog.JsonOptions)!).Append(PokemonCenterMaintenance001.Content()).ToArray();
        var content=new EventContentCatalog(new(1,bundles.SelectMany(b=>b.Events).GroupBy(e=>e.Id).Select(g=>g.Last()).ToArray(),bundles.SelectMany(b=>b.Dialogues).GroupBy(e=>e.Id).Select(g=>g.Last()).ToArray(),bundles[0].MacroSourceSha256),movementEnabled:true,trainerBattlesEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        return NewGameSessionFactory.Create(maps,content,new("HOENN",avatar),baseContent.Reset,baseContent.Scripts,baseContent.Doors,_=>WarpResourceStatus.Available,new(TextSpeed.Instant),(uint)seed);
    }
    [Theory]
    [InlineData(PlayerAvatar.Brendan,0)][InlineData(PlayerAvatar.Brendan,1)][InlineData(PlayerAvatar.Brendan,2)]
    [InlineData(PlayerAvatar.May,0)][InlineData(PlayerAvatar.May,1)][InlineData(PlayerAvatar.May,2)]
    public void LegalStoryPcMenusTradeInteriorsMaintenanceAndRivalUseOnlyOrdinaryActions(PlayerAvatar avatar,int starter)
    {
        var s=New(avatar);var plan=new OpeningAcceptanceReplay001(avatar,starter);var trainer=new TrainerBattleMenu098(s.Events!);
        int usedPotions=0;
        int twinPageSounds=0;
        bool sawBedroomPc=false;
        bool sawGuideAfterRescue=false;
        bool sawRivalBallAfterMeeting=false,sawGuideFacingRoute=false;
        int stairSounds=0;
        var seen=new HashSet<string>();uint? identity=null;var gate=new OldaleGateReplay001();bool probeStarted=false;Sfc32State? gateRandom=null;
        for(int tick=0;tick<180000&&!plan.Complete(s);tick++)
        {
            if(s.Snapshot.Map=="MAP_OLDALE_TOWN"&&!probeStarted){probeStarted=true;gateRandom=s.GameState.RandomState;}
            var d=probeStarted&&!gate.Complete?new OpeningAcceptanceDecision001(gate.Decide(s)):plan.Decide(s,trainer.Snapshot);seen.Add(plan.Stage);var e=s.Events!;var menus=e.Menus001!;
            if(probeStarted&&!gate.Complete)Assert.Equal(gateRandom,s.GameState.RandomState);
            if(d.Menu is {} menu)Assert.True(menus.Handle(menus.Snapshot.Revision,menu));
            else if(d.OpenMenu){Assert.Null(s.SaveBlockedReason);menus.OpenField();}
            else if(d.Story.SourceAnswer is {} answer&&e.Choice is{} choice)e.SelectChoice(choice.ExecutionId,choice.Revision,answer);
            else if(d.Story.CancelNickname&&e.Nickname is{} n)e.SubmitNickname(n.ExecutionId,null);
            else if(d.Story.BattleCommand is{} battle)
            {
                if(s.WildMenu?.Snapshot is{} w)Assert.True(s.SubmitWildCommand(w.ExecutionId,w.Revision,battle));
                else if(trainer.Snapshot is{} t)
                {
                    bool medicine=t.Phase=="ItemTarget"&&battle==CampaignBattleCommand.Confirm;
                    ushort before=s.GameState.Inventory.Count(ItemId.Potion);
                    Assert.True(trainer.Handle(t.ExecutionId,t.Revision,battle));
                    if(medicine){usedPotions++;Assert.Equal(before-1,s.GameState.Inventory.Count(ItemId.Potion));}
                }
                else if(e.StarterBattle?.Snapshot is{} first)Assert.True(e.SubmitStarterCommand(first.ExecutionId,first.Revision,battle));
            }
            else if(d.Story.Confirm&&e.Clock.Snapshot is not null)e.Clock.Confirm();
            else if(d.Story.Confirm||d.Story.Interact)
            {
                var dialogue=e.Snapshot;
                int cues=e.Sounds!.Requests.Count;
                Assert.True(EventProductCommands.Activate(s).Accepted,$"{plan.Stage}: {s.Events!.Snapshot.LastResult} "+JsonSerializer.Serialize(new{s.Snapshot,Actors=s.Actors}));
                if(dialogue.Dialogue is null && e.Snapshot.EventId is
                    ("LittlerootTown_BrendansHouse_2F_EventScript_PC" or "LittlerootTown_MaysHouse_2F_EventScript_PC"))
                {
                    Assert.DoesNotContain(e.Sounds.Requests.Skip(cues),cue=>cue.Identity=="SE_SELECT");
                    sawBedroomPc=true;
                }
                if(dialogue is {EventId:"LittlerootTown_EventScript_GoSaveBirchTrigger",Dialogue:{} page})
                {
                    int expected = page.TextComplete && page.Page < page.PageCount ? 1 : 0;
                    Assert.Equal(expected,e.Sounds.Requests.Skip(cues).Count(c=>c.Identity=="SE_SELECT"));
                    twinPageSounds+=expected;
                }
            }
            string previousMap=s.Snapshot.Map;
            if(!menus.IsOpen||menus.EventOwned)s.Tick(d.Story.Direction);
            if(previousMap!=s.Snapshot.Map && previousMap.EndsWith("_HOUSE_1F",StringComparison.Ordinal)
                && s.Snapshot.Map.EndsWith("_HOUSE_2F",StringComparison.Ordinal))
            {
                string owner="warp-"+s.WarpSnapshot.Sequence;
                Assert.Single(e.Sounds!.Requests,c=>c.ExecutionId==owner&&c.Identity=="SE_EXIT");
                stairSounds++;
            }
            if(s.Snapshot.Map=="MAP_LITTLEROOT_TOWN" && !sawGuideAfterRescue
                && s.WorldSnapshot.Flags.Contains("FLAG_RESCUED_BIRCH"))
            {
                var twin=Assert.Single(s.Actors,a=>a.LocalId=="LOCALID_LITTLEROOT_TWIN");
                Assert.InRange(twin.Y,(ushort)8,(ushort)12);
                Assert.Equal("LITTLEROOT TOWN",s.SourceLocationName008());
                sawGuideAfterRescue=true;
            }
            if(s.Party.Active is{} mon){identity??=mon.Personality;Assert.Equal(identity,mon.Personality);}
            if(!e.IsActive && s.WorldSnapshot.Vars.GetValueOrDefault("VAR_LITTLEROOT_RIVAL_STATE")>=3
                && s.Snapshot.Map==(avatar==PlayerAvatar.Brendan?"MAP_LITTLEROOT_TOWN_MAYS_HOUSE_2F":"MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_2F"))
            {
                var ball=Assert.Single(s.Catalogue.Find(s.Snapshot.Map)!.Objects,
                    o=>o.Flag.EndsWith("_2F_POKE_BALL",StringComparison.Ordinal));
                Assert.Contains(s.Actors,a=>a.LocalId==ball.LocalId&&!a.IsInvisible);
                sawRivalBallAfterMeeting=true;
            }
            if(!e.IsActive && s.Snapshot.Map=="MAP_LITTLEROOT_TOWN"
                && s.WorldSnapshot.Vars.GetValueOrDefault("VAR_LITTLEROOT_TOWN_STATE")==2
                && !s.WorldSnapshot.Flags.Contains("FLAG_RESCUED_BIRCH"))
            {
                Assert.Equal(Facing.Up,Assert.Single(s.Actors,a=>a.LocalId=="LOCALID_LITTLEROOT_TWIN").Facing);
                sawGuideFacingRoute=true;
            }
            Assert.Null(s.WildFailure);Assert.NotEqual("Blocked",s.Lifecycle?.Phase);
            Assert.False(e.Snapshot.LastResult.StartsWith("EventFailed",StringComparison.Ordinal),plan.Stage+" "+e.Snapshot.LastResult);
        }
        Assert.True(plan.Complete(s),plan.Stage+" "+JsonSerializer.Serialize(new{s.Snapshot,Events=s.Events!.Snapshot,Menu=s.Events.Menus001!.Snapshot}));
        Assert.Contains("HomePC",seen);Assert.Contains("FieldMenus",seen);Assert.Contains("Mart",seen);Assert.Contains("Visit",seen);
        Assert.True(sawBedroomPc);
        Assert.Equal(new[]{"Route103_EventScript_Boy","Route103_EventScript_RouteSign"},plan.ObservedOpeningEvents008);
        Assert.Equal(3,twinPageSounds);
        Assert.True(sawGuideAfterRescue);
        Assert.True(sawRivalBallAfterMeeting);
        Assert.True(sawGuideFacingRoute);
        Assert.True(stairSounds>=2);
        Assert.Equal(new[]{"SE_TRUCK_MOVE","SE_TRUCK_STOP","SE_TRUCK_UNLOAD","SE_TRUCK_DOOR"},
            s.Events!.Sounds!.Requests.Where(c=>c.ExecutionId=="opening-truck").Select(c=>c.Identity));
        Assert.Contains(s.Events.Sounds.Requests,c=>c.Identity=="SE_DOOR"&&c.ExecutionId.StartsWith("warp-door-"));
        Assert.Contains(s.Events.Sounds.Requests,c=>c.Identity=="SE_EXIT"&&c.ExecutionId.StartsWith("warp-"));
        Assert.Equal(avatar==PlayerAvatar.Brendan?"OBJ_EVENT_GFX_RIVAL_MAY_NORMAL":"OBJ_EVENT_GFX_RIVAL_BRENDAN_NORMAL",
            s.ResolveSourceGraphics("OBJ_EVENT_GFX_VAR_0"));
        Assert.Equal("OBJ_EVENT_GFX_WOMAN_4",s.ResolveSourceGraphics("OBJ_EVENT_GFX_WOMAN_4"));
        Assert.True(gate.Complete);Assert.DoesNotContain("FLAG_ADVENTURE_STARTED",s.WorldSnapshot.Flags);Assert.Contains("FLAG_VISITED_OLDALE_TOWN",s.WorldSnapshot.Flags);
        Assert.Equal(3150u,s.GameState.Wallet.Money);Assert.Empty(s.GameState.PcItems001.Snapshot());Assert.Equal(2-usedPotions,s.GameState.Inventory.Count(ItemId.Potion));
        Assert.Contains("FLAG_RECEIVED_POTION_OLDALE",s.WorldSnapshot.Flags);
        Assert.Contains("story:oldale-potion",s.CaptureGameSave().World.ItemLedger);
        Assert.Equal(s.GameState.PlayerIdentity!.OriginalTrainerId,s.Party.Active!.OriginalTrainerId);
        var store=new GameSaveStore(Path.Combine(Path.GetTempPath(),"OpeningServices001",Guid.NewGuid().ToString("N")));
        Assert.True(store.Save("full.json",s).Success);var load=store.Load("full.json",s);Assert.True(load.Success,load.Reason);
        Assert.Equal(JsonSerializer.Serialize(s.CaptureCampaignState()),JsonSerializer.Serialize(load.Candidate!.CaptureCampaignState()));
        Assert.Equal(JsonSerializer.Serialize(s.CaptureGameSave()),JsonSerializer.Serialize(load.Candidate.CaptureGameSave()));
    }
}

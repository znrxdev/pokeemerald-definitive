using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using System.Text.Json;
using Xunit;
namespace Emerald.Application.Tests;

public sealed class LegalNewGameTests
{
    internal static string Root=>Path.Combine(AppContext.BaseDirectory,"NewGameCorpus");
    internal static (WorldMapCatalogue Maps,EventContentCatalog Events,DataDrivenEventProgram Reset,SourceMapScriptDefinition[] Scripts,SourceDoorCatalog Doors) Content()
    {
        var maps=new WorldMapCatalogue(Directory.GetFiles(Path.Combine(Root,"Maps"),"*.json").Select(f=>ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(f))!)));
        string[] names=["source-events.json","interior-events-054.json","movement-events-057.json","new-game-events-065.json","town-transition-events-065.json","mother-events-066.json","clock-events-066.json","story-events-066.json","rescue-events-066.json","lab-start-events-001.json","post-rival-lab-006-r2.json","whiteout-events-067.json","route103-events-001.json","mom-heal-001.json","oldale-healing-005.json","pc-opening-005-r3.json","opening-accessible008.json","oldale-employee008.json","opening-source-npcs008.json","opening-boundaries008.json","opening-furniture008.json","opening-region-map008.json"];
        var bundles=names.Append("running-shoes-002.json").Append("repel-events-002.json").Append("center-resume-002.json")
            .Select(n=>JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(Root,"Events",n)),EventContentCatalog.JsonOptions)!).ToArray();
        var entries=bundles.SelectMany(b=>b.Events).GroupBy(e=>e.Id).Select(g=>g.Last()).ToArray();
        var content=new EventContentCatalog(new(1,entries,bundles.SelectMany(b=>b.Dialogues).GroupBy(d=>d.Id).Select(g=>g.Last()).ToArray(),bundles[0].MacroSourceSha256),movementEnabled:true,trainerBattlesEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        return(maps,content,entries.Single(e=>e.Id=="EventScript_ResetAllMapFlags").Program!,JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(File.ReadAllText(Path.Combine(Root,"Events/lifecycle-066.json")))!.Concat(JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(File.ReadAllText(Path.Combine(Root,"Events/lab-lifecycle-001.json")))!).Concat(JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(File.ReadAllText(Path.Combine(Root,"Events/route103-lifecycle-001.json")))!).Concat(JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(File.ReadAllText(Path.Combine(Root,"Events/oldale-center-lifecycle-005.json")))!).ToArray(),JsonSerializer.Deserialize<SourceDoorCatalog>(File.ReadAllText(Path.Combine(Root,"doors.json")))!);
    }
    internal static TraversalSession New(PlayerAvatar avatar=PlayerAvatar.Brendan,uint seed=1)
    {
        var c=Content();return NewGameSessionFactory.Create(c.Maps,c.Events,new("HOENN",avatar),c.Reset,c.Scripts,c.Doors,_=>new(true,"Test imported source resources"),new(TextSpeed.Instant),seed,new WorldClock(()=>0));
    }
    internal static void SettleTruck(TraversalSession s){for(int i=0;i<1000&&s.Truck!.Snapshot.InputLocked;i++)s.Tick(null);s.Tick(null);Assert.False(s.Truck!.Snapshot.InputLocked);}
    [Theory][InlineData(PlayerAvatar.Brendan)][InlineData(PlayerAvatar.May)]
    public void NewGameHasSourceLocationEmptyPartyBagMoneyAndSingleApplicationIdentity(PlayerAvatar avatar)
    {
        var s=New(avatar);Assert.True(s.IsCampaign);Assert.Empty(s.Party.Slots.OfType<PartyPokemon>());Assert.Equal(-1,s.Party.ActiveSlot);Assert.Equal(3000u,s.GameState.Wallet.Money);Assert.Empty(s.GameState.Inventory.Snapshot());
        Assert.Equal("MAP_INSIDE_OF_TRUCK",s.Snapshot.Map);Assert.Equal(2,s.Snapshot.X);Assert.Equal(2,s.Snapshot.Y);Assert.Equal(Facing.Down,s.Snapshot.Facing);
        Assert.Equal("HOENN",s.PlayerName);Assert.Equal((int)avatar,s.PlayerGender);
        Assert.Equal(3863703230u,s.GameState.PlayerIdentity!.OriginalTrainerId);Assert.Equal(PlayerIdentityOrigin.NewGameBoundary,s.GameState.IdentityOrigin);
        Assert.Throws<InvalidOperationException>(()=>s.GameState.BeginNewGamePlayerIdentity(1));Assert.NotNull(s.SaveBlockedReason);
        Assert.False(s.TryCommand(Facing.Right));Assert.Equal(0,s.WorldSnapshot.Vars.GetValueOrDefault("VAR_LITTLEROOT_INTRO_STATE"));
        Assert.True(s.WorldSnapshot.Flags.Contains("FLAG_HIDE_ROUTE_101_BIRCH"));Assert.False(s.WorldSnapshot.Flags.Contains("FLAG_SYS_POKEMON_GET"));
        SettleTruck(s);Assert.Null(s.SaveBlockedReason);Assert.Equal(3863703230u,s.GameState.PlayerIdentity.OriginalTrainerId);
    }
    [Fact]public void CreationRejectsInvalidProfileAndNeverMutatesAnotherSession()
    {
        var s=New();var random=s.GameState.RandomState;var c=Content();
        Assert.Throws<ArgumentException>(()=>NewGameSessionFactory.Create(c.Maps,c.Events,new("TOOLONGNAME",0),c.Reset,c.Scripts,c.Doors,_=>new(true,"test"),testEntropySeed:2));
        Assert.Equal(random,s.GameState.RandomState);Assert.Empty(s.Party.Slots.OfType<PartyPokemon>());
    }
    [Fact]public void EmptyNewGameSaveUsesCanonicalStateWithDailyRegistrationPreferencesAndAcquisition()
    {
        var s=New();SettleTruck(s);string path=Path.Combine(Path.GetTempPath(),"NewGame001",Guid.NewGuid().ToString("N"));var store=new GameSaveStore(path);
        Assert.True(store.Save("campaign.json",s).Success);var bytes=File.ReadAllBytes(Path.Combine(path,"campaign.json"));using var json=JsonDocument.Parse(bytes);
        Assert.Equal(GameSave.CurrentSchema, json.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(GameSave.CurrentCompatibility, json.RootElement.GetProperty("compatibility").GetString());
        Assert.DoesNotContain("\"baseSave\"", json.RootElement.GetRawText());
        var campaign = GameSaveSerializer.Decode(bytes).Campaign!;
        Assert.NotNull(campaign.Television);
        Assert.NotNull(campaign.DailyState);
        Assert.NotNull(campaign.Acquisition);
        Assert.NotNull(campaign.PokedexPreferences);
        Assert.Equal((ItemId)0, campaign.RegisteredKeyItem);
        Assert.Throws<InvalidDataException>(()=>HistoricalSaveFixtures.ReadExpected(bytes, 1));
    }
    [Fact]public void DiskLoadRestoresSettledTruckExactDomainIdentityAndSceneState()
    {
        var s=New();SettleTruck(s);var before=s.CaptureGameSave();var campaign=s.CaptureCampaignState();string dir=Path.Combine(Path.GetTempPath(),"NewGame001",Guid.NewGuid().ToString("N"));var store=new GameSaveStore(dir);Assert.True(store.Save("campaign.json",s).Success);
        var result=store.Load("campaign.json",s);Assert.True(result.Success,result.Reason);var copy=result.Candidate!;
        Assert.Equal(JsonSerializer.Serialize(before),JsonSerializer.Serialize(copy.CaptureGameSave()));Assert.Equal(s.GameState.RandomState,copy.GameState.RandomState);Assert.Equal(s.GameState.PlayerIdentity,copy.GameState.PlayerIdentity);
        Assert.Equal(PlayerIdentityOrigin.RestoredV2,copy.GameState.IdentityOrigin);Assert.Empty(copy.Party.Slots.OfType<PartyPokemon>());Assert.Null(copy.Truck);Assert.True(copy.IsCampaign);Assert.Equal(1,copy.CaptureCampaignState()!.PcItems.Single().Count);
        Assert.Equal(JsonSerializer.Serialize(campaign!.Scene),JsonSerializer.Serialize(copy.CaptureCampaignState()!.Scene));
    }
    [Fact]public void FrontendCreatesNoSessionBeforeSourceIntroNamingAndKeepsContinueSeparate()
    {
        var content=JsonSerializer.Deserialize<FrontendContent>(File.ReadAllText(Path.Combine(Root,"frontend.json")))!;var f=new FrontendSession(content,new(TextSpeed.Instant));f.Confirm();f.Confirm();
        Assert.Throws<InvalidOperationException>(()=>f.Profile);for(int i=0;i<2000&&f.Snapshot.Phase!=FrontendPhase.NameEntry;i++){f.Tick();f.Confirm();}
        Assert.True(f.SubmitName("OLD"));for(int i=0;i<2000&&f.Snapshot.Phase!=FrontendPhase.NameConfirmation;i++){f.Tick();if(f.Snapshot.Phase!=FrontendPhase.NameConfirmation)f.Confirm();}
        Assert.Equal(FrontendPhase.NameConfirmation,f.Snapshot.Phase);
        f.Cancel();
        Assert.Equal(FrontendPhase.Gender,f.Snapshot.Phase);Assert.Empty(f.Snapshot.Name);
        for(int i=0;i<2000&&f.Snapshot.Phase!=FrontendPhase.NameEntry;i++){f.Tick();f.Confirm();}
        Assert.True(f.SubmitName("HOENN"));for(int i=0;i<2000&&f.Snapshot.Phase!=FrontendPhase.ReadyForTruck;i++){f.Tick();f.Confirm();}Assert.Equal(new("HOENN",PlayerAvatar.Brendan),f.Profile);
        var load=new FrontendSession(content,canContinue:true);load.Confirm();load.Confirm();Assert.Equal(FrontendPhase.ContinueRequested,load.Snapshot.Phase);Assert.Throws<InvalidOperationException>(()=>load.Profile);
    }

    [Theory]
    [InlineData(PlayerAvatar.Brendan,0)][InlineData(PlayerAvatar.Brendan,1)][InlineData(PlayerAvatar.Brendan,2)]
    [InlineData(PlayerAvatar.May,0)][InlineData(PlayerAvatar.May,1)][InlineData(PlayerAvatar.May,2)]
    public void SourceStoryControlsReachOwnClockRivalRescueAndActualFirstBattle(PlayerAvatar avatar,int starter)
    {
        var s=New(avatar);var plan=new OpeningStoryAcceptanceReplay002(avatar,rescue:true,battle:true,starter:starter,nickname:starter==0);var observations=new List<object>();bool reloadedDuringStory=false;
        try
        {
            for(int tick=0;tick<18000&&!plan.Complete(s);tick++)
            {
                var d=plan.Decide(s);var events=s.Events!;
                if(d.SourceAnswer is {} answer&&events.Choice is {} choice)events.SelectChoice(choice.ExecutionId,choice.Revision,answer);
                else if(d.CancelNickname&&events.Nickname is {} nick)
                {
                    if(avatar==PlayerAvatar.May&&starter==0)
                    {
                        foreach(char character in "HOJA")Assert.True(nick.Editor.Type(character));
                        nick.Editor.Submit();
                    }
                    else nick.Editor.Abandon();
                    Assert.True(events.SubmitNickname(nick.ExecutionId,nick.Editor.Result));
                }
                else if(d.BattleCommand is {} action&&events.StarterBattle?.Snapshot is {} view)
                {
                    if(view.Player is not null)Assert.Equal(new[]{PokemonType.Normal,PokemonType.Normal},view.Moves.Select(m=>m.Type!.Value));
                    Assert.True(events.SubmitStarterCommand(view.ExecutionId,view.Revision,action));
                }
                else if(d.Confirm&&events.Clock.Snapshot is not null)events.Clock.Confirm();
                else if(d.Confirm||d.Interact)EventProductCommands.Activate(s);
                s.Tick(d.Direction);
                int boundary=starter==0?4:starter==1?6:7;
                if(!reloadedDuringStory&&s.WorldSnapshot.Vars.GetValueOrDefault("VAR_LITTLEROOT_INTRO_STATE")==boundary&&s.SaveBlockedReason is null)
                {
                    string checkpoint=JsonSerializer.Serialize(s.CaptureGameSave());var random=s.GameState.RandomState;var otid=s.GameState.PlayerIdentity;
                    var disk=new GameSaveStore(Path.Combine(Path.GetTempPath(),"NewGame001-intermediate",Guid.NewGuid().ToString("N")));Assert.True(disk.Save("mid.json",s).Success);var loaded=disk.Load("mid.json",s);Assert.True(loaded.Success,loaded.Reason);s=loaded.Candidate!;
                    Assert.Equal(checkpoint,JsonSerializer.Serialize(s.CaptureGameSave()));Assert.Equal(random,s.GameState.RandomState);Assert.Equal(otid,s.GameState.PlayerIdentity);reloadedDuringStory=true;
                }
                if(tick%100==0)observations.Add(new{tick,s.Snapshot,s.Lifecycle,events=events.Snapshot,stage=d.Stage});
                Assert.False(events.Snapshot.LastResult.StartsWith("EventFailed",StringComparison.Ordinal),events.Snapshot.LastResult+" "+JsonSerializer.Serialize(events.Snapshot.Trace));
                Assert.NotEqual("Blocked",s.Lifecycle?.Phase);
            }
            Assert.True(reloadedDuringStory,"Expected an intermediate settled source story boundary.");
            Assert.True(plan.Complete(s),JsonSerializer.Serialize(s.Snapshot)+" "+s.Lifecycle+" "+s.Events!.Snapshot.LastResult);
            Assert.Single(s.Party.Slots.OfType<PartyPokemon>());Assert.Equal(new[]{SpeciesId.Treecko,SpeciesId.Torchic,SpeciesId.Mudkip}[starter],s.Party.Active!.Pokemon.Species);
            Assert.Equal(avatar==PlayerAvatar.May&&starter==0?"HOJA":null,s.Party.Active.Nickname);
            // Independent scalar SFC32 + Dewford source calculation for seed1:
            // 38 trend draws, lottery4228227292, dailySeed2116835178, then PID/IV.
            Assert.Equal(1513403544u,s.Party.Active.Personality);
            Assert.Equal((NatureId)19,s.Party.Active.Pokemon.Nature);Assert.Equal(new IndividualValues(24,4,7,12,30,6),s.Party.Active.Pokemon.IVs);
            Assert.Equal((byte)0,s.Party.Active.Pokerus);
            Assert.Equal((ushort)(65+starter),s.Party.Active.Pokemon.AbilityId);
            Assert.InRange(s.Party.Active.Pokemon.Level,(byte)5,(byte)6);Assert.Equal(s.GameState.PlayerIdentity!.OriginalTrainerId,s.Party.Active.OriginalTrainerId);Assert.Equal(3000u,s.GameState.Wallet.Money);
            Assert.Contains("FLAG_SET_WALL_CLOCK",s.WorldSnapshot.Flags);Assert.Contains("FLAG_RESCUED_BIRCH",s.WorldSnapshot.Flags);Assert.Contains("FLAG_SYS_POKEMON_GET",s.WorldSnapshot.Flags);
            Assert.NotEmpty(s.Events!.StarterBattle!.Turns);Assert.Contains(s.Events.StarterBattle.LastOutcome,new[]{"Won","OpponentFled"});
            var store=new GameSaveStore(Path.Combine(Path.GetTempPath(),"NewGame001-story",Guid.NewGuid().ToString("N")));s.Tick(null);
            Assert.True(store.Save("story.json",s).Success);var reloaded=store.Load("story.json",s);Assert.True(reloaded.Success,reloaded.Reason);
            Assert.Equal(JsonSerializer.Serialize(s.CaptureGameSave()),JsonSerializer.Serialize(reloaded.Candidate!.CaptureGameSave()));Assert.Equal(s.Party.Active.OriginalTrainerId,reloaded.Candidate.Party.Active!.OriginalTrainerId);
            Assert.Equal(new PokemonOrigin("HOENN", (byte)avatar, 5, 16, 3, 1, 50, 0, 0, false, false), s.Party.Active.Origin005);
            Assert.Equal(s.Party.Active.Origin005, reloaded.Candidate.Party.Active.Origin005);
            Assert.Equal(s.GameState.RandomState,reloaded.Candidate.GameState.RandomState);
        }
        catch(Exception error)
        {
            string dir=Path.Combine(Path.GetTempPath(),"NewGame001-failures",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"story.json"),JsonSerializer.Serialize(new{avatar,starter,observations,snapshot=s.Snapshot,lifecycle=s.Lifecycle,events=s.Events!.Snapshot,error=error.ToString()},new JsonSerializerOptions{WriteIndented=true}));
            throw new InvalidOperationException("Story diagnostics retained: "+dir,error);
        }
    }

    [Theory][InlineData("rng")][InlineData("clock")][InlineData("empty-owner")][InlineData("scene")][InlineData("short-party")]
    public void ForgedCampaignExtensionsFailAtomicallyEvenWithRecomputedIntegrity(string mutation)
    {
        CheckForgedCampaign(mutation, historical: true);
        CheckForgedCampaign(mutation, historical: false);
    }

    private static void CheckForgedCampaign(string mutation, bool historical)
    {
        var s=New();SettleTruck(s);var original=s.GameState.RandomState;var identity=s.GameState.PlayerIdentity;
        s.GameState.DailyState=null;s.GameState.Television=null; // Explicit historical V7 codec fixture, not a migration.
        s.GameState.RestoreRegisteredKeyItem(null); // Explicit retained legacy V7 adversarial fixture.
        string dir=Path.Combine(Path.GetTempPath(),"NewGame001-bad",Guid.NewGuid().ToString("N"));var store=new GameSaveStore(dir);Assert.True(store.Save("valid.json",s).Success);
        var bytes = historical ? HistoricalSaveFixtures.EncodePokedex(s) : File.ReadAllBytes(Path.Combine(dir, "valid.json"));
        var root = System.Text.Json.Nodes.JsonNode.Parse(bytes)!.AsObject();
        var payload = root["state"]!.AsObject();
        var baseState = historical ? payload["campaign"]!.AsObject() : payload;
        var campaign = historical ? baseState["campaign"]! : payload["campaign"]!["timeline"]!;
        switch(mutation)
        {
            case "rng":campaign["rngContract"]="unknown-version";break;
            case "clock":campaign["clock"]!["minutesOfDay"]=1440;break;
            case "empty-owner":campaign["partyOriginalTrainerIds"]![0]=123u;break;
            case "scene":campaign["scene"]!["dynamicWarp"]=new System.Text.Json.Nodes.JsonObject{["map"]="MAP_UNKNOWN",["x"]=0,["y"]=0};break;
            case "short-party":baseState["domain"]!["party"]=new System.Text.Json.Nodes.JsonArray();break;
        }
        string serialized=payload.ToJsonString(GameSaveJson.Options);root["integritySha256"]=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(serialized)));
        File.WriteAllText(Path.Combine(dir,"bad.json"),root.ToJsonString(GameSaveJson.Options));var result=store.Load("bad.json",s);Assert.False(result.Success);Assert.Null(result.Candidate);Assert.Equal(original,s.GameState.RandomState);Assert.Equal(identity,s.GameState.PlayerIdentity);Assert.Equal(0,s.Party.Count);
    }

    [Fact]public void SourceConstraintCompilerKeepsUnknownPathsBlockedAndChecksEntryBeforeSideEffects()
    {
        string root=Path.Combine(Path.GetTempPath(),"NewGame001-compiler",Guid.NewGuid().ToString("N"));string dir=Path.Combine(root,"data/maps/LittlerootTown");Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"scripts.inc"),"Entry::\n goto_if_ge VAR_STORY, 1, Later\n setflag FLAG_EARLY\n end\nLater::\n unimplemented_source_command\n end\n");
        Assert.False(NativeSourceScriptCompiler.Compile("Entry",root).IsSupported);
        var compiled=NativeSourceScriptCompiler.Compile("Entry",root,entryConditions:new Dictionary<string,int>{{"VAR_STORY",0}});Assert.True(compiled.IsSupported);var data=DataDrivenEventProgramCodec.FromCompiled(compiled);Assert.Equal(2,data.SchemaVersion);
        var content=new EventContentCatalog(new(1,[new("Entry",data,null)],[],new string('a',64)));
        var c=Content();var world=new WorldState("MAP_INSIDE_OF_TRUCK",2,2,Facing.Down,c.Maps);Assert.Equal(2,content.GetExecutable("Entry",world).Operations.Count);
        world.SetVar("VAR_STORY",1);var objects=new NativeObjectRegistry();var owned=ApplicationGameState.Empty(1);var before=owned.RandomState;var events=new WorldEventSession(world,objects,content,owned);
        Assert.False(events.RunMapCallback(world.CurrentMap,"Entry").Accepted);Assert.False(world.HasFlag("FLAG_EARLY"));Assert.Equal(before,owned.RandomState);Assert.False(events.IsActive);
        Assert.Throws<NotSupportedException>(()=>content.GetExecutable("Entry"));Assert.Throws<InvalidDataException>(()=>DataDrivenEventProgramCodec.ToCompiled(data with{SchemaVersion=1}));
        File.WriteAllText(Path.Combine(dir,"scripts.inc"),"Entry::\n setvar VAR_STORY, 1\n end\n");
        Assert.Throws<NotSupportedException>(()=>NativeSourceScriptCompiler.Compile("Entry",root,entryConditions:new Dictionary<string,int>{{"VAR_STORY",0}}));
        File.WriteAllText(Path.Combine(dir,"scripts.inc"),"Entry::\n special ChooseStarter\n end\n");
        Assert.Throws<NotSupportedException>(()=>NativeSourceScriptCompiler.Compile("Entry",root,entryConditions:new Dictionary<string,int>{{"VAR_STORY",0}}));
        File.WriteAllText(Path.Combine(dir,"scripts.inc"),"Entry::\n checkplayergender\n end\n");
        Assert.Throws<NotSupportedException>(()=>NativeSourceScriptCompiler.Compile("Entry",root,entryConditions:new Dictionary<string,int>{{"VAR_RESULT",0}}));
    }

    [Fact]public void EmptyInitialPartyRejectsTrainerBattleBeforeGenerationRngOrPartyMutation()
    {
        var s=New();var c=Content();var world=new WorldState("MAP_ROUTE102",25,16,Facing.Up,c.Maps);var dialogue=new RecordingDialogueService();
        var campaign=new TrainerCampaignSession(s.GameState,world,dialogue,TrainerCampaignConfiguration.SemanticV1());var before=s.GameState.RandomState;
        Assert.Throws<NotSupportedException>(()=>campaign.Update(new("empty-first","TRAINER_RICK","intro","defeat",null)));
        Assert.Equal(before,s.GameState.RandomState);Assert.Equal(0,s.Party.Count);Assert.False(dialogue.IsOpen);Assert.Null(campaign.ActiveSession);
    }
}

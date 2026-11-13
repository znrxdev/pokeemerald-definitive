using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;
using static Emerald.Application.CampaignMenuCommand001;

namespace Emerald.Application.Tests;

public sealed class Questionnaire002Tests
{
    private const string Mart = "MAP_PETALBURG_CITY_MART", Gift = "FLAG_SYS_MYSTERY_GIFT_ENABLE";
    private static readonly ushort[] Empty = [65535,65535,65535,65535], Password = [521,5131,4144,4138];

    private static TraversalSession Session(ushort[]? answer = null, bool dex = true, bool unlocked = false, bool oldale = false)
    {
        string dir = Path.Combine(AppContext.BaseDirectory,"Petalburg002");
        string mart = oldale ? "MAP_OLDALE_TOWN_MART" : Mart;
        string file = oldale ? Path.Combine(AppContext.BaseDirectory,"NewGameCorpus/Maps/OldaleTown_Mart.json") : Path.Combine(dir,"Mart.json");
        var map = ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(file))!);
        var bundle = JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(dir,"QuestionnaireEvents.json")),EventContentCatalog.JsonOptions)!;
        var content = new EventContentCatalog(bundle,movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        var basis = LegalNewGameTests.Content();
        var maps = oldale ? basis.Maps : new WorldMapCatalogue(basis.Maps.Maps.Append(map));
        var fresh = NewGameSessionFactory.Create(maps,content,new("HOENN",PlayerAvatar.Brendan),basis.Reset,[],basis.Doors,
            _=>new(true,"Component fixture"),new(TextSpeed.Instant),1,new WorldClock(()=>0));
        LegalNewGameTests.SettleTruck(fresh);
        if(dex) fresh.GameState.CampaignServices005!.Acquisition006!.ReceiveSourcePokedex();
        var room = new TraversalSession(maps,mart,0,5,Facing.Up,eventContent:content,gameState:ApplicationGameState.Empty(7),options:new(TextSpeed.Instant));
        var domain = fresh.CaptureGameSave();
        var at = room.CaptureGameSave();
        domain = domain with { Actors=at.Actors, World=domain.World with { Map=mart,X=0,Y=5,Elevation=3,Facing=Facing.Up,
            DynamicObjects=at.World.DynamicObjects,Metatiles=at.World.Metatiles,
            Flags=domain.World.Flags.Concat(dex ? ["FLAG_SYS_POKEDEX_GET"]:Array.Empty<string>()).Concat(unlocked ? [Gift]:Array.Empty<string>()).ToArray() } };
        return fresh.CreateGameSaveCandidate(domain,fresh.GameState.PlayerIdentity,services:fresh.CaptureCampaignServices005(),
            acquisition:fresh.GameState.CampaignServices005!.Acquisition006!.Capture(),stacks008:fresh.GameState.Inventory.StackSnapshot008().ToArray(),
            campaignBerries002:fresh.CaptureCampaignStateV2(),advanceBerryTime002:false,pokedexPreferences002:fresh.GameState.PokedexPreferences002,
            questionnaire002:answer is null ? null : QuestionnaireAnswer002.FromPhrase(answer));
    }

    private static void Advance(TraversalSession s,Func<bool> ready)
    {
        for(int i=0;i<2000&&!ready();i++)
        {
            if(s.Events!.Choice is null && s.Events.CanConfirmDialogue && s.Events.Snapshot.Dialogue is {} text)
                Assert.True(s.Events.Confirm(text.ExecutionId,text.Revision).Accepted);
            s.Tick(null);
            Assert.DoesNotContain("EventFailed",s.Events.Snapshot.LastResult,StringComparison.Ordinal);
        }
        Assert.True(ready(),s.Events!.Snapshot.LastResult+":"+s.Events.Snapshot.Phase);
    }
    private static void Open(TraversalSession s,bool yes=true)
    {
        for(int tick=0;tick<32;tick++)s.Tick(null);
        Assert.Equal(0x8F,s.EffectiveCell(0,4)!.Behavior);
        Assert.True(s.Interact().Accepted,s.Events!.Snapshot.LastResult);
        Advance(s,()=>s.Events!.Choice is not null);
        var choice=s.Events!.Choice!;
        Assert.True(s.Events.SelectChoice(choice.ExecutionId,choice.Revision,yes).Accepted);
        if(yes) Ready(s);
        else End(s);
    }
    private static void Ready(TraversalSession s)=>Advance(s,()=>s.Events!.EasyChatEditor002 is {Motion:EasyChatMotion002.None});
    private static void Press(TraversalSession s,CampaignMenuCommand001 key)
    {
        Assert.True(s.Events!.HandleEasyChat002(s.Events.Snapshot.ExecutionId!,key,true),key.ToString());
        s.Events.HandleEasyChat002(s.Events.Snapshot.ExecutionId!,key,false);
        Ready(s);
    }
    private static void Confirm(TraversalSession s)
    {
        Press(s,Start);
        Assert.Equal(EasyChatPage002.ConfirmPrompt,s.Events!.EasyChatEditor002!.Page);
        Assert.True(s.Events.EasyChatEditor002.Yes);
        Assert.True(s.Events.HandleEasyChat002(s.Events.Snapshot.ExecutionId!,CampaignMenuCommand001.Confirm,true));
        End(s);
    }
    private static void End(TraversalSession s)
    {
        Advance(s,()=>!s.Events!.IsActive);
        Assert.Contains(s.Events!.Snapshot.LastResult,new[]{"EventCompleted","SourceChoiceCommitted"});
        Assert.Contains(s.Events.Signals,signal=>signal.Kind=="EventCompleted");
        s.Tick(null);
        Assert.Null(s.SaveBlockedReason);
    }

    [Fact]
    public void DeclineAndCancelDoNotInventAnswersOrConsumeRng()
    {
        var s=Session(); var rng=s.GameState.RandomState;
        Open(s,false);
        Assert.Null(s.GameState.CampaignServices005!.Questionnaire002);
        Open(s);
        Assert.Equal(Empty,s.Events!.EasyChatEditor002!.Draft);
        Assert.False(s.Events.HandleEasyChat002("stale",Start,true));
        Press(s,Cancel);Press(s,Up);
        Assert.True(s.Events.HandleEasyChat002(s.Events.Snapshot.ExecutionId!,CampaignMenuCommand001.Confirm,true));
        End(s);
        Assert.Null(s.GameState.CampaignServices005.Questionnaire002);
        Assert.Equal(20,s.WorldSnapshot.Vars["VAR_0x8004"]);
        Assert.Equal(rng,s.GameState.RandomState);
        Assert.NotEqual(12,GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(s)).SchemaVersion);
    }

    [Theory]
    [InlineData(false,false,false)]
    [InlineData(true,false,true)]
    [InlineData(true,true,true)]
    public void ExactPasswordUnlocksOnlyWithDexAndClerkMovementIsSourceBound(bool dex,bool already,bool expected)
    {
        var s=Session(Password,dex,already); var rng=s.GameState.RandomState;
        Open(s); Confirm(s);
        Assert.Equal(expected,s.WorldSnapshot.Flags.Contains(Gift));
        Assert.Equal(2,s.WorldSnapshot.Vars["VAR_0x8004"]);
        Assert.Equal(0,s.WorldSnapshot.Vars["VAR_RESULT"]); // unchanged, still checked before VAR_RESULT
        Assert.Equal(1,s.WorldSnapshot.Vars["VAR_0x8008"]);
        Assert.Equal(Password,s.GameState.CampaignServices005!.Questionnaire002!.Words());
        Assert.Equal(rng,s.GameState.RandomState);
        Assert.Equal(Facing.Down,s.Snapshot.Facing); // metatile selected native slot 0 (player)
        Assert.Contains(s.Events!.MovementSignals,x=>x.ObjectId=="LOCALID_PETALBURG_MART_CLERK");
    }

    [Fact]
    public void NearPasswordDoesNotUnlockAndClearingAFormerAnswerIsARealCommit()
    {
        var s=Session([521,5131,4144,4140]);
        Open(s); Confirm(s);
        Assert.DoesNotContain(Gift,s.WorldSnapshot.Flags);
        Assert.Equal(0,s.WorldSnapshot.Vars["VAR_0x8004"]);
        // Re-open through normal facing after the source faceplayer operation.
        s.Tick(Facing.Up);s.Tick(null);
        Open(s);
        Press(s,Down);Press(s,Down);Press(s,CampaignMenuCommand001.Confirm);Press(s,Up);Press(s,CampaignMenuCommand001.Confirm);
        Assert.Equal(Empty,s.Events!.EasyChatEditor002!.Draft);
        Confirm(s);
        Assert.Equal(1,s.WorldSnapshot.Vars["VAR_RESULT"]);
        Assert.Equal(Empty,s.GameState.CampaignServices005!.Questionnaire002!.Words());
    }

    [Fact]
    public void EmptyUnchangedConfirmationIsStoredButSkipsTheClerkThankYouBranch()
    {
        var s=Session();var before=s.CaptureGameSave();
        Open(s);Confirm(s);
        Assert.Equal(Empty,s.GameState.CampaignServices005!.Questionnaire002!.Words());
        Assert.Equal(0,s.WorldSnapshot.Vars["VAR_RESULT"]);
        Assert.Empty(s.Events!.MovementSignals);
        var after=s.CaptureGameSave();
        Assert.Equal(before.WorldRandom,after.WorldRandom);Assert.Equal(before.Party,after.Party);
        Assert.Equal(before.Money,after.Money);Assert.Equal(before.Inventory.Items,after.Inventory.Items);
        var encoded=GameSaveIdentityCodec001.Encode(s);var decoded=GameSaveIdentityCodec001.Decode(encoded);
        Assert.Equal(12,decoded.SchemaVersion);
        Assert.Equal(Empty,decoded.Questionnaire002!.Words());
        var store=new GameSaveStore(Path.Combine(Path.GetTempPath(),"Questionnaire002",Guid.NewGuid().ToString("N")));
        Assert.True(store.Save("answer.json",s).Success);
        var loaded=store.Load("answer.json",Session());
        Assert.True(loaded.Success,loaded.Reason);
        Assert.Equal(Empty,loaded.Candidate!.GameState.CampaignServices005!.Questionnaire002!.Words());
        Assert.Equal(s.GameState.RandomState,loaded.Candidate.GameState.RandomState);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void V12RejectsInvalidFieldsNestedEnvelopeAndCorruptionEvenWithAnOuterRehash(int attack)
    {
        var s=Session(Password);
        var node=JsonNode.Parse(GameSaveIdentityCodec001.Encode(s))!.AsObject();
        var state=node["state"]!.AsObject();
        switch(attack)
        {
            case 0:state["questionnaire"]!["first"]=65534;break;
            case 1:state["questionnaire"]!["extra"]=1;break;
            case 2:state["baseSave"]!["schemaVersion"]=12;break;
            case 3:state["baseSave"]!["integritySha256"]=new string('0',64);break;
            case 4:state["questionnaire"]!.AsObject().Remove("fourth");break;
        }
        node["integritySha256"]=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state,GameSaveJson.Options)));
        Assert.ThrowsAny<Exception>(()=>GameSaveIdentityCodec001.Decode(JsonSerializer.SerializeToUtf8Bytes(node,GameSaveJson.Options)));
        Assert.Equal(Password,s.GameState.CampaignServices005!.Questionnaire002!.Words());
    }

    [Theory]
    [InlineData(false,"LOCALID_PETALBURG_MART_CLERK")]
    [InlineData(true,"LOCALID_OLDALE_MART_CLERK")]
    public void ChangedAnswerUsesTheSameSourceEditorAndQueryInTwoMarts(bool oldale,string clerk)
    {
        var s=Session(oldale:oldale);var rng=s.GameState.RandomState;
        Open(s);
        Press(s,CampaignMenuCommand001.Confirm); // word 1 -> keyboard
        Assert.Equal("TRAINER",s.Events!.EasyChatEditor002!.Groups[0]);
        Press(s,CampaignMenuCommand001.Confirm); // TRAINER -> native list
        Assert.Equal((ushort)533,s.Events.EasyChatEditor002!.Words[0].Id); // independent BAG literal
        Press(s,CampaignMenuCommand001.Confirm);
        Confirm(s);
        Assert.Equal(new ushort[]{533,65535,65535,65535},s.GameState.CampaignServices005!.Questionnaire002!.Words());
        Assert.Equal(1,s.WorldSnapshot.Vars["VAR_RESULT"]);
        Assert.DoesNotContain(Gift,s.WorldSnapshot.Flags);
        Assert.Equal(rng,s.GameState.RandomState);
        Assert.Contains(s.Events.MovementSignals,signal=>signal.ObjectId==clerk);
    }
}

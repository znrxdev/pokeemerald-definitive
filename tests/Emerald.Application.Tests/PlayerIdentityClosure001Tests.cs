using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PlayerIdentityClosure001Tests
{
    private static JsonDocument Oracle() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus","closure-identity-oracles-001.json")));
    private static Sfc32State State(JsonElement value)=>value.Deserialize<Sfc32State>();
    private static string Corpus(string name)=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus",name));
    private static string Fresh()
    {
        string path=Path.Combine(Environment.GetEnvironmentVariable("EMERALD_TEST_SAVE_ROOT")??Path.GetTempPath(),"PlayerIdentityClosure001",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(path);return path;
    }
    private static TraversalSession Create(bool identity=true)
    {
        var start=TrainerDevelopmentStart.Read(Corpus("win.json"));var state=start.CreateState();
        if(identity){state.BeginNewGamePlayerIdentity(1);state.CompleteNewGamePlayerIdentity();}
        var map=JsonSerializer.Deserialize<ImportedMap>(Corpus("route102.json"))!;
        var content=new EventContentCatalog(JsonSerializer.Deserialize<SourceEventBundle>(Corpus("trainer-events.json"),EventContentCatalog.JsonOptions)!,trainerBattlesEnabled:true);
        return new(new([ImportedWorldAdapter.Adapt(map)]),start.Map,start.X,start.Y,start.Facing,eventContent:content,gameState:state,
            trainers:start.Configuration());
    }
    private static void Confirm(TraversalSession s)
    {var d=s.Events!.Snapshot.Dialogue!;Assert.True(s.Events.Confirm(d.ExecutionId,d.Revision).Accepted);}
    private static void Win(TraversalSession s)
    {
        Assert.True(s.Interact().Accepted);string e=s.Events!.Snapshot.ExecutionId!;Confirm(s);
        Assert.NotNull(s.Events.SubmitTrainerMove098(e,MoveId.QuickAttack));Assert.NotNull(s.Events.SubmitTrainerMove098(e,MoveId.QuickAttack));
        Confirm(s);while(s.Events.Snapshot.Dialogue is not null)Confirm(s);s.Tick(null);
    }

    [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)]
    public void TwoSourceInitializationPhasesMatchIndependentVectorsIncludingInterveningDraws(int index)
    {
        using var oracle=Oracle();var v=oracle.RootElement.GetProperty("IdentityVectors")[index];
        var s=ApplicationGameState.Empty(77);s.BeginNewGamePlayerIdentity(v.GetProperty("TimerSeed").GetUInt32());
        Assert.True(s.IsPlayerIdentityInitializationPending);Assert.Null(s.PlayerIdentity);
        Assert.Equal(State(v.GetProperty("AfterLower")),s.RandomState);
        for(int i=0;i<v.GetProperty("InterveningDraws").GetInt32();i++)s.Random.Next32();
        Assert.Equal(State(v.GetProperty("BeforeUpper")),s.RandomState);
        var identity=s.CompleteNewGamePlayerIdentity();Assert.Equal(v.GetProperty("OriginalTrainerId").GetUInt32(),identity.OriginalTrainerId);
        Assert.Equal(PlayerIdentityOrigin001.NewGameBoundary,s.IdentityOrigin);Assert.False(s.IsPlayerIdentityInitializationPending);
        Assert.Equal(State(v.GetProperty("After")),s.RandomState);Assert.Equal(v.GetProperty("NextDraw").GetUInt32(),s.Random.Next32());
    }

    [Fact]
    public void IdentityCannotBeInitializedOrCompletedTwiceAndRejectsIncompleteSave()
    {
        var s=Create(false);s.GameState.BeginNewGamePlayerIdentity(1);var before=s.GameState.RandomState;
        Assert.Throws<InvalidOperationException>(()=>s.GameState.BeginNewGamePlayerIdentity(2));
        Assert.Throws<InvalidOperationException>(()=>s.GameState.InitializeExplicitDiagnosticIdentity(5));
        Assert.Equal(before,s.GameState.RandomState);
        Assert.False(new GameSaveStore(Fresh()).Save("pending.json",s).Success);
        s.GameState.CompleteNewGamePlayerIdentity();before=s.GameState.RandomState;
        Assert.Throws<InvalidOperationException>(()=>s.GameState.CompleteNewGamePlayerIdentity());
        Assert.Throws<InvalidOperationException>(()=>s.GameState.BeginNewGamePlayerIdentity(1));
        Assert.Equal(before,s.GameState.RandomState);Assert.Equal(3863703230u,s.GameState.PlayerIdentity!.OriginalTrainerId);
    }

    [Fact]
    public void ExplicitDiagnosticZeroOtidIsDistinctFromAbsenceAndConsumesNoRng()
    {
        var s=Create(false);var before=s.GameState.RandomState;s.GameState.InitializeExplicitDiagnosticIdentity(0);
        Assert.Equal(PlayerIdentityOrigin001.ExplicitDiagnostic,s.GameState.IdentityOrigin);Assert.Equal(before,s.GameState.RandomState);
        var store=new GameSaveStore(Fresh());Assert.True(store.Save("zero.json",s).Success);
        var loaded=store.Load("zero.json",Create(false));Assert.True(loaded.Success,loaded.Reason);
        Assert.Equal(0u,loaded.Candidate!.GameState.PlayerIdentity!.OriginalTrainerId);
        Assert.Equal(before,loaded.Candidate.GameState.RandomState);
    }









    [Fact]
    public void V1RemainsByteIdenticalAndLoadDoesNotInheritOrInventIdentityFromTheCurrentOwner()
    {
        var old=Create(false);byte[] before=GameSaveJson.Encode(old.CaptureGameSave());string dir=Fresh();var store=new GameSaveStore(dir);
        Assert.True(store.Save("old.json",old).Success);Assert.Equal(before,File.ReadAllBytes(Path.Combine(dir,"old.json")));
        var result=store.Load("old.json",Create());Assert.True(result.Success,result.Reason);var loaded=result.Candidate!;
        Assert.Null(loaded.GameState.PlayerIdentity);Assert.Equal(PlayerIdentityOrigin001.MissingInLegacyV1,loaded.GameState.IdentityOrigin);
        Assert.Throws<InvalidOperationException>(()=>loaded.GameState.BeginNewGamePlayerIdentity(1));
        Assert.Throws<InvalidOperationException>(()=>loaded.GameState.InitializeExplicitDiagnosticIdentity(55));
        Assert.Throws<InvalidOperationException>(()=>loaded.GameState.RestorePlayerIdentity(new(55)));
        Assert.Equal(before,File.ReadAllBytes(Path.Combine(dir,"old.json")));
    }

    private static void WriteEnvelope(string path,JsonObject root)
    {
        root["integritySha256"]=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(root["state"]!.ToJsonString())));
        File.WriteAllText(path,root.ToJsonString());
    }
    [Theory]
    [InlineData("compat")][InlineData("schema")][InlineData("missing-id")][InlineData("null-id")]
    [InlineData("overflow")][InlineData("negative")][InlineData("extra")][InlineData("integrity")][InlineData("duplicate")]
    public void InvalidV2NeverPartiallyReplacesAnExistingOwnerOrIdentity(string mode)
    {
        var s=Create();var before=s.GameState.RandomState;var identity=s.GameState.PlayerIdentity;
        var root=JsonNode.Parse(GameSaveIdentityCodec001.Encode(s))!.AsObject();var state=root["state"]!.AsObject();
        switch(mode)
        {
            case "compat":root["compatibility"]="canonical-domain-v1";break;
            case "schema":root["schemaVersion"]=3;break;
            case "missing-id":state.Remove("playerIdentity");break;
            case "null-id":state["playerIdentity"]=null;break;
            case "overflow":state["playerIdentity"]!["originalTrainerId"]=4294967296ul;break;
            case "negative":state["playerIdentity"]!["originalTrainerId"]=-1;break;
            case "extra":state["playerIdentity"]!["invented"]=1;break;
        }
        string dir=Fresh(),path=Path.Combine(dir,"bad.json");WriteEnvelope(path,root);
        if(mode=="integrity")File.WriteAllText(path,File.ReadAllText(path).Replace("\"money\":0","\"money\":1"));
        if(mode=="duplicate")File.WriteAllText(path,File.ReadAllText(path).Replace("\"originalTrainerId\":3863703230","\"originalTrainerId\":3863703230,\"originalTrainerId\":1"));
        var loaded=new GameSaveStore(dir).Load("bad.json",s);Assert.False(loaded.Success,loaded.Reason);
        Assert.Same(identity,s.GameState.PlayerIdentity);Assert.Equal(before,s.GameState.RandomState);Assert.Equal(0u,s.GameState.Wallet.Money);
    }

    [Fact]
    public void V2VersionAndIdentityAreExplicitAndCoveredByTheChecksum()
    {
        var s=Create();byte[] data=GameSaveIdentityCodec001.Encode(s);using var doc=JsonDocument.Parse(data);var root=doc.RootElement;
        Assert.Equal(2,root.GetProperty("schemaVersion").GetInt32());Assert.Equal("canonical-domain-v2-player-identity-v1",root.GetProperty("compatibility").GetString());
        Assert.Equal(3863703230u,root.GetProperty("state").GetProperty("playerIdentity").GetProperty("originalTrainerId").GetUInt32());
        Assert.Throws<InvalidDataException>(()=>GameSaveJson.Decode(data));
        var bad=Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(data).Replace("3863703230","3863703231"));
        Assert.Throws<InvalidDataException>(()=>GameSaveIdentityCodec001.Decode(bad));
    }

    [Fact]
    public void FailedV2PublicationPreservesTheOriginalV1FileAndCurrentIdentity()
    {
        string dir=Fresh();var legacy=Create(false);var oldStore=new GameSaveStore(dir);
        Assert.True(oldStore.Save("slot.json",legacy).Success);byte[] old=File.ReadAllBytes(Path.Combine(dir,"slot.json"));
        var identified=Create();var identity=identified.GameState.PlayerIdentity;var random=identified.GameState.RandomState;
        var failed=new GameSaveStore(dir,phase=>{if(phase==SaveWritePhase.BeforePublish)throw new IOException("Controlled V2 publish interruption");});
        Assert.False(failed.Save("slot.json",identified).Success);
        Assert.Equal(old,File.ReadAllBytes(Path.Combine(dir,"slot.json")));
        Assert.Same(identity,identified.GameState.PlayerIdentity);Assert.Equal(random,identified.GameState.RandomState);
    }


}

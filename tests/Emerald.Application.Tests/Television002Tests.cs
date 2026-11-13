using System.Text.Json;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class Television002Tests
{
    private const string House = "MAP_PETALBURG_CITY_WALLYS_HOUSE";
    private const string Counter = "GAME_STAT_GAME_STAT_WATCHED_TV";

    private static TraversalSession AtTv(Sfc32State rng, int parent = 0, Facing facing = Facing.Up,
        ushort x = 2, ushort y = 2)
    {
        string corpus = Path.Combine(AppContext.BaseDirectory, "Petalburg002");
        var map = ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
            File.ReadAllText(Path.Combine(corpus, "WallyHouse.json")))!);
        var bundle = JsonSerializer.Deserialize<SourceEventBundle>(
            File.ReadAllText(Path.Combine(corpus, "TelevisionEvents.json")), EventContentCatalog.JsonOptions)!;
        var state = new ApplicationGameState(new PartyState([]), rng);
        var session = new TraversalSession(new([map]), House, x, y, facing,
            eventContent:new(bundle, sceneServicesEnabled:true),gameState:state,options:new(TextSpeed.Instant));
        if (parent == 0) return session;
        var saved = session.CaptureGameSave();
        var variables = new Dictionary<string,int>(saved.World.Variables) { ["VAR_TEMP_3"] = parent };
        return session.CreateGameSaveCandidate(saved with { World=saved.World with { Variables=variables } });
    }

    private static string Speak(TraversalSession session)
    {
        session.Tick(null);
        var started = session.Interact();
        Assert.True(started.Accepted,started.Reason);
        string first = session.Events!.Snapshot.Dialogue!.Text;
        for (int tick = 0; tick < 500 && session.Events.IsActive; tick++)
        {
            if (session.Events.CanConfirmDialogue && session.Events.Snapshot.Dialogue is { } text)
            {
                var continued = session.Events.Confirm(text.ExecutionId,text.Revision);
                Assert.True(continued.Accepted,continued.Reason);
            }
            session.Tick(null);
        }
        Assert.False(session.Events.IsActive, session.Events.Snapshot.LastResult);
        Assert.Equal("EventCompleted", session.Events.Snapshot.LastResult);
        return first;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FirstViewingDrawsOneSourceWordAndRetainsTheParentAcrossReinteractionAndDisk(bool mother)
    {
        // Independent SFC32 vectors. The first result is 7 or 65536.
        var rng = mother ? new Sfc32State(0,65536,3,0,1) : new Sfc32State(1,2,3,4,1);
        var expected = mother ? new Sfc32State(65664,27,6356992,1,1) : new Sfc32State(2,27,6291463,5,1);
        var session = AtTv(rng);
        Assert.Equal(0x86, session.EffectiveCell(2,1)!.Behavior);
        Assert.StartsWith(mother ? "MOM might like" : "DAD might like", Speak(session), StringComparison.Ordinal);
        Assert.Equal(expected, session.GameState.RandomState);
        Assert.Equal(mother ? 1 : 2, session.WorldSnapshot.Vars["VAR_TEMP_3"]);
        Assert.Equal(1, session.WorldSnapshot.Vars[Counter]);
        Assert.Equal(2, session.EffectiveCell(2,1)!.MetatileId);
        Assert.Equal(1, session.EffectiveCell(2,1)!.Collision);
        Assert.StartsWith(mother ? "MOM might like" : "DAD might like", Speak(session), StringComparison.Ordinal);
        Assert.Equal(expected, session.GameState.RandomState);
        Assert.Equal(2, session.WorldSnapshot.Vars[Counter]);

        string directory = Path.Combine(Path.GetTempPath(),"Television002",Guid.NewGuid().ToString("N"));
        var store = new GameSaveStore(directory);
        Assert.True(store.Save("television.json",session).Success);
        var loaded = store.Load("television.json",AtTv(rng));
        Assert.True(loaded.Success,loaded.Reason);
        Assert.Equal(expected,loaded.Candidate!.GameState.RandomState);
        Assert.Equal(2,loaded.Candidate.WorldSnapshot.Vars[Counter]);
        Assert.StartsWith(mother ? "MOM might like" : "DAD might like",Speak(loaded.Candidate),StringComparison.Ordinal);
        Assert.Equal(expected,loaded.Candidate.GameState.RandomState);
        Assert.Equal(3,loaded.Candidate.WorldSnapshot.Vars[Counter]);
    }

    [Theory]
    [InlineData(1,"MOM")]
    [InlineData(2,"DAD")]
    [InlineData(3,"DAD")]
    [InlineData(4,"MOM")]
    [InlineData(65535,"DAD")]
    public void ExistingScratchValueUsesSourceParityWithoutAnotherRngDraw(int parent,string text)
    {
        var rng = new Sfc32State(1,2,3,4,1);
        var session = AtTv(rng,parent);
        Assert.StartsWith(text+" might like",Speak(session),StringComparison.Ordinal);
        Assert.Equal(rng,session.GameState.RandomState);
        Assert.Equal(parent,session.WorldSnapshot.Vars["VAR_TEMP_3"]);
    }

    [Theory]
    [InlineData(Facing.Left,2,2)]
    [InlineData(Facing.Right,2,2)]
    [InlineData(Facing.Down,2,2)]
    public void TelevisionRequiresFacingNorthBeforeStartingAnEvent(Facing facing,ushort x,ushort y)
    {
        var session = AtTv(new(1,2,3,4,1),facing:facing,x:x,y:y);
        var before = session.GameState.RandomState;
        Assert.False(session.Interact().Accepted);
        Assert.False(session.Events!.IsActive);
        Assert.Equal(before,session.GameState.RandomState);
        Assert.DoesNotContain(Counter,session.WorldSnapshot.Vars.Keys);
    }

    [Fact]
    public void SourceGateRejectsBroadcastStateBeforeLocksStatisticsOrRngAndStatisticSaturates()
    {
        var rng = new Sfc32State(1,2,3,4,1);
        var session = AtTv(rng);
        var domain = session.CaptureGameSave();
        var flags = domain.World.Flags.Append("FLAG_SYS_TV_START").ToArray();
        var blocked = session.CreateGameSaveCandidate(domain with { World=domain.World with { Flags=flags } });
        Assert.False(blocked.Interact().Accepted);
        Assert.Equal(0,blocked.Events!.Snapshot.LockCount);
        Assert.Equal(rng,blocked.GameState.RandomState);
        Assert.DoesNotContain(Counter,blocked.WorldSnapshot.Vars.Keys);
        var variables = new Dictionary<string,int>(domain.World.Variables) { [Counter]=0xFFFFFF };
        var capped = session.CreateGameSaveCandidate(domain with { World=domain.World with { Variables=variables } });
        Speak(capped);
        Assert.Equal(0xFFFFFF,capped.WorldSnapshot.Vars[Counter]);
    }
}

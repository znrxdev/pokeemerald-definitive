using Emerald.Core;
using Emerald.World;
using System.Text.Json;
using MapPosition = Emerald.World.MapPosition;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceNpcFacing002Tests
{
    private const string Pair = "MOVEMENT_TYPE_FACE_DOWN_AND_RIGHT";
    private static readonly MapPosition Player = new("MAP_ROUTE102", 11, 8);
    private static NativeNpcState Actor(string type = Pair) => new(new("MAP_ROUTE102", "LOCALID_4", "OBJ_EVENT_GFX_LASS",
        8, 7, SourceNpcFacing002.InitialFacing(type), type, "Route102_EventScript_Tiana", "", "source/map.json", "0"));
    private static Sfc32Random Rng(uint a, uint b = 0, uint c = 0, uint counter = 0)
    {
        Sfc32Random random = default; random.Restore(new Sfc32State(a, b, c, counter, 1)); return random;
    }
    // Direct transcription of include/random.h / random.c, independent of the
    // C# callback and its delay/direction helpers. States below are explicit
    // component vectors, not prepared campaign RNG oracles.
    private static ushort Reference16(ref Sfc32State state)
    {
        uint result = unchecked(state.A + state.B + state.Counter);
        state = new(state.B ^ (state.B >> 9), unchecked(state.C * 9),
            unchecked(result + ((state.C << 21) | (state.C >> 11))), unchecked(state.Counter + state.Stream), state.Stream);
        return (ushort)(result >> 16);
    }

    [Fact]
    public void FollowDirectionsMatchTheIndependentlyReviewedLiteralCBranchMatrix()
    {
        using var file=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus/facing-source-vectors002.json")));
        var columns=file.RootElement.GetProperty("direction_columns").EnumerateArray().Select(x=>x.GetString()!).ToArray();
        foreach(var row in file.RootElement.GetProperty("follow_vectors").EnumerateArray())
        {
            int dx=row.GetProperty("dx").GetInt32(),dy=row.GetProperty("dy").GetInt32();
            var expected=row.GetProperty("expected").EnumerateArray().Select(x=>Enum.Parse<Facing>(x.GetString()!)).ToArray();
            for(int i=0;i<columns.Length;i++)
                Assert.True(expected[i]==SourceNpcFacing002.FollowDirection(columns[i],dx,dy),$"{columns[i]} dx={dx} dy={dy}: expected {expected[i]}");
        }
    }

    [Fact]
    public void SixSourcePairsUseTheirInitialFacingBitOrderAndDistinctDelayTables()
    {
        (string Type, Facing Initial, Facing Other, bool Medium)[] rows =
        [
            ("FACE_DOWN_AND_UP", Facing.Down, Facing.Up, true),
            ("FACE_LEFT_AND_RIGHT", Facing.Left, Facing.Right, true),
            ("FACE_UP_AND_LEFT", Facing.Up, Facing.Left, false),
            ("FACE_UP_AND_RIGHT", Facing.Up, Facing.Right, false),
            ("FACE_DOWN_AND_LEFT", Facing.Down, Facing.Left, false),
            ("FACE_DOWN_AND_RIGHT", Facing.Down, Facing.Right, false)
        ];
        foreach (var row in rows)
        {
            string type = "MOVEMENT_TYPE_" + row.Type;
            Assert.Equal(row.Initial, SourceNpcFacing002.InitialFacing(type));
            Assert.Equal(row.Initial, SourceNpcFacing002.Direction(type, 0));
            Assert.Equal(row.Other, SourceNpcFacing002.Direction(type, 65535));
            Assert.Equal(row.Medium ? new[] {32,64,96,128} : new[] {32,48,64,80},
                Enumerable.Range(0,4).Select(i => SourceNpcFacing002.Delay(type, (ushort)i)));
            var actor = Actor(); actor.SetMovementType(type);
            Assert.Equal(row.Initial, actor.Facing); Assert.Equal(row.Initial, actor.OriginalFacing);
        }
        Assert.False(SourceNpcFacing002.IsPair("MOVEMENT_TYPE_LOOK_AROUND"));
        Assert.Throws<ArgumentException>(() => SourceNpcFacing002.Delay("invalid", 0));
    }

    [Fact]
    public void InitialCallbackOnlyChoosesDelayThenExpiryChoosesDirectionBeforeDelay()
    {
        var actor = Actor(); var random = Rng(3u << 16); // F01: first Random16=3 ->80
        var expected = random.Capture(); Assert.Equal(3, Reference16(ref expected));
        Assert.False(actor.TickFacing002(ref random, Player, false, 3));
        Assert.Equal(expected, random.Capture()); Assert.Equal(Facing.Down, actor.Facing);
        for (int i=0;i<79;i++) Assert.False(actor.TickFacing002(ref random, Player, false, 3));
        Assert.Equal(expected, random.Capture()); // F02: no early direction draw
        random = Rng(65532, 0, 14563, 4); // F03: next two16bit draws are literally1,2
        expected = random.Capture(); Assert.Equal(1, Reference16(ref expected)); Assert.Equal(2, Reference16(ref expected));
        Assert.True(actor.TickFacing002(ref random, Player, false, 3));
        Assert.Equal(Facing.Right, actor.Facing); Assert.Equal(expected, random.Capture());
        for (int i=0;i<63;i++) actor.TickFacing002(ref random, Player, false, 3);
        Assert.Equal(expected, random.Capture());
        random = Rng(65535, counter:1); // F04: direction1 repeatsRight; delay0=32
        expected = random.Capture(); Assert.Equal(1, Reference16(ref expected)); Assert.Equal(0, Reference16(ref expected));
        Assert.False(actor.TickFacing002(ref random, Player, false, 3));
        Assert.Equal(expected, random.Capture()); Assert.Equal(Facing.Right, actor.Facing);
        Assert.Equal((8,7,0),(actor.X,actor.Y,actor.AcceptedMoves));
    }

    [Theory]
    [InlineData(3,3,true,3,Facing.Down,1)]
    [InlineData(3,2,true,3,Facing.Right,1)]
    [InlineData(-3,-2,true,3,Facing.Down,1)]
    [InlineData(4,0,true,3,Facing.Down,0)]
    [InlineData(0,1,false,3,Facing.Down,0)]
    [InlineData(0,1,true,0,Facing.Down,0)]
    public void DashFollowUsesDestinationSquareAndSuppressesOnlyDirectionDraw(int dx,int dy,bool dash,int range,Facing facing,int draws)
    {
        var actor=Actor();var random=Rng(3u<<16);
        actor.TickFacing002(ref random, Player, false, 3);
        random=Rng(1u<<16);var expected=random.Capture();
        if(draws==1) _=Reference16(ref expected);
        actor.TickFacing002(ref random,new("MAP_ROUTE102",(ushort)(8+dx),(ushort)(7+dy)),dash,range);
        Assert.Equal(facing,actor.Facing);Assert.Equal(expected,random.Capture());
    }

    [Fact]
    public void HeldMovementPausesAndClearingItRestartsCallbackWithoutChangingCycle()
    {
        var actor=Actor();var random=Rng(3u<<16);
        actor.TickFacing002(ref random,Player,false,3);
        var before=random.Capture();actor.SetMovementLocked(true);
        for(int i=0;i<100;i++)actor.TickFacing002(ref random,Player,true,3);
        Assert.Equal(before,random.Capture());Assert.Equal(Facing.Down,actor.Facing);
        actor.SetFacing(Facing.Right);actor.SetMovementLocked(false);
        var expected=random.Capture();_=Reference16(ref expected);
        actor.TickFacing002(ref random,Player,false,3);
        Assert.Equal(expected,random.Capture());Assert.Equal(Facing.Right,actor.Facing);
        actor.ResetFacingForRespawn002();Assert.Equal(Facing.Down,actor.Facing);
        expected=random.Capture();_=Reference16(ref expected);
        actor.TickFacing002(ref random,Player,false,3);Assert.Equal(expected,random.Capture());
    }

    [Fact]
    public void NativeResidencyEdgesAreInclusiveAndIndependentOfRenderViewport()
    {
        Assert.True(SourceNpcFacing002.InView(11,13,20,20));
        Assert.True(SourceNpcFacing002.InView(30,29,20,20));
        foreach(var (x,y) in new[]{(10,20),(31,20),(20,12),(20,30)})
            Assert.False(SourceNpcFacing002.InView(x,y,20,20));
    }

    private static TraversalSession Campaign(ushort x=11,ushort y=8,bool trainers=false)
    {
        // Component fixture only. Normal runtime evidence starts from an
        // unchanged legal save and navigates here through player controls.
        var legal=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(legal);
        var content=LegalNewGameTests.Content();
        var game=ApplicationGameState.Empty(17);
        if(trainers)
        {
            var pokemon=new PersistentPokemon(SpeciesId.Mudkip,20,
                ExperienceTables.For(SpeciesCatalog.Get(SpeciesId.Mudkip).GrowthRate,20),NatureId.Hardy,IndividualValues.Max,new(),67);
            game.Party.Add(PartyPokemon.Create(100,pokemon,[new((int)Emerald.Battle.MoveId.Tackle,35,35)]));game.Party.SelectActive(0);
        }
        var events=trainers?new EventContentCatalog(JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory,"Corpus/route102-trainers002.json")),EventContentCatalog.JsonOptions)!,
            movementEnabled:true,trainerBattlesEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true):content.Events;
        var shell=new TraversalSession(content.Maps,"MAP_ROUTE102",x,y,gameState:game,
            eventContent:events,trainers:trainers?TrainerCampaignConfiguration098.SemanticV1():null);
        return shell.CreateGameSaveCandidate(shell.CaptureGameSave(),legal.GameState.PlayerIdentity,
            campaign:legal.CaptureCampaignState(),services:legal.CaptureCampaignServices005());
    }

    [Theory]
    [InlineData(8,10,Facing.Down)]
    [InlineData(11,7,Facing.Right)]
    public void ActualAmbientCallbackFindsBothTianaSightLinesWithoutInjectingHerFacing(ushort x,ushort y,Facing facing)
    {
        var s=Campaign(x,y,trainers:true);
        for(int i=0;i<500&&!s.Events!.IsActive;i++)s.Tick(null);
        Assert.True(s.Events!.IsActive,s.Events.Snapshot.LastResult);
        Assert.Equal("Route102_EventScript_Tiana",s.Events.Snapshot.EventId);
        Assert.Equal(facing,s.Actors.Single(a=>a.LocalId=="LOCALID_4").Facing);
        Assert.Contains(s.Events.Signals,p=>p.Kind=="TrainerSight");
        Assert.DoesNotContain(s.Signals,p=>p.Kind=="StepStarted");
        for(int i=0;i<200&&s.Events.TrainerBattles!.Phase!=TrainerCampaignPhase098.Intro;i++)s.Tick(null);
        Assert.Equal(TrainerCampaignPhase098.Intro,s.Events.TrainerBattles!.Phase);
        Assert.Equal(facing,s.Actors.Single(a=>a.LocalId=="LOCALID_4").Facing);
    }

    [Fact]
    public void TraversalInitializesTianaDownAndMenuFreezesHerSharedRngWithoutCatchUp()
    {
        var s=Campaign();Assert.Equal(Facing.Down,Assert.Single(s.Actors,a=>a.LocalId=="LOCALID_4").Facing);
        var expected=s.GameState.RandomState;int pause=new[]{32,48,64,80}[Reference16(ref expected)%4];
        s.Tick(null);Assert.Equal(expected,s.GameState.RandomState);
        var menu=s.Events!.Menus001!;menu.OpenField();
        for(int i=0;i<200;i++)s.Tick(null);
        Assert.Equal(expected,s.GameState.RandomState);
        Assert.True(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand001.Cancel));
        for(int i=0;i<pause-1;i++)s.Tick(null);
        Assert.Equal(expected,s.GameState.RandomState);
        var direction=(Reference16(ref expected)&1)==0?Facing.Down:Facing.Right;_=Reference16(ref expected);
        s.Tick(null);Assert.Equal(expected,s.GameState.RandomState);
        Assert.Equal(direction,Assert.Single(s.Actors,a=>a.LocalId=="LOCALID_4").Facing);
    }

    [Fact]
    public void SaveLoadPreservesFacingAndRngButLegitimatelyRestartsOnlySpriteDelay()
    {
        var s=Campaign();for(int i=0;i<400&&s.Actors.Single(a=>a.LocalId=="LOCALID_4").Facing!=Facing.Right;i++)s.Tick(null);
        Assert.Equal(Facing.Right,s.Actors.Single(a=>a.LocalId=="LOCALID_4").Facing);
        var before=s.GameState.RandomState;var encoded=GameSaveIdentityCodec001.Encode(s);
        Assert.Equal(before,s.GameState.RandomState);
        var copy=s.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(encoded),advanceBerryTime002:false);
        Assert.Equal(before,copy.GameState.RandomState);Assert.Equal(Facing.Right,copy.Actors.Single(a=>a.LocalId=="LOCALID_4").Facing);
        var actor=copy.CaptureGameSave().Actors.Active.Single(a=>a.Key.EndsWith(":LOCALID_4",StringComparison.Ordinal));
        Assert.Equal((0,0),(actor.Cycle,actor.AcceptedMoves));
        var expected=before;_=Reference16(ref expected);copy.Tick(null);
        Assert.Equal(expected,copy.GameState.RandomState);Assert.Equal(Facing.Right,copy.Actors.Single(a=>a.LocalId=="LOCALID_4").Facing);
    }
}

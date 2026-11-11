using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class Route102TrainerSight002Tests
{
    private static readonly string Corpus = Path.Combine(AppContext.BaseDirectory, "Corpus");
    private static readonly WorldMap Map = ImportedWorldAdapter.Adapt(
        JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(Corpus, "route102.json")))!);

    private static (WorldState World, NativeObjectRegistry Objects, WorldEventSession Events, ApplicationGameState State)
        Create(ushort x, ushort y)
    {
        var world = new WorldState(Map.Id, x, y, Facing.Left, new WorldMapCatalogue([Map]));
        world.MarkFreshNewGame();
        var objects = new NativeObjectRegistry();
        objects.EnterMap(Map.Id, world, Map.Objects.Select(definition =>
        {
            using var json = JsonDocument.Parse(definition.RawJson);
            var facing = definition.MovementType.EndsWith("_UP", StringComparison.Ordinal) ? Facing.Up : Facing.Down;
            return new SourceObjectEvent(Map.Id, definition.LocalId, definition.GraphicsId, definition.X, definition.Y,
                facing, definition.MovementType, json.RootElement.GetProperty("script").GetString()!, "", "Route102", definition.Flag);
        }));
        var state = ApplicationGameState.Empty(17);
        state.BeginNewGamePlayerIdentity(100);
        state.CompleteNewGamePlayerIdentity();
        var starter = new PersistentPokemon(SpeciesId.Mudkip, 20,
            ExperienceTables.For(SpeciesCatalog.Get(SpeciesId.Mudkip).GrowthRate, 20), NatureId.Hardy,
            IndividualValues.Max, new(), 67);
        state.Party.Add(PartyPokemon.Create(100, starter, [new((int)MoveId.Tackle, 35, 35)]));
        state.Party.SelectActive(0);
        var bundle = JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(Corpus, "route102-trainers002.json")),
            EventContentCatalog.JsonOptions)!;
        var content = new EventContentCatalog(bundle, movementEnabled: true, trainerBattlesEnabled: true,
            sourceObjectsEnabled: true, sceneServicesEnabled: true);
        var events = new WorldEventSession(world, objects, content, state, TrainerCampaignConfiguration098.SemanticV1(),
            options: new(TextSpeed.Instant));
        return (world, objects, events, state);
    }

    // Independently read from the source Route102 map and battle flags.
    [Theory]
    [InlineData("Calvin", 2, 33, 17, 33, 16, Facing.Down, Facing.Up, 1598, 80, "MALE")]
    [InlineData("Rick", 3, 25, 13, 25, 14, Facing.Up, Facing.Down, 1895, 64, "MALE")]
    [InlineData("Tiana", 4, 8, 10, 8, 9, Facing.Down, Facing.Up, 1883, 64, "FEMALE")]
    [InlineData("Tiana", 4, 11, 7, 10, 7, Facing.Right, Facing.Left, 1883, 64, "FEMALE")]
    [InlineData("Allen", 9, 19, 7, 19, 6, Facing.Down, Facing.Up, 1613, 48, "MALE")]
    public void LiveFacingTriggersOriginalApproachBattleAndOnePayout(string trainer, int local, ushort x, ushort y,
        ushort npcX, ushort npcY, Facing facing, Facing playerFacing, int flag, uint money, string cue)
    {
        var (world, objects, events, state) = Create(x, y);
        string id = $"LOCALID_{local}";
        string symbol = $"Route102_EventScript_{trainer}";
        var actor = objects.Find(id)!;
        actor.SetFacing(facing);
        var before = state.RandomState;
        var wallet = state.Wallet.Money;
        var definition = Assert.Single(Map.Objects, definition => definition.LocalId == id);
        Assert.Equal(Math.Abs(npcX - actor.X) + Math.Abs(npcY - actor.Y) + 1,
            WorldEventSession.TrainerSightDistance002(world, objects, definition, actor));
        events.ValidateProgram(symbol);
        Assert.True(events.TryTrainerSight002(), events.Snapshot.LastResult);
        Assert.Equal(symbol, events.Snapshot.EventId);
        Assert.True(events.Snapshot.InputLocked);
        Assert.Equal(before, state.RandomState);
        Assert.Equal("MUS_ENCOUNTER_" + cue, Assert.Single(events.Sounds!.Requests).Identity);
        long tick = 0;
        while (++tick <= 160 && events.TrainerBattles!.Phase != TrainerCampaignPhase098.Intro)
            events.Tick(tick, null);
        Assert.True(events.TrainerBattles!.Phase == TrainerCampaignPhase098.Intro,
            $"{events.Snapshot.LastResult} phase={events.Snapshot.Phase} pc={events.ProgramCounter}");
        Assert.Equal((npcX, npcY, facing), (actor.X, actor.Y, actor.Facing));
        Assert.Equal("MOVEMENT_TYPE_FACE_"+facing.ToString().ToUpperInvariant(),actor.MovementType);
        Assert.Equal(playerFacing, world.Facing);
        Assert.Contains(events.MovementSignals, signal => signal.Command == "emote_exclamation_mark");

        void Confirm()
        {
            var dialogue = Assert.IsType<DialogueSnapshot>(events.Snapshot.Dialogue);
            Assert.True(events.Confirm(dialogue.ExecutionId, dialogue.Revision).Accepted);
            events.Tick(++tick, null);
        }
        while (tick < 300 && events.TrainerBattles.Phase == TrainerCampaignPhase098.Intro) Confirm();
        for (int i = 0; i < 16 && events.TrainerBattles.Phase == TrainerCampaignPhase098.Active; i++)
            events.TrainerBattles.SubmitMove(events.Snapshot.ExecutionId!, MoveId.Tackle);
        Assert.Equal(TrainerCampaignPhase098.DefeatText, events.TrainerBattles.Phase);
        while (tick < 500 && events.IsActive) Confirm();
        Assert.False(events.IsActive);
        Assert.Equal(wallet + money, state.Wallet.Money);
        Assert.True(world.HasFlag($"FLAG_NATIVE_BIT_{flag}"));
        Assert.False(events.TryTrainerSight002());
        Assert.Equal(1, events.Snapshot.ReleaseCount);

        var settled = state.RandomState;
        Assert.True(events.Interact(false).Accepted);
        Assert.Equal($"Route102_Text_{trainer}PostBattle", events.Snapshot.Dialogue?.MessageId);
        while (tick < 700 && events.IsActive) Confirm();
        Assert.Equal(settled, state.RandomState);
        Assert.Equal(wallet + money, state.Wallet.Money);
        var savedActor = Assert.Single(objects.CapturePersistentState().Active, saved => saved.Key == $"{Map.Id}:{id}");
        Assert.Equal((npcX, npcY), (savedActor.X, savedActor.Y));
    }

    [Theory]
    [InlineData(25, 12)]
    [InlineData(19, 8)]
    [InlineData(24, 13)]
    public void OutOfRangeAndDiagonalNeverAcquireTheBattleOwner(ushort x, ushort y)
    {
        var (_, _, events, state) = Create(x, y);
        var before = state.RandomState;
        Assert.False(events.TryTrainerSight002());
        Assert.False(events.IsActive);
        Assert.Equal(before, state.RandomState);
        Assert.Empty(events.Sounds!.Requests);
    }

    [Fact]
    public void OccupiedPathDoesNotAcquireTheBattleOwner()
    {
        var (world, objects, events, state) = Create(33, 17);
        objects.Find("LOCALID_3")!.SetPosition(33, 16);
        world.SetDynamicObjectPosition(Map.Id + ":LOCALID_3", Map.Id, 33, 16);
        var before = state.RandomState;
        Assert.False(events.TryTrainerSight002());
        Assert.Equal(before, state.RandomState);
    }
}

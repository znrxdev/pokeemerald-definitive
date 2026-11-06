using Emerald.Application;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PokemonCenterMaintenance001Tests
{
    private static WorldMap SourceCenter() => LegalNewGameTests.Content().Maps.Find("MAP_OLDALE_TOWN_POKEMON_CENTER_1F")!;

    [Fact]
    public void PolicyUsesRealStairAndPreservesOriginalMapBytesAndObjects()
    {
        var source = SourceCenter(); var map = PokemonCenterMaintenance001.Apply(source);
        Assert.Equal(source.Objects.Count + 1, map.Objects.Count);
        Assert.Equal(source.OriginalHeaderJson, map.OriginalHeaderJson); Assert.Same(source.Cells, map.Cells); Assert.Same(source.Warps, map.Warps);
        var scientist = map.Objects.Single(o => o.LocalId == PokemonCenterMaintenance001.LocalId);
        Assert.Equal((ushort)1, scientist.X); Assert.Equal((ushort)6, scientist.Y); Assert.Equal((byte)0, scientist.Elevation);Assert.Equal((byte)4,map.Cell(1,6)!.Elevation);
        Assert.Equal("OBJ_EVENT_GFX_SCIENTIST_1", scientist.GraphicsId); Assert.Equal("MOVEMENT_TYPE_FACE_RIGHT", scientist.MovementType);
        Assert.Equal(1,PokemonCenterMaintenance001.SourceVisualPriority(map,scientist));
        Assert.Same(map, PokemonCenterMaintenance001.Apply(map));
        Assert.DoesNotContain(source.Objects, o => o.LocalId == PokemonCenterMaintenance001.LocalId);
    }

    [Fact]
    public void PolicyCannotMoveTheScientistOffTheStairOrAffectUnrelatedMaps()
    {
        var source = SourceCenter();
        Assert.Throws<InvalidDataException>(() => PokemonCenterMaintenance001.Apply(source, new(source.Id, 2, 6, Facing.Right)));
        Assert.Throws<InvalidDataException>(() => PokemonCenterMaintenance001.Apply(source, new("MAP_OTHER", 1, 6, Facing.Right)));
        var town = LegalNewGameTests.Content().Maps.Find("MAP_OLDALE_TOWN")!;
        Assert.Same(town, PokemonCenterMaintenance001.Apply(town));
        Assert.Throws<InvalidDataException>(() => PokemonCenterMaintenance001.Apply(town, new(town.Id, 1, 6, Facing.Right)));
    }

    [Fact]
    public void MissingOrAmbiguousUpstairsWarpAndOriginalObjectCollisionFailClosed()
    {
        var source = SourceCenter();
        Assert.Throws<NotSupportedException>(() => PokemonCenterMaintenance001.Apply(source with { Warps = [] }));
        var stair = source.Warps.Single(w => w.DestinationMap.EndsWith("_POKEMON_CENTER_2F", StringComparison.Ordinal));
        Assert.Throws<NotSupportedException>(() => PokemonCenterMaintenance001.Apply(source with { Warps = source.Warps.Append(stair).ToArray() }));
        Assert.Throws<InvalidDataException>(() => PokemonCenterMaintenance001.Apply(source with { Objects = source.Objects.Append(new("ORIGINAL", "SOURCE", 1, 6, 4, "MOVEMENT_TYPE_FACE_RIGHT", "0", "{}")).ToArray() }));
    }

    [Fact]
    public void SharedEventContentHasNoStoryOrDomainMutation()
    {
        var bundle = PokemonCenterMaintenance001.Content(); var content = new EventContentCatalog(bundle);
        var program = content.GetExecutable(PokemonCenterMaintenance001.EventId);
        Assert.Equal(new[] { EventOpCode.LockAll, EventOpCode.FacePlayer, EventOpCode.Message, EventOpCode.ReleaseAll, EventOpCode.End }, program.Operations.Select(o => o.Code));
        Assert.Equal(PokemonCenterMaintenance001.Message, content.Dialogue(PokemonCenterMaintenance001.TextId).RawText);
        Assert.StartsWith("edition/", program.SourcePath);
    }

    [Theory][InlineData(2,6,Facing.Left)][InlineData(1,7,Facing.Up)]
    public void ActualOccupancyBlocksTheWarpAndDialogueRepeatsWithControlsReturned(ushort x,ushort y,Facing facing)
    {
        // Source-backed isolated fixture; this is not a legal campaign replay.
        var source = SourceCenter(); var map = PokemonCenterMaintenance001.Apply(source);
        var s = new TraversalSession(new([map]), source.Id, x, y, facing,
            eventContent: new(PokemonCenterMaintenance001.Content()), warpResources: _ => WarpResourceStatus.Available);
        var rng = s.GameState.RandomState;
        for (int i = 0; i < 80; i++) s.Tick(facing);
        Assert.Equal(source.Id, s.Snapshot.Map); Assert.Equal(x, s.Snapshot.X); Assert.Equal(y, s.Snapshot.Y);
        for (int repeat = 0; repeat < 2; repeat++)
        {
            s.Tick(null); Assert.True(s.Interact().Accepted);
            Assert.Contains("maintenance", s.Events!.Snapshot.Dialogue!.RawText);
            for (int i = 0; i < 20 && s.Events.IsActive; i++)
            {
                var dialogue = s.Events.Snapshot.Dialogue;
                if (dialogue is not null) s.Events.Confirm(dialogue.ExecutionId, dialogue.Revision);
                s.Tick(null);
            }
            Assert.False(s.Events.IsActive); Assert.Equal(0, s.Events.Snapshot.LockCount - s.Events.Snapshot.ReleaseCount);
        }
        Assert.Equal(rng, s.GameState.RandomState);
    }
}

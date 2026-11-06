using Emerald.Application;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class GrassFieldEffect001Tests
{
    private static MapPosition Cell(ushort x, string map = "MAP_ROUTE101") => new(map, x, 12);
    private static GrassActorSample001 Player(ushort x, bool walking = true, string map = "MAP_ROUTE101") => new("PLAYER", Cell(x, map), true, walking);
    private static int? TallAt(MapPosition p) => p.X is >= 1 and <= 5 ? 2 : 0;

    [Theory]
    [InlineData("MAP_ROUTE101")]
    [InlineData("MAP_ROUTE102")]
    [InlineData("MAP_ROUTE103")]
    public void SourceTallGrassFiveFramesUseTenLogicalTicksAndDoNotDependOnRenderRate(string map)
    {
        var clock = new GrassFieldEffect001();
        Assert.Empty(clock.Sample(0, [Player(0, map: map)], TallAt));
        int[] frames = [1, 2, 3, 4, 0]; // independently transcribed sAnim_TallGrass
        for (int elapsed = 0; elapsed < 50; elapsed++)
        {
            var pose = Assert.Single(clock.Sample(1 + elapsed, [Player(1, map: map)], TallAt));
            Assert.Equal(frames[elapsed / 10], pose.Frame);
            Assert.Equal(elapsed / 10, pose.AnimationCommand);
            Assert.False(pose.AnimationEnded);
            Assert.Equal(pose, Assert.Single(clock.Sample(1 + elapsed, [Player(1, map: map)], TallAt)));
        }
        var ended = Assert.Single(clock.Sample(51, [Player(1, false, map)], TallAt));
        Assert.True(ended.AnimationEnded); Assert.Equal(0, ended.Frame);
    }

    [Fact]
    public void SourceSpawnSkipsAgitationAndPatchPersistsAtTheActorsFeet()
    {
        var clock = new GrassFieldEffect001();
        var initial = Assert.Single(clock.Sample(0, [Player(1, false)], TallAt));
        Assert.Equal(0, initial.Frame); Assert.Equal(4, initial.AnimationCommand);
        Assert.False(initial.AnimationEnded);
        var later = Assert.Single(clock.Sample(100, [Player(1, false)], TallAt));
        Assert.True(later.AnimationEnded); Assert.Equal(initial.Id, later.Id);
    }

    [Fact]
    public void LeavingCurrentAndPreviousCellsWaitsUntilAnimationEnds()
    {
        var clock = new GrassFieldEffect001();
        clock.Sample(0, [Player(0)], TallAt);
        clock.Sample(1, [Player(1)], TallAt);
        clock.Sample(17, [Player(2)], TallAt);
        var third = clock.Sample(33, [Player(3)], TallAt);
        Assert.Equal(3, third.Count); Assert.Contains(third, p => p.Position.X == 1 && p.Frame == 4);
        var fourth = clock.Sample(51, [Player(3, false)], TallAt);
        Assert.DoesNotContain(fourth, p => p.Position.X == 1);
        Assert.Contains(fourth, p => p.Position.X == 2); // still previous cell
        Assert.Contains(fourth, p => p.Position.X == 3);
        clock.Sample(68, [Player(9)], TallAt);
        clock.Sample(84, [Player(10)], TallAt);
        Assert.Empty(clock.Sample(100, [Player(10, false)], TallAt));
    }

    [Fact]
    public void LongGrassUsesItsIndependentSourceSequence()
    {
        var clock = new GrassFieldEffect001();
        int? Terrain(MapPosition p) => p.X == 1 ? 3 : 0;
        clock.Sample(0, [Player(0)], Terrain);
        int[] expected = [1, 1, 1, 2, 2, 2, 0, 0, 0, 0, 3, 3, 3, 3, 0, 0, 0, 0, 3, 3, 3, 3, 0, 0, 0, 0];
        for (int i = 0; i < expected.Length; i++)
        {
            var pose = Assert.Single(clock.Sample(i + 1, [Player(1)], Terrain));
            Assert.Equal(SourceGrassKind001.Long, pose.Kind); Assert.Equal(expected[i], pose.Frame);
        }
        Assert.True(Assert.Single(clock.Sample(27, [Player(1, false)], Terrain)).AnimationEnded);
    }

    [Fact]
    public void HiddenOrRemovedOwnersAndChangedTerrainRemoveEffectsWithoutEncounters()
    {
        var clock = new GrassFieldEffect001();
        var samples = new[] { Player(1, false), new GrassActorSample001("MAP_ROUTE101:LOCALID_1", Cell(2)) };
        Assert.Equal(2, clock.Sample(0, samples, TallAt).Count);
        Assert.Single(clock.Sample(1, [Player(1, false)], TallAt));
        Assert.Empty(clock.Sample(2, [Player(1, false) with { Visible = false }], TallAt));
        Assert.Single(clock.Sample(3, [Player(1, false)], TallAt));
        Assert.Empty(clock.Sample(4, [Player(1, false)], _ => 0));
    }

    [Fact]
    public void NoGrassForWallWaterIndoorUnknownOrLongGrassSouthEdge()
    {
        foreach (int behavior in new[] { -1, 0, 1, 4, 7, 9, 0x10, 0xFF, 256 })
            Assert.Null(GrassFieldEffect001.Kind(behavior));
        Assert.Equal(SourceGrassKind001.Tall, GrassFieldEffect001.Kind(0xC9));
        var clock = new GrassFieldEffect001();
        Assert.Empty(clock.Sample(0, [Player(1)], _ => null));
        Assert.Throws<ArgumentException>(() => clock.Sample(1, [Player(1), Player(2)], TallAt));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Sample(-1, [], TallAt));
    }

    [Fact]
    public void RewindAndMapChangeDoNotKeepStaleActorEffects()
    {
        var clock = new GrassFieldEffect001();
        var before = Assert.Single(clock.Sample(20, [Player(1)], TallAt));
        var rewind = Assert.Single(clock.Sample(0, [Player(1)], TallAt));
        Assert.NotEqual(before.Id, rewind.Id); Assert.Equal(0, rewind.Frame);
        Assert.Empty(clock.Sample(1, [], TallAt));
        Assert.Empty(clock.Sample(2, [Player(0, false, "MAP_OLDALE_TOWN")], TallAt));
    }
}

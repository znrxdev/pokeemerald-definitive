using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class WorldDataTests
{
    [Fact]
    public void WorldEmbedsOnlyTheReviewedRuleSets()
    {
        string[] expected =
        [
            "Emerald.World.Data.movement-rules.json",
            "Emerald.World.Data.scene-rules.json",
            "Emerald.World.Data.surf-rules.json"
        ];
        var names = typeof(WorldState).Assembly.GetManifestResourceNames();
        Assert.Equal(expected, names.Where(name => name.EndsWith(".json", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal));
    }

    [Fact]
    public void WorldReadersResolveTheirOwnRules()
    {
        Assert.Equal(16, SourceMovementRules.NormalJumpTicks);
        Assert.Equal(-10, SourceMovementRules.NormalJumpOffsetY(8));
        Assert.Equal(0, SourceMovementRules.NormalJumpOffsetY(16));
        Assert.Equal(60, SourceSceneRules.ExclamationTicks);
        Assert.Equal(4, SourceSceneRules.FacingValue(Facing.Right));
        Assert.Equal("FLAG_BADGE05_GET", SourceSurfRules.Badge);
        Assert.True(SourceSurfRules.IsOrdinaryWater(16));
        Assert.True(SourceSurfRules.IsSurfable(19));
        Assert.False(SourceSurfRules.IsOrdinaryWater(19));
    }
}

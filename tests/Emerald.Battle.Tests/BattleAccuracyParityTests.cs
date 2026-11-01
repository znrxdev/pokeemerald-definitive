using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class BattleAccuracyParityTests
{
    [Fact]
    public void MatchesReferenceWeightedAccuracyVector()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "battle-accuracy-vectors.jsonl");
        using var doc = JsonDocument.Parse(File.ReadLines(path).Single());
        var root = doc.RootElement;
        var rng = new Sfc32Random(root.GetProperty("seed").GetUInt32());
        var result = AccuracyCalculator.Roll(MoveCatalog.Get(MoveId.WaterGun), ref rng);
        Assert.Equal(root.GetProperty("effective").GetByte(), result.EffectiveAccuracy);
        Assert.Equal(root.GetProperty("roll").GetByte(), result.Roll);
        Assert.Equal(root.GetProperty("hit").GetBoolean(), result.Hit);
        Assert.Equal(root.GetProperty("state").EnumerateArray().Select(x => x.GetUInt32()), new[] { result.RandomState.A, result.RandomState.B, result.RandomState.C, result.RandomState.Counter });
    }
}

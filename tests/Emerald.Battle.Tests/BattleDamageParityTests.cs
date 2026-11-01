using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class BattleDamageParityTests
{
    [Fact(Skip="Legacy harness encodes critical x2; original configured GEN9 uses x1.5. Retained for audit; replaced by source contract 042 cases.")]
    public void MatchesIndependentCReferenceVectors()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "battle-damage-vectors.jsonl");
        Assert.True(File.Exists(path));
        foreach (var line in File.ReadLines(path))
        {
            using var doc = JsonDocument.Parse(line); var root = doc.RootElement;
            var move = root.GetProperty("name").GetString()!.StartsWith("waterfall") ? MoveId.Waterfall : root.GetProperty("name").GetString()!.StartsWith("watergun") ? MoveId.WaterGun : root.GetProperty("name").GetString()!.StartsWith("tackle") ? MoveId.Tackle : MoveId.ShadowBall;
            var actual = DamageCalculator.CalculateRaw(root.GetProperty("level").GetUInt16(), root.GetProperty("attack").GetUInt16(), root.GetProperty("defense").GetUInt16(), MoveCatalog.Get(move), root.GetProperty("critical").GetInt32() != 0, root.GetProperty("stab").GetInt32() != 0, root.GetProperty("type").GetInt32() switch { 0 => 0.0, 1 => 0.5, 2 => 2.0, _ => 1.0 }, new Sfc32Random(root.GetProperty("seed").GetUInt32()));
            Assert.Equal(root.GetProperty("damage").GetUInt32(), actual.Damage);
            Assert.Equal(root.GetProperty("roll").GetByte(), actual.RollPercent);
            var expectedState = root.GetProperty("state").EnumerateArray().Select(x => x.GetUInt32()).ToArray();
            Assert.Equal(expectedState, new[] { actual.RandomState.A, actual.RandomState.B, actual.RandomState.C, actual.RandomState.Counter });
        }
    }
}

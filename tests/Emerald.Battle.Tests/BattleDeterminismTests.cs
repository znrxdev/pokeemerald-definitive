using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class BattleDeterminismTests
{
    // Captured from the Release assembly at 7cbfcfe85. Include tuple fields so the
    // turn's internal SFC32 checkpoint and the caller's final stream are both tested.
    [Theory]
    [InlineData(MoveId.Tackle, "8222A0913ACD6D7833D55A9CE59D04B49DA217D31D3F409B0104E5456C66AEFA")]
    [InlineData(MoveId.MudSlap, "9F06A81FFC94CD6A51DDFC4B1515FE1275A8762CFCE49F01AEEBA516FCA12B26")]
    [InlineData(MoveId.Waterfall, "E2C6D1E08E28C5C2EC426EE6D4B4FC3B81696E26E44B85777B6EEF283FB6C554")]
    [InlineData(MoveId.Ember, "F54E115D7B36E8A894BB21925A9179BA41D0D8F6B72A75E1C3297854AFD11156")]
    [InlineData(MoveId.QuickAttack, "21E74D2F75F123C9E7459A3BEA02736B9E25EB8D516F605FD4D2A0E2894F3FD1")]
    [InlineData(MoveId.Growl, "A53692C86F907B8F3C363BDD68DADFCC1921999D6F4C69C4353DD8439E1C0F82")]
    public void EqualSpeedTurnsKeepThePublishedTrace(MoveId move, string expected)
    {
        var options = new JsonSerializerOptions { IncludeFields = true };
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (uint seed in Enumerable.Range(0, 64).Select(index => (uint)index).Append(0xCAFEBABEu).Append(uint.MaxValue))
        {
            var random = new Sfc32Random(seed);
            var initial = random.Capture();
            var state = new BattleState(Participant(), Participant(), [move], [MoveId.Tackle]);
            var turn = state.ResolveTurn(move, ref random, MoveId.Tackle);
            var trace = new { seed, move, initial, turn, after = random.Capture(), state.PlayerPp, state.OpponentPp };
            digest.AppendData(JsonSerializer.SerializeToUtf8Bytes(trace, options));
        }
        Assert.Equal(expected, Convert.ToHexString(digest.GetHashAndReset()));
    }

    private static PersistentPokemon Participant() =>
        new(SpeciesId.Treecko, 35, ExperienceTables.MediumSlow(35), NatureId.Hardy,
            IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 1);

    [Fact]
    public void BattleCatalogsAreEmbeddedUnderTheirLogicalNames()
    {
        var assembly = typeof(BattleState).Assembly;
        var names = assembly.GetManifestResourceNames().Where(name => name.EndsWith(".json", StringComparison.Ordinal)).ToArray();
        Assert.Equal(45, names.Length);
        foreach (var name in names)
        {
            Assert.StartsWith("Emerald.Battle.Data.", name);
            Assert.DoesNotMatch(@"-\d{3}[a-z]?\.json$", name);
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var document = JsonDocument.Parse(stream);
            Assert.NotEqual(JsonValueKind.Null, document.RootElement.ValueKind);
        }
    }
}

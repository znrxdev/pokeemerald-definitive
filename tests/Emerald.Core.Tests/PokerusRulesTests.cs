using Emerald.Core;

namespace Emerald.Core.Tests;

public sealed class PokerusRulesTests
{
    private static PartyPokemon Member(uint id, byte? value) =>
        new PartyPokemon(id, new(SpeciesId.Mudkip, 5, 125, NatureId.Hardy, default, default, 67),
            1, [new(33, 35, 35)], default) { Pokerus = value };

    [Fact]
    public void EveryPackedByteKeepsItsDaysStrainAndEffortBehavior()
    {
        Assert.False(PokerusRules.IsContagious(null));
        Assert.Equal(1, PokerusRules.ExplicitEffortMultiplier(null));
        for (int raw = 0; raw <= byte.MaxValue; raw++)
        {
            var value = (byte)raw;
            int days = raw & 15;
            Assert.Equal(days > 0, PokerusRules.IsContagious(value));
            Assert.Equal(raw == 0 ? 1 : 2, PokerusRules.ExplicitEffortMultiplier(value));
            Assert.Equal(value, PokerusRules.AdvanceDays(value, 0));
            Assert.Equal((byte)(days > 1 ? raw - 1 : raw == 1 ? 16 : raw & 240),
                PokerusRules.AdvanceDays(value, 1));
            Assert.Equal((byte)(raw is > 0 and < 16 ? 16 : raw & 240), PokerusRules.AdvanceDays(value, 15));
        }
    }

    [Fact]
    public void InfectionAndSpreadConsumeFourOrderedStreamSamples()
    {
        var party = new PartyState([Member(1, 0), Member(2, 0), Member(3, 0)]);
        var rng = new Sfc32Random(1);
        rng.Restore(new Sfc32State(0, 0, 0, 1, 1));
        var result = PostBattlePokerus.CompleteNormalBattle(party, ref rng);
        Assert.Equal(new[] { "RNG_POKERUS_INFECTION", "RNG_POKERUS_PARTY_MEMBER",
            "RNG_POKERUS_STRAIN_DISTRIBUTION", "RNG_POKERUS_SPREAD" }, result.Draws.Select(d => d.Tag));
        Assert.Equal(new ushort[] { 0, 0, 0, 288 }, result.Draws.Select(d => d.Sample));
        Assert.Equal(5u, rng.Capture().Counter);
        Assert.Equal(new[] { 0, 1 }, result.ChangedSlots);
        Assert.Equal(new byte?[] { 0x12, 0x12, 0 }, party.Slots.Take(3).Select(m => m!.Pokerus));
    }

    [Theory]
    [InlineData(21845, 0x31)]
    [InlineData(21846, 0)]
    public void ExistingInfectionSkipsTheFirstThreeDraws(int sample, int expected)
    {
        var party = new PartyState([Member(1, 0x31), Member(2, 0)]);
        var rng = new Sfc32Random(1);
        rng.Restore(new Sfc32State((uint)sample << 16, 0, 0, 1, 1));
        var result = PostBattlePokerus.CompleteNormalBattle(party, ref rng);
        Assert.Equal("RNG_POKERUS_SPREAD", Assert.Single(result.Draws).Tag);
        Assert.Equal((byte?)expected, party.Slots[1]!.Pokerus);
    }

    [Fact]
    public void UnknownLegacyByteRejectsTheCallbackBeforeDrawing()
    {
        var party = new PartyState([Member(1, null)]);
        var rng = new Sfc32Random(1);
        var before = rng.Capture();
        Assert.Throws<NotSupportedException>(() => PostBattlePokerus.CompleteNormalBattle(party, ref rng));
        Assert.Equal(before, rng.Capture());
        Assert.Null(party.Slots[0]!.Pokerus);
    }
}

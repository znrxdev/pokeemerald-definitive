using System.Text.Json;
using Emerald.Core;

namespace Emerald.Core.Tests;

public sealed class PartyValidationTests
{
    [Fact]
    public void PartyMemberRejectsInvalidHpAndLevels()
    {
        var pokemon = new PersistentPokemon(SpeciesId.Mudkip, 5, 125, NatureId.Hardy, default, default, 67);
        var member = new PartyPokemon(42, pokemon, pokemon.CalculateStats().Hp, [new(33, 35, 35)], default);
        Assert.Equal(SpeciesId.Mudkip, member.Validate().Pokemon.Species);
        Assert.Throws<ArgumentOutOfRangeException>(() => (member with { Pokemon = pokemon with { Level = 0 } }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (member with { CurrentHp = (ushort)(member.MaxHp + 1) }).Validate());
    }

    [Fact]
    public void OriginKeepsTheLegacyWireNameAndOriginalTrainer()
    {
        var origin = new PokemonOrigin("HOENN", 1, 5, 16, 3, 1, 70, 0, 0, false, false);
        var partner = new PartyPokemon(42, new(SpeciesId.Mudkip, 5, 125, NatureId.Hardy, default, default, 67),
            1, [new(33, 35, 35)], default) { OriginalTrainerId = 11, Origin005 = origin };
        var json = JsonSerializer.Serialize(partner);
        using var document = JsonDocument.Parse(json);
        Assert.Equal(5, document.RootElement.GetProperty("Origin005").GetProperty("MetLevel").GetInt32());
        var restored = JsonSerializer.Deserialize<PartyPokemon>(json)!.Validate();
        Assert.Equal(origin, restored.Origin005);
        Assert.Equal(partner.OriginalTrainerId, restored.OriginalTrainerId);
        Assert.Equal(partner.Personality, restored.Personality);
    }
}

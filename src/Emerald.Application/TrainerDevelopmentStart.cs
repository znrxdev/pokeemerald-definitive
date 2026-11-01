using System.Text.Json;
using System.Text.Json.Serialization;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

/// <summary>Explicit diagnostic start for the actual world host. Not a save format,
/// new-game implementation, native trainer seed derivation or autonomous play.</summary>
public sealed record TrainerDevelopmentStart(int Schema, string Scope, string Map, ushort X, ushort Y, Facing Facing,
    uint WorldSeed, uint TrainerLocalSeed, string TrainerSymbol, uint Personality, SpeciesId Species, byte Level,
    ushort AbilityId, MoveId[] Moves, ushort? CurrentHp)
{
    public const string RequiredScope = "DIRECTED_START_NOT_GAME_SAVE_OR_NATIVE_IDENTITY";
    public static TrainerDevelopmentStart Read(string json)
    {
        var options = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };
        var value = JsonSerializer.Deserialize<TrainerDevelopmentStart>(json, options) ?? throw new InvalidDataException("Missing development start.");
        if (value.Schema != 1 || value.Scope != RequiredScope || string.IsNullOrWhiteSpace(value.Map)
            || value.Moves is null || value.Moves.Length is < 1 or > 4 || value.Level is < 1 or > 100)
            throw new InvalidDataException("Unreviewed development start scope or party.");
        _ = SourceTrainerRewards098.GetNormalSingle(value.TrainerSymbol);
        return value;
    }
    public ApplicationGameState CreateState()
    {
        var facts = SpeciesCatalog.Get(Species);
        var mon = new PersistentPokemon(Species, Level, ExperienceTables.For(facts.GrowthRate, Level), NatureId.Hardy,
            IndividualValues.Max, new(), AbilityId);
        var party = new PartyState([PartyPokemon.Create(Personality, mon,
            Moves.Select(m => new MoveState((int)m, MoveCatalog.Get(m).Pp, MoveCatalog.Get(m).Pp)), currentHp: CurrentHp)]);
        party.SelectActive(0);
        return new(party, new Sfc32Random(WorldSeed).Capture());
    }
    public TrainerCampaignConfiguration098 Configuration() => new(symbol => symbol == TrainerSymbol
        ? new Sfc32Random(TrainerLocalSeed).Capture()
        : throw new NotSupportedException("No explicitly supplied local team state for " + symbol));
}

using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record GameSaveStateV15Evolution(JsonElement BaseSave,
    [property: System.Text.Json.Serialization.JsonPropertyName("abilitySlots105")] SavedAbilitySlot[] AbilitySlots);
internal sealed record GameSaveV15Evolution(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV15Evolution State, string IntegritySha256);

/// <summary>Preserves explicit ability slots across species changes and legacy domain envelopes.</summary>
internal static class CampaignEvolutionCodec
{
    internal const string Compatibility = "canonical-domain-v15-explicit-ability-slots-v1";

    internal static LegacySaveParts Decode(byte[] bytes, JsonElement root)
    {
        if (bytes.Length > GameSaveJson.MaximumBytes)
            throw new InvalidDataException("Save exceeds the supported size limit.");
        GameSaveJson.RejectDuplicates(root);
        GameSaveJson.Shape(root, "format schemaVersion compatibility state integritySha256");
        if (root.GetProperty("format").GetString() != GameSaveJson.Format ||
            root.GetProperty("schemaVersion").GetInt32() != 15 ||
            root.GetProperty("compatibility").GetString() != Compatibility)
            throw new InvalidDataException("Incompatible V15 ability-slot envelope.");
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "baseSave abilitySlots105");
        ValidateBase(state.GetProperty("baseSave"));
        var slots = state.GetProperty("abilitySlots105");
        if (slots.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Missing explicit ability-slot records.");
        foreach (var row in slots.EnumerateArray()) GameSaveJson.Shape(row, "personality slot");
        var envelope = JsonSerializer.Deserialize<GameSaveV15Evolution>(bytes, GameSaveJson.Options);
        if (envelope?.State is not { } payload || envelope.IntegritySha256 != GameSaveJson.Digest(payload))
            throw new InvalidDataException("Missing or invalid V15 ability-slot payload.");
        var decoded = LegacySaveReader.Decode(
            JsonSerializer.SerializeToUtf8Bytes(payload.BaseSave, GameSaveJson.Options));
        ValidateRows(decoded, payload.AbilitySlots);
        return decoded with { SchemaVersion = 15, AbilitySlots = payload.AbilitySlots };
    }

    internal static void ValidateBase(JsonElement baseSave)
    {
        GameSaveJson.Shape(baseSave, "format schemaVersion compatibility state integritySha256");
        if (baseSave.GetProperty("schemaVersion").GetInt32() is < 1 or > 14)
            throw new InvalidDataException("V15 requires one V1–V14 base; recursive ability-slot envelopes are invalid.");
    }

    internal static Dictionary<uint, PersistentPokemon> ValidateRows(LegacySaveParts decoded,
        IReadOnlyList<SavedAbilitySlot> rows)
    {
        var members = SavedOwnedMembers(decoded);
        var pokemon = members.ToDictionary(pair => pair.Key, pair => pair.Value.Pokemon);
        SavedAbilitySlots.ValidateRows(rows, pokemon);
        return pokemon;
    }

    internal static Dictionary<uint, PartyPokemon> SavedOwnedMembers(LegacySaveParts decoded)
    {
        if (decoded.Domain.Party is not { Length: PartyState.MaxPartySize })
            throw new InvalidDataException("Ability slots require a valid saved party.");
        var party = decoded.Domain.Party.OfType<SavedPokemon>();
        var boxed = decoded.Services?.BoxPokemon;
        if (decoded.Services is not null && (boxed is null ||
            boxed.Length > PokemonStorageRules.BoxCount * PokemonStorageRules.BoxSize ||
            boxed.Any(entry => entry?.Pokemon is null) ||
            boxed.Select(entry => (entry.Box, entry.Position)).Distinct().Count() != boxed.Length ||
            boxed.Any(entry => entry.Box < 0 || entry.Box >= PokemonStorageRules.BoxCount ||
                entry.Position < 0 || entry.Position >= PokemonStorageRules.BoxSize)))
            throw new InvalidDataException("Ability slots require valid saved PC slots.");
        var members = party.Concat(boxed?.Select(entry => entry.Pokemon) ?? Enumerable.Empty<SavedPokemon>()).ToArray();
        if (members.Select(member => member.Personality).Distinct().Count() != members.Length)
            throw new InvalidDataException("Duplicate Pokémon identity across the saved Party and PC.");
        foreach (var member in members) GameSaveValidation.ValidatePokemon(member);
        var pokemon = members.ToDictionary(member => member.Personality, member => TraversalSession.FromSaved(member)!);
        if (decoded.AbilitySlots is { } explicitSlots)
        {
            var ids = new HashSet<uint>();
            foreach (var row in explicitSlots)
            {
                if (!ids.Add(row.Personality) || !pokemon.TryGetValue(row.Personality, out var member))
                    throw new InvalidDataException("Invalid exact ability identity in the base save.");
                pokemon[row.Personality] = (member with { AbilitySlot105 = row.Slot }).Validate();
            }
        }
        return pokemon;
    }
}

using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record SavedAbilitySlot105(uint Personality, byte Slot);
internal sealed record GameSaveStateV15Evolution(JsonElement BaseSave, SavedAbilitySlot105[] AbilitySlots105);
internal sealed record GameSaveV15Evolution(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV15Evolution State, string IntegritySha256);

/// <summary>Preserves explicit ability slots across species changes and legacy domain envelopes.</summary>
internal static class CampaignEvolutionCodec105
{
    internal const string Compatibility = "canonical-domain-v15-explicit-ability-slots-v1";

    internal static IReadOnlyList<SavedAbilitySlot105> Capture(TraversalSession session)
    {
        var members = OwnedMembers(session).ToArray();
        if (members.Select(member => member.Personality).Distinct().Count() != members.Length)
            throw new InvalidDataException("An ability slot requires one owned Pokémon identity across Party and PC.");
        foreach (var member in members) member.Validate();
        return Array.AsReadOnly(members.Where(member => member.AbilitySlot105.HasValue)
            .OrderBy(member => member.Personality)
            .Select(member => new SavedAbilitySlot105(member.Personality, member.AbilitySlot105!.Value)).ToArray());
    }

    internal static byte[] Encode(byte[] baseSave, TraversalSession session)
    {
        using var document = JsonDocument.Parse(baseSave, new() { MaxDepth = GameSaveJson.Options.MaxDepth });
        ValidateBase(document.RootElement);
        var decoded = GameSaveIdentityCodec001.Decode(baseSave);
        var rows = Capture(session).ToArray();
        var savedMembers = ValidateRows(decoded, rows);
        foreach (var member in OwnedMembers(session).Where(member => member.AbilitySlot105.HasValue))
            if (savedMembers[member.Personality].Species != member.Pokemon.Species ||
                savedMembers[member.Personality].AbilityId != member.Pokemon.AbilityId)
                throw new InvalidDataException("The base save and explicit ability slots describe different Pokémon.");
        var state = new GameSaveStateV15Evolution(document.RootElement.Clone(), rows);
        var encoded = JsonSerializer.SerializeToUtf8Bytes(new GameSaveV15Evolution(GameSaveJson.Format, 15,
            Compatibility, state, Digest(state)), GameSaveJson.Options);
        if (encoded.Length > GameSaveJson.MaximumBytes)
            throw new InvalidDataException("Save exceeds the supported size limit.");
        return encoded;
    }

    internal static DecodedGameSave001 Decode(byte[] bytes, JsonElement root)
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
        if (envelope?.State is not { } payload || envelope.IntegritySha256 != Digest(payload))
            throw new InvalidDataException("Missing or invalid V15 ability-slot payload.");
        var decoded = GameSaveIdentityCodec001.Decode(
            JsonSerializer.SerializeToUtf8Bytes(payload.BaseSave, GameSaveJson.Options));
        ValidateRows(decoded, payload.AbilitySlots105);
        return decoded with { SchemaVersion = 15, AbilitySlots105 = payload.AbilitySlots105 };
    }

    /// <summary>Apply after the existing Party, PC and origin owners have been restored.</summary>
    internal static void Restore(TraversalSession session, IReadOnlyList<SavedAbilitySlot105> rows)
    {
        var party = session.Party.Slots.Select((member, slot) => (Member: member, Slot: slot))
            .Where(entry => entry.Member is not null).ToArray();
        var storage = session.GameState.CampaignServices005?.Storage;
        var checkpoint = storage?.Snapshot();
        var members = party.Select(entry => entry.Member!).Concat(
            checkpoint?.Members.Select(entry => entry.Member) ?? Enumerable.Empty<PartyPokemon>()).ToArray();
        if (members.Select(member => member.Personality).Distinct().Count() != members.Length)
            throw new InvalidDataException("An ability slot requires one restored identity across Party and PC.");
        var slots = ValidateRows(rows, members.ToDictionary(member => member.Personality, member => member.Pokemon));
        foreach (var member in members)
        {
            member.Validate();
            if (member.AbilitySlot105 is { } known &&
                (!slots.TryGetValue(member.Personality, out var restored) || restored != known))
                throw new InvalidDataException("Restoring ability slots cannot erase or replace existing explicit knowledge.");
        }
        var replacements = party.Where(entry => slots.ContainsKey(entry.Member!.Personality))
            .Select(entry => (entry.Slot, Member: (entry.Member! with
                { AbilitySlot105 = slots[entry.Member!.Personality] }).Validate())).ToArray();
        PokemonStorageSnapshot067? restoredBox = checkpoint is null ? null : checkpoint with
        {
            Members = checkpoint.Members.Select(entry => slots.TryGetValue(entry.Member.Personality, out var slot)
                ? entry with { Member = (entry.Member with { AbilitySlot105 = slot }).Validate() } : entry).ToArray()
        };
        // Preflight the whole plan before updating the shared owners. Party IDs
        // and positions are identical, and SetSlot receives validated members.
        if (restoredBox is not null) storage!.RestoreInPlace006(restoredBox);
        foreach (var replacement in replacements) session.Party.SetSlot(replacement.Slot, replacement.Member);
    }

    private static void ValidateBase(JsonElement baseSave)
    {
        GameSaveJson.Shape(baseSave, "format schemaVersion compatibility state integritySha256");
        if (baseSave.GetProperty("schemaVersion").GetInt32() is < 1 or > 14)
            throw new InvalidDataException("V15 requires one V1–V14 base; recursive ability-slot envelopes are invalid.");
    }

    internal static IEnumerable<PartyPokemon> OwnedMembers(TraversalSession session) =>
        session.Party.Slots.OfType<PartyPokemon>().Concat(
            session.GameState.CampaignServices005?.Storage.Snapshot().Members.Select(stored => stored.Member)
                ?? Enumerable.Empty<PartyPokemon>());

    private static Dictionary<uint, PersistentPokemon> ValidateRows(DecodedGameSave001 decoded,
        IReadOnlyList<SavedAbilitySlot105> rows)
    {
        var members = SavedOwnedMembers105(decoded);
        var pokemon = members.ToDictionary(pair => pair.Key, pair => pair.Value.Pokemon);
        ValidateRows(rows, pokemon);
        return pokemon;
    }

    internal static Dictionary<uint, PartyPokemon> SavedOwnedMembers105(DecodedGameSave001 decoded)
    {
        if (decoded.Domain.Party is not { Length: PartyState.MaxPartySize })
            throw new InvalidDataException("Ability slots require a valid saved party.");
        var party = decoded.Domain.Party.OfType<SavedPokemonV1>();
        var boxed = decoded.Services?.BoxPokemon;
        if (decoded.Services is not null && (boxed is null ||
            boxed.Length > SourceStorageRules067.BoxCount * SourceStorageRules067.BoxSize ||
            boxed.Any(entry => entry?.Pokemon is null) ||
            boxed.Select(entry => (entry.Box, entry.Position)).Distinct().Count() != boxed.Length ||
            boxed.Any(entry => entry.Box < 0 || entry.Box >= SourceStorageRules067.BoxCount ||
                entry.Position < 0 || entry.Position >= SourceStorageRules067.BoxSize)))
            throw new InvalidDataException("Ability slots require valid saved PC slots.");
        var members = party.Concat(boxed?.Select(entry => entry.Pokemon) ?? Enumerable.Empty<SavedPokemonV1>()).ToArray();
        if (members.Select(member => member.Personality).Distinct().Count() != members.Length)
            throw new InvalidDataException("Duplicate Pokémon identity across the saved Party and PC.");
        foreach (var member in members) GameSaveValidation.ValidatePokemon(member);
        var pokemon = members.ToDictionary(member => member.Personality, member => TraversalSession.FromSaved(member)!);
        if (decoded.AbilitySlots105 is { } explicitSlots)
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

    private static Dictionary<uint, byte> ValidateRows(IReadOnlyList<SavedAbilitySlot105> rows,
        IReadOnlyDictionary<uint, PersistentPokemon> members)
    {
        if (rows is null || rows.Count == 0 || rows.Count > members.Count)
            throw new InvalidDataException("V15 requires explicit ability-slot records for existing Pokémon.");
        var slots = new Dictionary<uint, byte>();
        foreach (var row in rows)
            if (row is null || !slots.TryAdd(row.Personality, row.Slot) ||
                !members.TryGetValue(row.Personality, out var pokemon) ||
                !SourceEvolutionRules105.ValidateAbilitySlot(pokemon.Species, pokemon.AbilityId, row.Slot))
                throw new InvalidDataException("Invalid, missing or duplicate Pokémon identity/ability-slot record.");
        return slots;
    }

    private static string Digest(GameSaveStateV15Evolution state) => Convert.ToHexString(
        SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state, GameSaveJson.Options)));
}

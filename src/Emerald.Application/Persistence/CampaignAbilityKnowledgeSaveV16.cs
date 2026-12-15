using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record SavedAbilityKnowledge(uint Personality, byte Mask);
internal sealed record GameSaveStateV16AbilityKnowledge(JsonElement BaseSave,
    [property: System.Text.Json.Serialization.JsonPropertyName("abilityKnowledge107")] SavedAbilityKnowledge[] AbilityKnowledge);
internal sealed record GameSaveV16AbilityKnowledge(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV16AbilityKnowledge State, string IntegritySha256);

/// <summary>Prospective ability possibility sets over the unchanged V1–V15 contracts.</summary>
internal static class CampaignAbilityKnowledgeCodec
{
    internal const string Compatibility = "canonical-domain-v16-ability-knowledge-v1";

    internal static IReadOnlyList<SavedAbilityKnowledge> Capture(TraversalSession session) =>
        Array.AsReadOnly(Capture(session.GameState.CaptureOwnedMembers()));

    private static SavedAbilityKnowledge[] Capture(PartyPokemon[] members) =>
        members.Where(member => member.AbilitySlotMask107.HasValue)
            .OrderBy(member => member.Personality)
            .Select(member => new SavedAbilityKnowledge(member.Personality, member.AbilitySlotMask107!.Value)).ToArray();

    internal static byte[] Encode(byte[] baseSave, TraversalSession session) =>
        Encode(baseSave, session.GameState.CaptureOwnedMembers());

    internal static byte[] Encode(byte[] baseSave, PartyPokemon[] owned)
    {
        using var document = JsonDocument.Parse(baseSave, new() { MaxDepth = GameSaveJson.Options.MaxDepth });
        ValidateBase(document.RootElement);
        var decoded = GameSaveIdentityCodec.Decode(baseSave);
        var rows = Capture(owned);
        var members = CampaignEvolutionCodec.SavedOwnedMembers(decoded);
        ValidateRows(rows, members);
        foreach (var member in owned.Where(member => member.AbilitySlotMask107.HasValue))
        {
            var saved = members[member.Personality];
            if (saved.Pokemon.Species != member.Pokemon.Species || saved.Pokemon.AbilityId != member.Pokemon.AbilityId ||
                saved.AbilitySlot105 != member.AbilitySlot105)
                throw new InvalidDataException("The base save and ability knowledge describe different current identities.");
        }
        var state = new GameSaveStateV16AbilityKnowledge(document.RootElement.Clone(), rows);
        var result = JsonSerializer.SerializeToUtf8Bytes(new GameSaveV16AbilityKnowledge(GameSaveJson.Format, 16,
            Compatibility, state, GameSaveJson.Digest(state)), GameSaveJson.Options);
        if (result.Length > GameSaveJson.MaximumBytes) throw new InvalidDataException("Save exceeds the supported size limit.");
        return result;
    }

    internal static DecodedGameSave Decode(byte[] bytes, JsonElement root)
    {
        if (bytes.Length > GameSaveJson.MaximumBytes) throw new InvalidDataException("Save exceeds the supported size limit.");
        GameSaveJson.Shape(root, "format schemaVersion compatibility state integritySha256");
        if (root.GetProperty("format").GetString() != GameSaveJson.Format ||
            root.GetProperty("schemaVersion").GetInt32() != 16 ||
            root.GetProperty("compatibility").GetString() != Compatibility)
            throw new InvalidDataException("Unsupported ability-knowledge save.");
        var state = root.GetProperty("state");
        GameSaveJson.Shape(state, "baseSave abilityKnowledge107");
        ValidateBase(state.GetProperty("baseSave"));
        var rows = state.GetProperty("abilityKnowledge107");
        if (rows.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Missing ability knowledge rows.");
        foreach (var row in rows.EnumerateArray()) GameSaveJson.Shape(row, "personality mask");
        var envelope = JsonSerializer.Deserialize<GameSaveV16AbilityKnowledge>(bytes, GameSaveJson.Options);
        if (envelope?.State is not { } payload || envelope.IntegritySha256 != GameSaveJson.Digest(payload))
            throw new InvalidDataException("Missing or invalid ability-knowledge integrity.");
        var decoded = GameSaveIdentityCodec.Decode(JsonSerializer.SerializeToUtf8Bytes(payload.BaseSave, GameSaveJson.Options));
        ValidateRows(payload.AbilityKnowledge, CampaignEvolutionCodec.SavedOwnedMembers(decoded));
        return decoded with { SchemaVersion = 16, AbilityKnowledge = payload.AbilityKnowledge };
    }

    internal static void Restore(TraversalSession session, IReadOnlyList<SavedAbilityKnowledge> rows)
    {
        var party = session.Party.Slots.Select((member, slot) => (Member: member, Slot: slot))
            .Where(entry => entry.Member is not null).ToArray();
        var storage = session.GameState.CampaignServices?.Storage;
        var snapshot = storage?.Snapshot();
        var owned = session.GameState.CaptureOwnedMembers();
        var masks = ValidateRows(rows, owned.ToDictionary(member => member.Personality));
        foreach (var member in owned.Where(member => member.AbilitySlotMask107.HasValue && masks.ContainsKey(member.Personality)))
        {
            int compatible = EvolutionRules.CompatibleAbilitySlots(member.Pokemon.Species, member.Pokemon.AbilityId);
            int exact = member.AbilitySlot105 is { } slot ? 1 << slot : 7;
            int oldSet = member.AbilitySlotMask107!.Value & compatible & exact;
            int restored = masks[member.Personality] & compatible & exact;
            if (restored == 0 || (restored & oldSet) != restored)
                throw new InvalidDataException("Restoring ability knowledge cannot widen already known possibilities.");
        }
        var replacements = party.Where(entry => masks.ContainsKey(entry.Member!.Personality))
            .Select(entry => (entry.Slot, Member: (entry.Member! with
                { AbilitySlotMask107 = masks[entry.Member!.Personality] }).Validate())).ToArray();
        PokemonStorageSnapshot? restoredBox = snapshot is null ? null : snapshot with
        {
            Members = snapshot.Members.Select(entry => masks.TryGetValue(entry.Member.Personality, out var mask)
                ? entry with { Member = (entry.Member with { AbilitySlotMask107 = mask }).Validate() } : entry).ToArray()
        };
        // Preflight all structural PC constraints before the first shared-owner write.
        if (restoredBox is not null) _ = PokemonStorageState.FromCheckpoint(restoredBox);
        if (restoredBox is not null) storage!.RestoreInPlace(restoredBox);
        foreach (var replacement in replacements) session.Party.SetSlot(replacement.Slot, replacement.Member);
    }

    private static void ValidateBase(JsonElement root)
    {
        GameSaveJson.Shape(root, "format schemaVersion compatibility state integritySha256");
        if (root.GetProperty("schemaVersion").GetInt32() is < 1 or > 15)
            throw new InvalidDataException("V16 requires one V1–V15 base; recursive knowledge envelopes are invalid.");
    }

    private static Dictionary<uint, byte> ValidateRows(IReadOnlyList<SavedAbilityKnowledge> rows,
        IReadOnlyDictionary<uint, PartyPokemon> members)
    {
        if (rows is null || rows.Count == 0 || rows.Count > members.Count ||
            members.Count > PartyState.MaxPartySize + PokemonStorageRules.BoxCount * PokemonStorageRules.BoxSize)
            throw new InvalidDataException("Ability knowledge requires nonempty rows for existing owned members.");
        var result = new Dictionary<uint, byte>();
        foreach (var row in rows)
            if (row is null || !result.TryAdd(row.Personality, row.Mask) || !members.TryGetValue(row.Personality, out var member) ||
                !EvolutionRules.ValidateAbilitySlotMask(member.Pokemon.Species, member.Pokemon.AbilityId, row.Mask, member.AbilitySlot105))
                throw new InvalidDataException("Invalid, incompatible or duplicate ability knowledge row.");
        return result;
    }
}

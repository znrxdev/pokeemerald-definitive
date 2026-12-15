using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Emerald.Application;

internal static class GameSaveJson
{
    internal const string Format = "EmeraldDefinitive.GameSave";
    internal const string Compatibility = "canonical-domain-v1";
    internal const int MaximumBytes = 2 * 1024 * 1024;
    internal static readonly JsonSerializerOptions Options = new()
    { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 40 };

    // Hash the typed payload with its original schema, never the outer envelope or the migrated state.
    internal static string Digest<T>(T state) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state, Options)));

    internal static byte[] Encode(GameSaveStateV1 state)
    {
        string digest = Digest(state);
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV1(Format, 1, Compatibility, state, digest), Options);
    }

    internal static GameSaveStateV1 Decode(byte[] bytes)
    {
        if (bytes.Length > MaximumBytes) throw new InvalidDataException("Save exceeds the V1 size limit.");
        using var document = JsonDocument.Parse(bytes, new() { MaxDepth = 32 });
        RejectDuplicates(document.RootElement);
        var root = document.RootElement;
        Shape(root, "format schemaVersion compatibility state integritySha256");
        if (root.GetProperty("schemaVersion").GetInt32() != 1) throw new InvalidDataException("Unsupported GameSave schema version; expected 1.");
        if (root.GetProperty("format").GetString() != Format || root.GetProperty("compatibility").GetString() != Compatibility)
            throw new InvalidDataException("Incompatible GameSave format or domain contract.");
        ValidateShape(root.GetProperty("state"));
        var envelope = JsonSerializer.Deserialize<GameSaveV1>(bytes, Options) ?? throw new InvalidDataException("Empty save.");
        string expected = Digest(envelope.State);
        if (!string.Equals(expected, envelope.IntegritySha256, StringComparison.Ordinal))
            throw new InvalidDataException("GameSave integrity mismatch.");
        return envelope.State;
    }

    internal static void ValidateShape(JsonElement state)
    {
        Shape(state, "party activeSlot inventory money worldRandom world actors");
        Shape(state.GetProperty("worldRandom"), "a b c counter stream");
        var inventory = state.GetProperty("inventory"); Shape(inventory, "distinctItemCapacity sourcePocketProfile items");
        foreach (var item in inventory.GetProperty("items").EnumerateArray()) Shape(item, "id count");
        foreach (var mon in state.GetProperty("party").EnumerateArray())
        {
            if (mon.ValueKind == JsonValueKind.Null) continue;
            ValidatePokemonShape(mon);
        }
        var world = state.GetProperty("world");
        Shape(world, "map x y facing elevation playerName playerGender variables flags rewardLedger itemLedger consumedItems consumedTriggers removedObjects dynamicObjects metatiles sourceObjectsActive interiorWarpsEnabled historicalRoute101Gate playerHidden");
        foreach (var obj in world.GetProperty("dynamicObjects").EnumerateArray()) Shape(obj, "localId map x y visible");
        foreach (var tile in world.GetProperty("metatiles").EnumerateArray()) Shape(tile, "x y name collision");
        var actors = state.GetProperty("actors"); Shape(actors, "active positions movementTypes removed");
        foreach (var actor in actors.GetProperty("active").EnumerateArray()) Shape(actor, "key x y facing movementType cycle acceptedMoves");
        foreach (var actor in actors.GetProperty("positions").EnumerateArray()) Shape(actor, "key x y");
        foreach (var actor in actors.GetProperty("movementTypes").EnumerateArray()) Shape(actor, "key movementType");
    }

    internal static void ValidatePokemonShape(JsonElement mon)
    {
        Shape(mon, "personality species level experience nature iVs eVs abilityId hp moves status toxicCounter sleepTurns nickname heldItem pokerus");
        foreach (var move in mon.GetProperty("moves").EnumerateArray()) Shape(move, "id pp maxPp");
    }

    internal static void Shape(JsonElement node, string names)
    {
        if (node.ValueKind != JsonValueKind.Object || !node.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)
            .SequenceEqual(names.Split(' ').Order(StringComparer.Ordinal)))
            throw new InvalidDataException("Missing or unknown V1 fields; no defaults are invented.");
    }

    internal static void RejectDuplicates(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in node.EnumerateObject())
            { if (!names.Add(property.Name)) throw new InvalidDataException("Duplicate JSON field: " + property.Name); RejectDuplicates(property.Value); }
        }
        else if (node.ValueKind == JsonValueKind.Array) foreach (var value in node.EnumerateArray()) RejectDuplicates(value);
    }
}

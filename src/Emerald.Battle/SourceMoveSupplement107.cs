using Emerald.Core;
using System.Text.Json;

namespace Emerald.Battle;

/// <summary>Source-projected additions to the existing move, PP, contact and critical catalogs.</summary>
internal static class SourceMoveSupplement107
{
    private sealed record Document(int Schema, int Generation, SourceDirectMoveCatalog067.Row[] Moves,
        Dictionary<string, string> SourceHashes, string SourcePlanSha256);
    internal static IReadOnlyList<SourceDirectMoveCatalog067.Row> Rows { get; } =
        Array.AsReadOnly(Load("direct-moves-107.json").Concat(Load("direct-moves-111.json"))
            .Concat(Load("direct-moves-pursuit.json", "EFFECT_PURSUIT", "DAMAGE_CATEGORY_PHYSICAL"))
            .Concat(AdditionalEffectMoves.Rows)
            // moves_info.h from the effective GEN9 source at e3ecd96adac04644.
            .Append(new((ushort)MoveId.FuryCutter, "MOVE_FURY_CUTTER", "Fury Cutter", 40, 95, 20,
                "TYPE_BUG", "DAMAGE_CATEGORY_PHYSICAL", 0, "TARGET_SELECTED", 0, false,
                ["makesContact", "slicingMove"], PrimaryEffect: "EFFECT_FURY_CUTTER"))
            .ToArray());
    private static readonly IReadOnlyDictionary<MoveId, SourceDirectMoveCatalog067.Row> ById = Rows.ToDictionary(row => (MoveId)row.Id);
    internal static SourceDirectMoveCatalog067.Row? Find(MoveId id) => ById.GetValueOrDefault(id);
    internal static bool Flag(MoveId id, string name) => Find(id)?.InteractionFlags.Contains(name) == true;

    internal static void RequireWindTarget(MoveId move, ushort ability)
    {
        if (Flag(move, "windMove") && ability is 274 or 277)
            throw new NotSupportedException("Wind Rider/Wind Power require their source target callbacks; no command committed.");
    }

    private static IReadOnlyList<SourceDirectMoveCatalog067.Row> Load(string resource,
        string effect = "EFFECT_HIT", string category = "DAMAGE_CATEGORY_SPECIAL")
    {
        using var stream = typeof(SourceMoveSupplement107).Assembly.GetManifestResourceStream(
            "Emerald.Battle.Data." + resource) ?? throw new InvalidDataException("Missing opening move supplement " + resource);
        var data = JsonSerializer.Deserialize<Document>(stream) ?? throw new InvalidDataException("Empty opening move supplement.");
        if (data.Schema != 1 || data.Generation != 9 || data.SourcePlanSha256.Length != 64 ||
            data.SourceHashes.Count == 0 || data.SourceHashes.Values.Any(value => value.Length != 64) ||
            data.Moves.Length == 0 || data.Moves.Select(row => row.Id).Distinct().Count() != data.Moves.Length ||
            data.Moves.Any(row => row.Id == 0 || row.PrimaryEffect != effect || row.Power == 0 ||
                row.CriticalStage is < 0 or > 4 || row.Category != category))
            throw new InvalidDataException("Unreviewed source move supplement.");
        return Array.AsReadOnly(data.Moves);
    }
}

using Emerald.Core;

namespace Emerald.Battle;

/// <summary>Source-projected additions to the existing move, PP, contact and critical catalogs.</summary>
internal static class SourceMoveSupplement
{
    // The fallback tables must not include the base damage catalog.
    internal static IReadOnlyList<SourceDirectMoveCatalog.Row> Rows => SourceDirectMoveCatalog.SupplementRows;
    private static readonly IReadOnlyDictionary<MoveId, SourceDirectMoveCatalog.Row> ById = Rows.ToDictionary(row => (MoveId)row.Id);
    internal static SourceDirectMoveCatalog.Row? Find(MoveId id) => ById.GetValueOrDefault(id);
    internal static bool Flag(MoveId id, string name) => Find(id)?.InteractionFlags.Contains(name) == true;

    internal static void RequireWindTarget(MoveId move, ushort ability)
    {
        if (Flag(move, "windMove") && ability is 274 or 277)
            throw new NotSupportedException("Wind Rider/Wind Power require their source target callbacks; no command committed.");
    }
}

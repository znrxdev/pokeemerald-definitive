using Emerald.Content;
using Emerald.Core;

namespace Emerald.World;

public readonly record struct WorldEncounterSlot(SpeciesId Species, byte MinLevel, byte MaxLevel, int Weight);

public sealed record WorldEncounterTable(int Rate, IReadOnlyList<WorldEncounterSlot> Slots)
{
    internal static WorldEncounterTable? For(NativeMap map, NativeEncounterMethod method) =>
        map.Encounters?.SingleOrDefault(table => table.Method == method) is { } encounters
        ? new(encounters.Rate, Array.AsReadOnly(encounters.Slots.Select(slot =>
            new WorldEncounterSlot((SpeciesId)slot.Species, slot.MinLevel, slot.MaxLevel, slot.Weight)).ToArray()))
        : null;
}

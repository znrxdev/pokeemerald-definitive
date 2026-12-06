using Emerald.Content;
using Emerald.Core;

namespace Emerald.World;

public readonly record struct WorldEncounterSlot(SpeciesId Species, byte MinLevel, byte MaxLevel, int Weight);

public sealed record WorldEncounterTable(int Rate, IReadOnlyList<WorldEncounterSlot> Slots)
{
    internal static WorldEncounterTable? LandFor(NativeMap map) =>
        map.Encounters?.SingleOrDefault(table => table.Method == NativeEncounterMethod.Land) is { } land
        ? new(land.Rate, Array.AsReadOnly(land.Slots.Select(slot =>
            new WorldEncounterSlot((SpeciesId)slot.Species, slot.MinLevel, slot.MaxLevel, slot.Weight)).ToArray()))
        : null;
}

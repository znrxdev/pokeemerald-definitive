using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Content;

public static partial class NativeContentValidation
{
    private static void ValidateEncounters(NativeMap map, string at, Action<string, string, string> error)
    {
        if (map.CampaignRegion is { } region && !IsCatalogId(region, "MAPSEC_"))
            error("campaign-region-id", at, "Use a MAPSEC_ symbol for the capture location.");
        if (map.Encounters is not { Length: > 0 } tables) return;
        if (tables is not [{ Method: NativeEncounterMethod.Land } land])
        {
            error("encounter-method", $"{at}/encounters", "Provide a single land table. Other encounter methods are unavailable.");
            return;
        }

        const string grassMessage = "Land encounters need at least one walkable grass cell.";
        string path = $"{at}/encounters/0";
        if (!map.Terrain.Where((terrain, index) => terrain == NativeTerrain.Grass && map.ElevationAt(index) != 15).Any())
            error("encounter-terrain", path, grassMessage);
        if (land.Rate is < 1 or > 180)
            error("encounter-rate", path, "Use a land encounter rate from 1 to 180.");
        if (land.Slots is not { Length: >= 1 and <= 32 } slots)
        {
            error("encounter-slots", path, "Provide 1 to 32 encounter slots.");
            return;
        }

        long total = 0;
        for (int index = 0; index < slots.Length; index++)
        {
            var slot = slots[index];
            string location = $"{path}/slots/{index}";
            if (slot is null)
            {
                error("encounter-slot", location, "Provide a species, level range and weight.");
                continue;
            }
            bool validSpecies = SpeciesCatalog.TryGetMetadata(slot.Species, out _);
            if (!validSpecies)
                error("encounter-species", location, $"Species {slot.Species} is unavailable in the gameplay catalog.");
            bool validLevels = slot.MinLevel is >= 1 and <= 100 && slot.MaxLevel >= slot.MinLevel && slot.MaxLevel <= 100;
            if (!validLevels)
                error("encounter-level", location, "Use an ordered level range from 1 to 100.");
            if (validSpecies && validLevels) ValidateEncounterProgression(slot, location, error);
            if (slot.Weight is < 1 or > 100)
                error("encounter-weight", location, "Use a slot weight from 1 to 100.");
            total += slot.Weight;
        }
        if (total != 100)
            error("encounter-weight-total", path, "The slot weights must total 100.");
    }

    private static void ValidateEncounterProgression(NativeWildEncounterSlot slot, string at, Action<string, string, string> error)
    {
        var species = (SpeciesId)slot.Species;
        try
        {
            _ = SourceProgressionRules067.Yield(species);
            // Recheck when the initial moves can change within the specified level range.
            var changes = SourceProgressionRules067.Learnset(species).Select(move => move.Level)
                .Where(level => level > slot.MinLevel && level <= slot.MaxLevel).Distinct();
            var seed = new Sfc32Random(1);
            foreach (byte level in changes.Prepend(slot.MinLevel))
                _ = SourceProgressionRules067.CreateOrdinaryWild(species, level, ref seed);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or ArgumentException or NotSupportedException)
        {
            error("encounter-runtime-data", at, $"The species and level range need executable battle and progression data. {ex.Message}");
        }
    }
}

using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Content;

public static partial class NativeContentValidation
{
    private static void ValidateEncounters(NativeMap map, string at, Action<string, string, string> error)
    {
        if (map.CampaignRegion is { } region && !IsCatalogId(region, "MAPSEC_"))
            error("campaign-region-id", at, "Use a MAPSEC_ symbol for the capture location.");
        if (map.CampaignMapType is { } mapType && !Enum.IsDefined(mapType))
            error("campaign-map-type", at, "Choose town, city or route for outdoor field interactions.");
        if (map.Encounters is not { Length: > 0 } tables) return;
        if (tables.Length > 3)
        {
            error("encounter-method", $"{at}/encounters", "Provide at most one table per encounter method.");
            return;
        }

        var methods = new HashSet<NativeEncounterMethod>();
        for (int index = 0; index < tables.Length; index++)
        {
            string path = $"{at}/encounters/{index}";
            var table = tables[index];
            if (table is null || !Enum.IsDefined(table.Method) || !methods.Add(table.Method))
            {
                error("encounter-method", path, "Provide at most one table per encounter method.");
                continue;
            }
            bool water = table.Method is NativeEncounterMethod.Water or NativeEncounterMethod.OldRod;
            if (water && map.CampaignMapType is null)
                error("encounter-map-type", path, "Water encounters need an outdoor campaignMapType (town, city or route).");
            if (!map.Terrain.Where((cell, cellIndex) => map.ElevationAt(cellIndex) != 15 &&
                (water ? cell is NativeTerrain.Water or NativeTerrain.DeepWater or NativeTerrain.OceanWater :
                    cell is NativeTerrain.Grass or NativeTerrain.EncounterGround)).Any())
                error("encounter-terrain", path, water ? "Water encounters need at least one ordinary water cell." :
                    "Land encounters need at least one walkable grass or encounter ground cell.");
            ValidateEncounterTable(table, path, error);
        }
    }

    private static void ValidateEncounterTable(NativeWildEncounterTable table, string path, Action<string, string, string> error)
    {
        if (table.Rate is < 1 or > 180)
            error("encounter-rate", path, "Use an encounter rate from 1 to 180.");
        if (table.Slots is not { Length: >= 1 and <= 32 } slots)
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
            if (validSpecies && validLevels)
                ValidateAcquisition((SpeciesId)slot.Species, slot.MinLevel, slot.MaxLevel, location, "encounter-runtime-data", error);
            if (slot.Weight is < 1 or > 100)
                error("encounter-weight", location, "Use a slot weight from 1 to 100.");
            total += slot.Weight;
        }
        if (total != 100)
            error("encounter-weight-total", path, "The slot weights must total 100.");
    }

    private static void ValidateAcquisition(SpeciesId species, byte minimum, byte maximum, string at,
        string code, Action<string, string, string> error)
    {
        try
        {
            _ = SourceProgressionRules.Yield(species);
            // Recheck when the initial moves can change within the specified level range.
            var changes = SourceProgressionRules.Learnset(species).Select(move => move.Level)
                .Where(level => level > minimum && level <= maximum).Distinct();
            var seed = new Sfc32Random(1);
            foreach (byte level in changes.Prepend(minimum))
            {
                var wild = SourceProgressionRules.CreateOrdinaryWild(species, level, ref seed);
                foreach (var move in wild.Moves)
                    if (!BattleState.HasPrimaryHandler((MoveId)move.MoveId))
                        throw new NotSupportedException($"Move {move.MoveId} has no battle handler at level {level}.");
            }
        }
        catch (Exception ex) when (ex is KeyNotFoundException or ArgumentException or NotSupportedException)
        {
            error(code, at, $"The species and level range need executable battle and progression data. {ex.Message}");
        }
    }
}

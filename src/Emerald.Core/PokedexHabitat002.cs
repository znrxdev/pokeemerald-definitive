using System.Text.Json;

namespace Emerald.Core;

public readonly record struct PokedexHabitatCell002(int X, int Y);
public readonly record struct PokedexHabitatMarker002(int X, int Y);
public sealed record PokedexHabitatView002(IReadOnlyList<PokedexHabitatCell002> Cells,
    IReadOnlyList<PokedexHabitatMarker002> Markers);

/// <summary>The classic Area screen uses the Hoenn map section grid and
/// original encounter membership, with progress gates for named landmarks.</summary>
public static class PokedexHabitat002
{
    public static PokedexHabitatMarker002 PlayerMarker(string section, int x, int y, int mapWidth, int mapHeight,
        bool indoor = false)
    {
        if (!Original.Value.Sections.TryGetValue(section, out var rect) ||
            mapWidth < 1 || mapHeight < 1 || x < 0 || y < 0)
            throw new ArgumentException("Invalid source Hoenn player location.");
        if (indoor && (rect[2] != 1 || rect[3] != 1) ||
            section == "MAPSEC_UNDERWATER_MARINE_CAVE")
            throw new NotSupportedException("This source map icon needs its escape/dynamic warp context.");
        int column = Math.Min(rect[2] - 1, x / Math.Max(1, mapWidth / rect[2]));
        int row = Math.Min(rect[3] - 1, y / Math.Max(1, mapHeight / rect[3]));
        if (section == "MAPSEC_ROUTE_114" && row != 0) column = 0;
        if (section is "MAPSEC_ROUTE_126" or "MAPSEC_UNDERWATER_126")
        {
            column = (x > 32 ? 1 : 0) + (x > 51 ? 1 : 0);
            row = (y > 37 ? 1 : 0) + (y > 56 ? 1 : 0);
        }
        if (section == "MAPSEC_ROUTE_121")
            column = (x > 14 ? 1 : 0) + (x > 28 ? 1 : 0) + (x > 54 ? 1 : 0);
        return new(8 * (rect[0] + column + 1) + 4, 8 * (rect[1] + row) + 28);
    }

    private static readonly Lazy<HabitatDocument> Original = new(() =>
    {
        using var source = typeof(PokedexHabitat002).Assembly.GetManifestResourceStream(
            "Emerald.Core.Data.pokedex-habitat-002.json") ?? throw new InvalidDataException("Missing Pokédex habitat data.");
        var document = JsonSerializer.Deserialize<HabitatDocument>(source);
        if (document is not { Schema: 1, AlteringVariants: > 0 } ||
            document.Grid.Length != 15 || document.Grid.Any(row => row.Length != 28) ||
            document.Sections.Values.Any(rect => rect.Length != 4))
            throw new InvalidDataException("Invalid source habitat grid.");
        return document;
    });

    public static PokedexHabitatView002 ForNationalNumber(int number, Func<string, bool> hasFlag,
        int alteringCaveSet = 0)
    {
        var document = Original.Value;
        var normal = new HashSet<string>(StringComparer.Ordinal);
        var special = new HashSet<string>(StringComparer.Ordinal);
        int variant = alteringCaveSet >= 0 && alteringCaveSet < document.AlteringVariants ? alteringCaveSet : 0;
        foreach (var entry in document.Areas.GetValueOrDefault(number) ?? [])
        {
            if (entry.Flag is { } flag && !hasFlag(flag) || entry.Variant is int set && set != variant) continue;
            (entry.Special ? special : normal).Add(entry.Section);
        }
        var cells = new List<PokedexHabitatCell002>();
        for (int y = 0; y < document.Grid.Length; y++)
        for (int x = 0; x < document.Grid[y].Length; x++)
            if (normal.Contains(document.Grid[y][x]))
                cells.Add(new((x + 1) * 8, y * 8 + 24));
        var markers = new List<PokedexHabitatMarker002>();
        foreach (string section in special.Order(StringComparer.Ordinal))
            if (document.Sections.TryGetValue(section, out var rect))
                markers.Add(new(8 * (rect[0] + 1) + 4 * rect[2], 8 * rect[1] + 24 + 4 * rect[3]));
        return new(cells.AsReadOnly(), markers.AsReadOnly());
    }

    private sealed record HabitatPlace(string Section, bool Special, string? Flag, int? Variant);
    private sealed record HabitatDocument(int Schema, Dictionary<int, HabitatPlace[]> Areas,
        string[][] Grid, Dictionary<string, int[]> Sections, int AlteringVariants);
}

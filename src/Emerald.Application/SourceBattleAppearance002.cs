using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

public sealed record SourceBattleAppearanceAsset002(ushort Species,bool Player,bool Female,
    string NormalResource,string ShinyResource,string NormalSha256,string ShinySha256);

/// <summary>Source palettes applied to the exact approved silhouettes. No new
/// species admission, generation rule or render-time RNG is introduced.</summary>
public static class SourceBattleAppearance002
{
    private sealed record Document(int Schema,SourceBattleAppearanceAsset002[] Species);
    public static IReadOnlyList<SourceBattleAppearanceAsset002> Original {get;}=Load();
    public static bool SupportsSpecies(SpeciesId species) => Original.Any(row => row.Species == (ushort)species);

    private static IReadOnlyList<SourceBattleAppearanceAsset002> Load()
    {
        using var stream=typeof(SourceBattleAppearance002).Assembly.GetManifestResourceStream("Emerald.Application.Data.battle-appearance-002.json")
            ??throw new InvalidDataException("Source appearance catalog is absent.");
        var data=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty source appearance catalog.");
        foreach (string file in new[] { "battle-evolution-appearance-105.json", "battle-evolution-appearance-107.json" })
        {
            using var supplement = typeof(SourceBattleAppearance002).Assembly
                .GetManifestResourceStream("Emerald.Application.Data." + file)
                ?? throw new InvalidDataException("Missing evolution appearance supplement: " + file);
            var evolution = JsonSerializer.Deserialize<Document>(supplement)
                ?? throw new InvalidDataException("Empty evolution appearance supplement: " + file);
            if (evolution.Schema != 1) throw new InvalidDataException("Unreviewed evolution appearances.");
            data = data with { Species = [..data.Species, ..evolution.Species] };
        }
        if(data.Schema!=1||data.Species.Length==0||data.Species.Any(row=>row.Species==0||
            !Resource(row.NormalResource,row.NormalSha256)||!Resource(row.ShinyResource,row.ShinySha256))||
            data.Species.Select(row=>(row.Species,row.Player,row.Female)).Distinct().Count()!=data.Species.Length)
            throw new InvalidDataException("Invalid source appearance catalog.");
        return Array.AsReadOnly(data.Species);
    }

    private static bool Resource(string path,string hash)=>path.StartsWith("res://",StringComparison.Ordinal)&&
        hash.Length==64&&hash.All(char.IsAsciiHexDigit);

    public static string ShinyResource(SpeciesId species,bool player,BattleDisplayGender001 gender)
    {
        var rows=Original.Where(row=>row.Species==(ushort)species&&row.Player==player);
        var selected=(gender==BattleDisplayGender001.Female?rows.FirstOrDefault(row=>row.Female):null)
            ??rows.SingleOrDefault(row=>!row.Female);
        return selected?.ShinyResource??throw new NotSupportedException("Verified shiny representation is absent for "+species);
    }
}

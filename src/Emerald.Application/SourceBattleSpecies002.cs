using System.Collections.ObjectModel;
using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

public sealed record SourceBattleSpeciesAsset002(ushort Species,string Symbol,string FrontResource,string BackResource,string CryResource,
    string FrontSha256,string BackSha256,string CrySha256);

/// <summary>Reviewed original resources shared by battle art and normal cry cues.</summary>
public static class SourceBattleSpecies002
{
    private sealed record Document(int Schema,SourceBattleSpeciesAsset002[] Species);
    public static IReadOnlyDictionary<ushort,SourceBattleSpeciesAsset002> Original {get;}=Load();
    private static IReadOnlyDictionary<ushort,SourceBattleSpeciesAsset002> Load()
    {
        using var stream=typeof(SourceBattleSpecies002).Assembly.GetManifestResourceStream("Emerald.Application.Data.battle-species-002.json")
            ??throw new InvalidDataException("Source battle species resources are absent.");
        var data=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty species resources.");
        if(data.Schema!=1 || data.Species.Length==0 || data.Species.Any(s=>s.Species==0 ||
            !s.FrontResource.StartsWith("res://",StringComparison.Ordinal) || !s.BackResource.StartsWith("res://",StringComparison.Ordinal) ||
            !s.CryResource.StartsWith("res://",StringComparison.Ordinal) || new[]{s.FrontSha256,s.BackSha256,s.CrySha256}.Any(h=>h.Length!=64)))
            throw new InvalidDataException("Invalid source battle resources.");
        return new ReadOnlyDictionary<ushort,SourceBattleSpeciesAsset002>(data.Species.ToDictionary(s=>s.Species));
    }
    public static SourceBattleSpeciesAsset002? Find(SpeciesId species)=>Original.GetValueOrDefault((ushort)species);
}

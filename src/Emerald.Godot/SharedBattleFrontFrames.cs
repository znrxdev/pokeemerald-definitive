using System.Text.Json;
using Emerald.Application;
using Emerald.Core;

internal static class SharedBattleFrontFrames
{
    private const string DexDirectory = "res://PokedexOriginal002/";
    private sealed record ApprovedFrames(int Schema, ushort[] Species);
    private static readonly Lazy<IReadOnlyDictionary<SpeciesId, string>> Registered =
        new(() => Read().ToDictionary(frame => frame.Species, frame => frame.Resource));

    public static IReadOnlyDictionary<SpeciesId, string> Resources => Registered.Value;

    private static IEnumerable<(SpeciesId Species, string Resource)> Read()
    {
        var frames = JsonSerializer.Deserialize<ApprovedFrames>(Godot.FileAccess.GetFileAsString(
            "res://BattlePresentation001/shared-front-frames.json"));
        if (frames is not { Schema: 1, Species.Length: > 0 } || frames.Species.Distinct().Count() != frames.Species.Length)
            throw new InvalidDataException("Invalid shared battle front-frame registration.");
        using var source = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(DexDirectory + "manifest-source.json"));
        var sprites = source.RootElement.GetProperty("Sprites");
        foreach (ushort id in frames.Species)
        {
            var species = (SpeciesId)id;
            if (!PokedexCatalog002.Original.TrySpecies(species, out var entry) || !entry.IsCanonical)
                throw new InvalidDataException($"Battle front frame {id} needs a canonical species.");
            var front = sprites.GetProperty(entry.NationalNumber.ToString(System.Globalization.CultureInfo.InvariantCulture));
            string sourceFolder = $"graphics/pokemon/{SourceBattleSpecies002.ArtKey(species)}";
            if (front.GetProperty("Front").GetString() != sourceFolder + "/anim_front.png" ||
                front.GetProperty("Palette").GetString() != sourceFolder + "/normal.pal")
                throw new InvalidDataException($"Battle front frame {id} does not use the registered normal battle source.");
            // The Pokédex export includes frame zero of the source front battle sheet.
            yield return (species, $"{DexDirectory}species/{entry.NationalNumber}.png");
        }
    }
}

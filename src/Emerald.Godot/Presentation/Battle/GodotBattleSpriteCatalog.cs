using System.Text.Json;
using System.Text.RegularExpressions;
using Emerald.Core;
using Godot;

internal sealed record BattleSpriteTexture(Texture2D Texture, string Resource);

internal static class GodotBattleSpriteCatalog
{
    private const string UserDirectory = "user://battle-sprites/";
    private sealed record Catalog(int Schema, Entry[] Sprites);
    private sealed record Entry(ushort Species, string Direction, string? Gender, bool Shiny, string Image, string Provenance);
    internal sealed record Slot(SpeciesId Species, bool Player, bool Female, bool Shiny, Texture2D Texture, string Resource);

    public static IReadOnlyList<Slot> Load()
    {
        string? executable = Path.GetDirectoryName(OS.GetExecutablePath());
        var installed = executable is null ? []
            : Read(Path.Combine(executable, "battle-sprites") + Path.DirectorySeparatorChar);
        return Read(UserDirectory).Concat(installed)
            .DistinctBy(slot => (slot.Species, slot.Player, slot.Female, slot.Shiny)).ToArray();
    }

    private static IReadOnlyList<Slot> Read(string directory)
    {
        string path = directory + "catalog.json";
        if (!Godot.FileAccess.FileExists(path)) return [];
        try
        {
            var catalog = JsonSerializer.Deserialize<Catalog>(Godot.FileAccess.GetFileAsString(path));
            if (catalog is not { Schema: 1, Sprites.Length: > 0 and <= 1024 })
                throw new InvalidDataException("Invalid local directional battle sprite catalog.");

            var slots = new List<Slot>();
            var keys = new HashSet<(ushort Species, string Direction, string? Gender, bool Shiny)>();
            foreach (var entry in catalog.Sprites)
            {
                if (entry is null || !SupportsAppearance(entry) ||
                    entry.Direction is not ("front" or "back") || entry.Gender is not (null or "female") ||
                    string.IsNullOrWhiteSpace(entry.Image) || string.IsNullOrWhiteSpace(entry.Provenance) ||
                    !Regex.IsMatch(entry.Image, @"^[A-Za-z0-9][A-Za-z0-9_-]*\.png$") ||
                    !keys.Add((entry.Species, entry.Direction, entry.Gender, entry.Shiny)))
                    throw new InvalidDataException("Invalid or duplicate local battle sprite appearance.");
                string resource = directory + entry.Image;
                if (LoadFrame(resource) is not { } texture)
                    throw new InvalidDataException($"Incompatible battle sprite {entry.Image}. Expected a transparent 64 × 64 RGBA image.");
                slots.Add(new((SpeciesId)entry.Species, entry.Direction == "back", entry.Gender == "female", entry.Shiny,
                    texture, resource));
            }
            return slots;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException)
        {
            GD.PushWarning("Local battle sprites were ignored: " + error.Message);
            return [];
        }
    }

    private static bool SupportsAppearance(Entry entry) => SpeciesCatalog.TryGetMetadata(entry.Species, out _) ||
        entry.Direction == "front" && SourceSpeciesFacts.Entries.ContainsKey((SpeciesId)entry.Species);

    public static Texture2D? LoadFrame(string resource)
    {
        if (!Godot.FileAccess.FileExists(resource)) return null;
        using var image = new Image();
        return image.Load(resource) == Error.Ok && image.GetWidth() == 64 && image.GetHeight() == 64 &&
            image.DetectAlpha() != Image.AlphaMode.None && image.GetUsedRect().HasArea()
            ? ImageTexture.CreateFromImage(image) : null;
    }
}

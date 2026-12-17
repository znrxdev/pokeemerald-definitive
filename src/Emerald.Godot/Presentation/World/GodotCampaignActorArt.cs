using System.Security.Cryptography;
using Emerald.Application;
using Godot;
using File = System.IO.File;

internal sealed class GodotCampaignActorArt
{
    private readonly string _directory;
    private readonly SourceActorCatalog _catalog;
    private readonly Dictionary<SourceActorDefinition, Texture2D> _textures = [];

    private GodotCampaignActorArt(string directory, string catalog)
    {
        _directory = directory;
        _catalog = new(File.ReadAllText(catalog));
    }

    public static GodotCampaignActorArt? Open()
    {
        string installation = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://")
            : Path.GetDirectoryName(OS.GetExecutablePath())!;
        string directory = Path.Combine(installation, "campaign-actors");
        string catalog = Path.Combine(directory, "catalog.json");
        return File.Exists(catalog) ? new(directory, catalog) : null;
    }

    public SourceActorDefinition? Find(string symbol) => _catalog.Find(symbol);

    public Texture2D Load(SourceActorDefinition actor)
    {
        if (_textures.TryGetValue(actor, out var texture)) return texture;
        string name = actor.Texture;
        if (name.Length <= 4 || !name.EndsWith(".png", StringComparison.Ordinal) ||
            name.Contains('/') || name.Contains('\\') || name.Contains(':'))
            throw new InvalidDataException($"Invalid campaign actor sheet name for '{actor.GraphicsId}'.");
        string path = Path.Combine(_directory, name);
        var file = new FileInfo(path);
        if (!file.Exists || file.Length is <= 0 or > 2_000_000)
            throw new InvalidDataException($"Campaign actor sheet '{name}' is missing or too large.");
        byte[] png = File.ReadAllBytes(path);
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(png)), actor.OutputSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Campaign actor sheet '{name}' differs from its catalog.");
        using var image = new Image();
        if (image.LoadPngFromBuffer(png) != Error.Ok || image.GetWidth() != (long)actor.Width * actor.FrameCount ||
            image.GetHeight() != actor.Height)
            throw new InvalidDataException($"Campaign actor sheet '{name}' has invalid dimensions.");
        texture = ImageTexture.CreateFromImage(image);
        _textures.Add(actor, texture);
        return texture;
    }
}

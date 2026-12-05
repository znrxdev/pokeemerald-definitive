using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

internal sealed class GodotFollowerArtCatalog
{
    private const string LocalDirectory = "user://followers/";
    private const string LocalActors = LocalDirectory + "actors.json";
    private const string LocalImages = LocalDirectory + "images/";
    private readonly FollowerArtCatalog _integrated;
    private readonly FollowerArtCatalog? _local;
    private readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.Ordinal);

    public GodotFollowerArtCatalog()
    {
        _integrated = new(Godot.FileAccess.GetFileAsString("res://Followers/catalog.json"),
            path => path.StartsWith("res://", StringComparison.Ordinal) ? ReadActorCatalog(path) : null,
            path => path.StartsWith("res://", StringComparison.Ordinal) && ResourceLoader.Exists(path, "Texture2D"));

        string localCatalog = LocalDirectory + "catalog.json";
        if (!Godot.FileAccess.FileExists(localCatalog)) return;
        try
        {
            _local = new(Godot.FileAccess.GetFileAsString(localCatalog),
                path => path == LocalActors ? ReadActorCatalog(path) : null,
                path => IsLocalImage(path) && Godot.FileAccess.FileExists(path));
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException or NullReferenceException)
        {
            GD.PushWarning($"Local follower catalog skipped: {error.Message}");
        }
    }

    public FollowerArt? Find(PartyPokemon member)
    {
        var appearance = FollowerArtCatalog.AppearanceOf(member);
        return _local?.Find(appearance, IsUsable) ?? _integrated.Find(appearance, IsUsable);
    }

    public IReadOnlyList<FollowerAppearance> AvailableAppearances() => Array.AsReadOnly(
        (_local?.AvailableAppearances(IsUsable) ?? []).Concat(_integrated.AvailableAppearances(IsUsable)).Distinct().ToArray());

    public Texture2D Texture(FollowerArt art) => _textures[art.Actor.Texture]!;

    private bool IsUsable(FollowerArt art)
    {
        var actor = art.Actor;
        if (!_textures.TryGetValue(actor.Texture, out var texture))
        {
            texture = IsLocalImage(actor.Texture) ? LoadLocalImage(actor.Texture) : GD.Load<Texture2D>(actor.Texture);
            _textures.Add(actor.Texture, texture);
        }
        return texture is not null && texture.GetWidth() == (long)actor.Width * actor.FrameCount &&
            texture.GetHeight() == actor.Height;
    }

    private static SourceActorCatalog? ReadActorCatalog(string path) => Godot.FileAccess.FileExists(path)
        ? new(Godot.FileAccess.GetFileAsString(path)) : null;

    private static Texture2D? LoadLocalImage(string path)
    {
        using var image = new Image();
        return image.Load(path) == Error.Ok ? ImageTexture.CreateFromImage(image) : null;
    }

    private static bool IsLocalImage(string path)
    {
        if (!path.StartsWith(LocalImages, StringComparison.Ordinal)) return false;

        var name = path.AsSpan(LocalImages.Length);
        return name.Length > 4 && name.EndsWith(".png", StringComparison.Ordinal) &&
            name.IndexOfAny('/', '\\', ':') < 0;
    }
}

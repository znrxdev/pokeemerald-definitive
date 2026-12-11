using System.Text.Json;
using Emerald.Application;
using Emerald.Content;
using Emerald.World;

namespace Emerald.Forge.Core;

public static class GameArtwork
{
    public static IReadOnlyList<SourceActorDefinition> ListActors(string checkout)
    {
        string host = HostDirectory(checkout);
        var actors = new Dictionary<string, SourceActorDefinition>(StringComparer.Ordinal);
        string[] folders = ["Actors066", "ActorsCampaign001", "ActorsCampaign002", "ActorsNorman002", "ActorsWalda005",
            "ActorsRustboro005", "ActorsRivalMom008", "ActorsTruck008"];
        foreach (string folder in folders)
        {
            string catalog = Path.Combine(host, folder, "catalog.json");
            if (!File.Exists(catalog)) continue;
            var document = JsonSerializer.Deserialize<SourceActorDocument>(File.ReadAllBytes(catalog));
            if (document is null || document.Schema != 1) continue;
            foreach (var actor in document.Actors)
            {
                if (!actor.Texture.StartsWith("res://", StringComparison.Ordinal)) continue;
                var path = Path.GetFullPath(Path.Combine(host, actor.Texture[6..]));
                if (Path.GetRelativePath(host, path).StartsWith("..", StringComparison.Ordinal) || !File.Exists(path)) continue;
                actors.TryAdd(actor.GraphicsId, actor);
            }
        }
        return actors.Values.OrderBy(actor => actor.GraphicsId, StringComparer.Ordinal).ToArray();
    }

    public static ForgeImage ActorFrame(string checkout, SourceActorDefinition actor, NativeFacing facing)
    {
        if (!actor.Texture.StartsWith("res://", StringComparison.Ordinal)) throw new InvalidDataException("Invalid campaign texture path.");
        string host = HostDirectory(checkout);
        string path = Path.GetFullPath(Path.Combine(host, actor.Texture[6..]));
        if (Path.GetRelativePath(host, path).StartsWith("..", StringComparison.Ordinal))
            throw new InvalidDataException("The campaign texture is outside the checkout.");
        var art = ForgePng.Read(NativeContentFiles.Read(path, NativeContentValidation.MaxAssetBytes));
        var direction = facing switch { NativeFacing.Left => Facing.Left, NativeFacing.Right => Facing.Right, NativeFacing.Up => Facing.Up, _ => Facing.Down };
        var frame = SourceActorCatalog.Pose(actor, direction, walking: false, elapsed: 0);
        var image = ForgeWorkspace.Crop(art, frame.Frame * actor.Width, 0, actor.Width, actor.Height);
        if (frame.FlipH)
            for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width / 2; x++)
            for (int channel = 0; channel < 4; channel++)
            {
                int left = (y * image.Width + x) * 4 + channel;
                int right = (y * image.Width + image.Width - 1 - x) * 4 + channel;
                (image.Rgba[left], image.Rgba[right]) = (image.Rgba[right], image.Rgba[left]);
            }
        return image;
    }

    internal static string HostDirectory(string checkout)
    {
        string root = Path.GetFullPath(checkout);
        return File.Exists(Path.Combine(root, "project.godot")) ? root : Path.Combine(root, "src", "Emerald.Godot");
    }
}

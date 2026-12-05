using System.Text.Json;
using Emerald.Application;

namespace Emerald.Forge.Core;

public static class GameArtwork
{
    public static IReadOnlyList<SourceActorDefinition> ListActors(string checkout)
    {
        string root = Path.GetFullPath(checkout);
        string host = File.Exists(Path.Combine(root, "project.godot")) ? root : Path.Combine(root, "src", "Emerald.Godot");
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
}

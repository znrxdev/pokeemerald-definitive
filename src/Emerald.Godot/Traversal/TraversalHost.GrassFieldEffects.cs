using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private readonly GrassFieldEffect _grassFieldClock = new();
    private readonly Dictionary<string, Sprite2D> _grassFieldSprites = new(StringComparer.Ordinal);
    public IReadOnlyList<GrassFieldPose> GrassFieldPoses { get; private set; } = [];

    // Called after the normal actor poses in UpdateCampaignPresentation.
    // This adapter observes the same logical tick at any render rate.
    private void UpdateGrassFieldEffects()
    {
        // El paquete autónomo aporta sus propios tiles. El efecto histórico no
        // debe superponer otro diseño de vegetación a esos recursos.
        if (!_normalCampaign || _forgeLaunch is { Standalone: true }) return;
        GrassFieldPoses = _grassFieldClock.Sample(_session);
        var live = GrassFieldPoses.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        foreach (string id in _grassFieldSprites.Keys.Where(k => !live.Contains(k)).ToArray())
        {
            _grassFieldSprites[id].QueueFree();
            _grassFieldSprites.Remove(id);
        }
        foreach (var pose in GrassFieldPoses)
        {
            if (!_grassFieldSprites.TryGetValue(pose.Id, out var sprite))
            {
                string name = pose.Kind == SourceGrassKind.Tall ? "tall-grass" : "long-grass";
                sprite = new Sprite2D
                {
                    // The burst rises above the cell. Keep it below every walking actor,
                    // including actors approaching from an adjacent row during a scene.
                    Name = "GrassFieldEffect", ZIndex = -1,
                    Texture = GD.Load<Texture2D>("res://GrassFieldEffects001/" + name + ".png"),
                    RegionEnabled = true, Offset = new(0, -8), TextureFilter = TextureFilterEnum.Nearest
                };
                _actorLayer.AddChild(sprite);
                _grassFieldSprites.Add(pose.Id, sprite);
            }
            sprite.Position = Pixel(pose.Position);
            sprite.RegionRect = new(pose.Frame * 16, 0, 16, 16);
            sprite.Visible = _nodes.TryGetValue(pose.Position.Map, out var mapNode) && mapNode.Visible;
        }
    }
}

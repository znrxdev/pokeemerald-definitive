using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private readonly GrassFieldEffect001 _grassFieldClock001 = new();
    private readonly Dictionary<string, Sprite2D> _grassFieldSprites001 = new(StringComparer.Ordinal);
    public IReadOnlyList<GrassFieldPose001> GrassFieldPoses001 { get; private set; } = [];

    // Called after the normal actor poses in UpdateCampaignPresentation.
    // This adapter observes the same logical tick at any render rate.
    private void UpdateGrassFieldEffects001()
    {
        if (!_normalCampaign) return;
        var world = _session.Snapshot;
        var motion = _session.Events?.MovementPoses.FirstOrDefault(p => p.ObjectId == "PLAYER");
        var playerCell = motion?.To ?? new MapPosition(world.Map, (ushort)world.X, (ushort)world.Y);
        var samples = new List<GrassActorSample001>
        {
            new("PLAYER", playerCell.ToPersistentCoordinates(), !_session.IsPlayerHidden,
                motion?.Command.StartsWith("walk", StringComparison.Ordinal) == true || world.Phase is "Walking" or "Transition")
        };
        foreach (var actor in _session.Actors.Where(a => a.Map == world.Map))
        {
            var pose = _session.Events?.MovementPoses.FirstOrDefault(p => p.ObjectId == actor.LocalId);
            MapFramePoint002 position=pose?.To ?? new(actor.Map, actor.X, actor.Y);
            // A held exit has a real signed render pose, but does not invent
            // terrain/grass in an unimported neighboring map or padding cell.
            if(!position.FitsPersistentCoordinates || _session.Catalogue.Find(position.Map)?.Cell(position.X,position.Y) is null)continue;
            samples.Add(new(actor.Map + ":" + actor.LocalId, position.ToPersistentCoordinates(), !actor.IsInvisible,
                pose?.Command.StartsWith("walk", StringComparison.Ordinal) == true));
        }
        GrassFieldPoses001 = _grassFieldClock001.Sample(world.Tick, samples, position =>
        {
            var change = _session.MetatileChanges.FirstOrDefault(c => c.Position == position);
            var map = _session.Catalogue.Find(position.Map);
            return change is null ? map?.Cell(position.X, position.Y)?.Behavior : map?.Metatiles?.GetValueOrDefault(change.MetatileId)?.Behavior;
        });
        var live = GrassFieldPoses001.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        foreach (string id in _grassFieldSprites001.Keys.Where(k => !live.Contains(k)).ToArray())
        { _grassFieldSprites001[id].QueueFree(); _grassFieldSprites001.Remove(id); }
        foreach (var pose in GrassFieldPoses001)
        {
            if (!_grassFieldSprites001.TryGetValue(pose.Id, out var sprite))
            {
                string name = pose.Kind == SourceGrassKind001.Tall ? "tall-grass" : "long-grass";
                sprite = new Sprite2D
                {
                    Name = "GrassFieldEffect001", Texture = GD.Load<Texture2D>("res://GrassFieldEffects001/" + name + ".png"),
                    RegionEnabled = true, Offset = new(0, -8), TextureFilter = TextureFilterEnum.Nearest
                };
                _actorLayer.AddChild(sprite); _grassFieldSprites001.Add(pose.Id, sprite);
            }
            // Grass occupies the original 16x16 cell. Its sort origin is feet,
            // just after equal-depth actors, so its nontransparent blades cover legs.
            sprite.Position = Pixel(pose.Position) + new Vector2(0, 0.1f);
            sprite.RegionRect = new(pose.Frame * 16, 0, 16, 16);
            sprite.Visible = _nodes.TryGetValue(pose.Position.Map, out var mapNode) && mapNode.Visible;
        }
    }
}

using Emerald.World;

namespace Emerald.Application;

public enum SourceGrassKind { Tall, Long }
public sealed record GrassActorSample(string ActorId, MapPosition Position, bool Visible = true, bool Walking = false);
public sealed record GrassFieldPose(string Id, string ActorId, MapPosition Position, SourceGrassKind Kind,
    int Frame, int AnimationCommand, long StartedTick, bool AnimationEnded);

/// <summary>
/// Ephemeral field presentation, sampled in source 60 Hz ticks. It neither
/// owns World nor attempts encounters. Source: GroundEffect_*OnGrass and
/// UpdateTall/LongGrassFieldEffect. A grass patch survives until its owning
/// actor has left both current and previous cells AND its animation has ended.
/// </summary>
public sealed class GrassFieldEffect
{
    private sealed record Actor(MapPosition Current, MapPosition Previous);
    private sealed record Effect(string Id, string ActorId, MapPosition Position, SourceGrassKind Kind,
        long StartedTick, bool SpawnedAtRest, bool ActorMoved = false);
    private readonly Dictionary<string, Actor> _actors = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Effect> _effects = new(StringComparer.Ordinal);
    private long _lastTick = -1, _sequence;
    private static readonly (int Frame, int Duration)[] Tall = [(1, 10), (2, 10), (3, 10), (4, 10), (0, 10)];
    private static readonly (int Frame, int Duration)[] Long = [(1, 3), (2, 3), (0, 4), (3, 4), (0, 4), (3, 4), (0, 4)];

    public IReadOnlyList<GrassFieldPose> Sample(TraversalSession session)
    {
        var world = session.Snapshot;
        var events = session.Events;
        var samples = new List<GrassActorSample>();
        var player = events?.MovementPoses.FirstOrDefault(p => p.ObjectId == "PLAYER");
        Add("PLAYER", new(world.Map, world.X, world.Y), player, !session.IsPlayerHidden,
            world.Phase is "Walking" or "Transition");

        // Active actors include those retained by a script across a connected edge.
        // Their identities stay in the home map even when their feet are on another map.
        foreach (var actor in session.Actors)
        {
            var pose = events?.MovementPoses.FirstOrDefault(p => p.ObjectId == actor.LocalId);
            if (pose is null && events?.IsActive != true)
                pose = session.AmbientActorPose(actor.LocalId);
            Add(actor.Map + ":" + actor.LocalId, new(actor.Map, actor.X, actor.Y), pose, !actor.IsInvisible);
        }

        return Sample(world.Tick, samples, position =>
        {
            var change = session.MetatileChanges.FirstOrDefault(c => c.Position == position);
            var map = session.Catalogue.Find(position.Map);
            return change is null ? map?.Cell(position.X, position.Y)?.Behavior
                : map?.Metatiles?.GetValueOrDefault(change.MetatileId)?.Behavior;
        });

        void Add(string id, MapFramePoint standing, TimedMovementPose? pose, bool visible, bool walking = false)
        {
            if (!visible) return;
            var point = pose?.To ?? standing;
            if (WorldConnectionCoordinates.Resolve(session.Catalogue, point.Map, point.X, point.Y) is not { } cell)
                return;
            samples.Add(new(id, cell.ToPersistentCoordinates(),
                Walking: walking || pose?.Command.StartsWith("walk", StringComparison.Ordinal) == true));
        }
    }

    public IReadOnlyList<GrassFieldPose> Sample(long tick, IReadOnlyList<GrassActorSample> samples,
        Func<MapPosition, int?> behaviorAt)
    {
        if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(behaviorAt);
        if (samples.Select(s => s.ActorId).Distinct(StringComparer.Ordinal).Count() != samples.Count)
            throw new ArgumentException("Each visible object needs one map-qualified identity.", nameof(samples));
        if (tick < _lastTick) { _actors.Clear(); _effects.Clear(); }
        _lastTick = tick;
        var visible = samples.Where(s => s.Visible).ToDictionary(s => s.ActorId, StringComparer.Ordinal);
        foreach (string id in _actors.Keys.Where(k => !visible.ContainsKey(k)).ToArray()) _actors.Remove(id);
        foreach (var sample in visible.Values)
        {
            bool existed = _actors.TryGetValue(sample.ActorId, out var prior);
            bool moved = existed && prior!.Current != sample.Position;
            if (!existed || moved)
            {
                _actors[sample.ActorId] = new(sample.Position, moved ? prior!.Current : sample.Position);
                if (Kind(behaviorAt(sample.Position)) is { } kind)
                {
                    string id = sample.ActorId + ":grass:" + ++_sequence;
                    // Initial/spawned objects seek the last source command.
                    bool atRest = !moved || !sample.Walking;
                    _effects.Add(id, new(id, sample.ActorId, sample.Position, kind, tick, atRest));
                }
            }
        }
        var result = new List<GrassFieldPose>();
        foreach (var pair in _effects.ToArray())
        {
            var e = pair.Value;
            if (!_actors.TryGetValue(e.ActorId, out var actor) || Kind(behaviorAt(e.Position)) != e.Kind)
            { _effects.Remove(pair.Key); continue; }
            bool left = e.ActorMoved || (actor.Current != e.Position && actor.Previous != e.Position);
            var command = Command(e.Kind, tick - e.StartedTick, e.SpawnedAtRest);
            if (left && command.Ended) { _effects.Remove(pair.Key); continue; }
            if (left != e.ActorMoved) _effects[pair.Key] = e with { ActorMoved = left };
            result.Add(new(e.Id, e.ActorId, e.Position, e.Kind, command.Frame, command.Index, e.StartedTick, command.Ended));
        }
        return result;
    }

    // metatile_behavior.c explicitly also treats cycling-road pull-down as tall.
    public static SourceGrassKind? Kind(int? behavior) => behavior switch
    { 0x02 or 0xC9 => SourceGrassKind.Tall, 0x03 => SourceGrassKind.Long, _ => null };

    private static (int Frame, int Index, bool Ended) Command(SourceGrassKind kind, long elapsed, bool atRest)
    {
        var commands = kind == SourceGrassKind.Tall ? Tall : Long;
        if (atRest) elapsed += commands.Take(commands.Length - 1).Sum(c => c.Duration);
        for (int i = 0; i < commands.Length; i++)
        {
            if (elapsed < commands[i].Duration) return (commands[i].Frame, i, false);
            elapsed -= commands[i].Duration;
        }
        return (commands[^1].Frame, commands.Length - 1, true);
    }
}

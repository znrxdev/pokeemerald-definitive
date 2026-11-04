using Emerald.World;

namespace Emerald.Application;

public enum SourceGrassKind001 { Tall, Long }
public sealed record GrassActorSample001(string ActorId, MapPosition Position, bool Visible = true, bool Walking = false);
public sealed record GrassFieldPose001(string Id, string ActorId, MapPosition Position, SourceGrassKind001 Kind,
    int Frame, int AnimationCommand, long StartedTick, bool AnimationEnded);

/// <summary>
/// Ephemeral field presentation, sampled in source 60 Hz ticks. It neither
/// owns World nor attempts encounters. Source: GroundEffect_*OnGrass and
/// UpdateTall/LongGrassFieldEffect. A grass patch survives until its owning
/// actor has left both current and previous cells AND its animation has ended.
/// </summary>
public sealed class GrassFieldEffect001
{
    private sealed record Actor(MapPosition Current, MapPosition Previous);
    private sealed record Effect(string Id, string ActorId, MapPosition Position, SourceGrassKind001 Kind,
        long StartedTick, bool SpawnedAtRest, bool ActorMoved = false);
    private readonly Dictionary<string, Actor> _actors = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Effect> _effects = new(StringComparer.Ordinal);
    private long _lastTick = -1, _sequence;
    private static readonly (int Frame, int Duration)[] Tall = [(1, 10), (2, 10), (3, 10), (4, 10), (0, 10)];
    private static readonly (int Frame, int Duration)[] Long = [(1, 3), (2, 3), (0, 4), (3, 4), (0, 4), (3, 4), (0, 4)];

    public IReadOnlyList<GrassFieldPose001> Sample(long tick, IReadOnlyList<GrassActorSample001> samples,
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
        var result = new List<GrassFieldPose001>();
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
    public static SourceGrassKind001? Kind(int? behavior) => behavior switch
    { 0x02 or 0xC9 => SourceGrassKind001.Tall, 0x03 => SourceGrassKind001.Long, _ => null };

    private static (int Frame, int Index, bool Ended) Command(SourceGrassKind001 kind, long elapsed, bool atRest)
    {
        var commands = kind == SourceGrassKind001.Tall ? Tall : Long;
        if (atRest) elapsed += commands.Take(commands.Length - 1).Sum(c => c.Duration);
        for (int i = 0; i < commands.Length; i++)
        {
            if (elapsed < commands[i].Duration) return (commands[i].Frame, i, false);
            elapsed -= commands[i].Duration;
        }
        return (commands[^1].Frame, commands.Length - 1, true);
    }
}

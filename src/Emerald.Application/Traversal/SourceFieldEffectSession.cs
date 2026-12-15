using Emerald.World;

namespace Emerald.Application;

public sealed record SourceEmotePose(string ExecutionId, string Map, string ObjectId, long StartTick, int Age, int OffsetY);

internal sealed class SourceFieldEffectSession(WorldState world, NativeObjectRegistry objects) : IEventEmotes
{
    private readonly List<(SourceEmotePose Pose, NativeNpcState? Owner)> _poses = [];
    private int _signals;
    private long _tick;

    // Ocultar o sustituir al actor puede ocurrir después del avance del reloj.
    // Consultar la presentación nunca adelanta ni termina la simulación.
    public IReadOnlyList<SourceEmotePose> Poses => _poses.Count == 0 ? [] :
        _poses.Where(IsVisible).Select(entry => entry.Pose).ToArray();

    public void Show(string executionId, string actor, string expression)
    {
        if (expression != "exclamation")
            throw new NotSupportedException($"Unsupported expression '{expression}' for actor '{actor}'.");
        if (!Start(executionId, world.CurrentMap, actor))
            throw new InvalidOperationException($"Emote actor '{actor}' is missing or hidden on '{world.CurrentMap}'.");
    }

    public bool IsActive(string executionId, string actor)
    {
        foreach (var (pose, _) in _poses)
            if (pose.ExecutionId == executionId && pose.ObjectId == actor)
                return true;
        return false;
    }

    public void Tick(long tick, IReadOnlyList<ScheduledMovementSignal> signals)
    {
        _tick = tick;
        for (; _signals < signals.Count; _signals++)
        {
            var signal = signals[_signals];
            if (signal is { Kind: "StepStarted", Command: "emote_exclamation_mark" })
                Start(signal.ExecutionId, signal.Position.Map, signal.ObjectId);
        }

        for (int i = _poses.Count - 1; i >= 0; i--)
        {
            var (pose, owner) = _poses[i];
            if (_tick - pose.StartTick >= SourceSceneRules066.ExclamationTicks || !IsVisible(_poses[i]))
            {
                _poses.RemoveAt(i);
                continue;
            }
            int age = (int)(tick - pose.StartTick);
            if (age != pose.Age)
                _poses[i] = (pose with { Age = age, OffsetY = Offset(age) }, owner);
        }
    }

    private bool Start(string execution, string map, string actor)
    {
        var pose = new SourceEmotePose(execution, map, actor, _tick, 0, Offset(0));
        var owner = actor == "PLAYER" ? null : objects.FindScoped002(map, actor);
        if (!IsVisible((pose, owner))) return false;
        // Una reacción repetida reinicia el mismo globo.
        _poses.RemoveAll(p => p.Pose.Map == map && p.Pose.ObjectId == actor);
        _poses.Add((pose, owner));
        return true;
    }

    private bool IsVisible((SourceEmotePose Pose, NativeNpcState? Owner) entry)
    {
        var (pose, owner) = entry;
        if (pose.Map != world.CurrentMap) return false;
        if (pose.ObjectId == "PLAYER") return !world.IsPlayerHidden;
        return owner is { IsInvisible: false } && objects.FindScoped002(pose.Map, pose.ObjectId) == owner;
    }

    private static int Offset(int age)
    {
        int offset = 0, velocity = SourceSceneRules066.InitialVelocity;
        for (int n = 0; n <= age && (n == 0 || offset != 0); n++)
        {
            offset += velocity;
            velocity++;
        }
        return offset;
    }

    public void Cancel(string execution) => _poses.RemoveAll(p => p.Pose.ExecutionId == execution);
}

using Emerald.Content;
using Emerald.World;

namespace Emerald.Application;

/// <summary>Field camera center in map tiles, independent of the gameplay position.</summary>
public readonly record struct CinematicCameraPoint(string Map, float X, float Y)
{
    public string? SubjectGraphics { get; init; }
    public Facing SubjectFacing { get; init; }
}

internal sealed class CinematicCameraSession(
    WorldState world, NativeObjectRegistry objects, NativeMovementScheduler movement) : IEventCamera
{
    private sealed record ActorTarget(string Id, NativeNpcState? Instance);
    private sealed record Shot(string Owner, CinematicCameraPoint From, CinematicCameraPoint To,
        long Start, int Duration, ActorTarget? Actor, bool Follow);

    private long _tick;
    private Shot? _shot;

    public void ObserveTick(long tick)
    {
        _tick = tick;
        DiscardUnavailableTarget();
    }

    public void DiscardUnavailableTarget()
    {
        if (_shot is { } shot && !IsAvailable(shot))
            _shot = null;
    }

    public void Move(string execution, int x, int y, int durationTicks, string expectedMap, string? subjectGraphics = null)
    {
        var map = world.CurrentMap;
        bool valid = expectedMap.Length == 0
            ? WorldConnectionCoordinates.Resolve(world.Maps, map, x, y) is not null
            : OnConnectedMap(map, expectedMap, x, y);
        if (!valid)
            throw new InvalidOperationException($"Camera destination ({x}, {y}) is outside the available map or named connected map.");
        Start(execution, new(map, x, y) { SubjectGraphics = subjectGraphics }, durationTicks, null, false);
    }

    private bool OnConnectedMap(string root, string destination, int x, int y)
    {
        if (world.Maps.Find(destination) is not { } target || world.Maps.Find(root) is null ||
            !ConnectedMapLayout.Place(world.Maps, root).TryGetValue(destination, out var origin))
            return false;
        // Layout origins are pixel offsets. The cinematic point stays in the root map's tile frame.
        long localX = (long)x - origin.X / 16;
        long localY = (long)y - origin.Y / 16;
        return localX >= 0 && localX < target.Width && localY >= 0 && localY < target.Height;
    }

    public void Focus(string execution, string actor, int durationTicks, bool follow)
    {
        var map = world.CurrentMap;
        var target = new ActorTarget(actor, actor == "PLAYER" ? null : objects.FindScoped(map, actor));
        if (!IsVisible(map, target))
            throw new InvalidOperationException($"Camera actor '{actor}' is unavailable on '{map}'.");
        Start(execution, ActorPoint(map, target, execution, 0), durationTicks, target, follow);
    }

    public bool IsMoving(string execution) => _shot is { } shot && shot.Owner == execution &&
        IsAvailable(shot) && _tick - shot.Start < shot.Duration;

    public void Restore(string execution)
    {
        if (_shot?.Owner == execution)
            _shot = null;
    }

    public CinematicCameraPoint? Sample(float fraction)
    {
        if (_shot is not { } shot || !IsAvailable(shot))
            return null;

        var point = shot.Follow && shot.Actor is { } actor
            ? ActorPoint(shot.To.Map, actor, shot.Owner, fraction)
            : shot.To;
        float progress = shot.Duration == 0 ? 1 :
            Math.Clamp((_tick - shot.Start + fraction) / shot.Duration, 0, 1);
        return Interpolate(shot.From, point, progress);
    }

    private void Start(string execution, CinematicCameraPoint to, int duration, ActorTarget? actor, bool follow)
    {
        if (duration is < 0 or > CameraMoveAction.MaxDurationTicks)
            throw new ArgumentOutOfRangeException(nameof(duration));
        if (_shot is { } shot && shot.Owner != execution)
            throw new InvalidOperationException("Another event owns the camera.");

        var from = Sample(0) ?? ActorPoint(to.Map, new("PLAYER", null), execution, 0);
        if (to.SubjectGraphics is not null)
        {
            float dx = to.X - from.X, dy = to.Y - from.Y;
            Facing facing = dx == 0 && dy == 0 ? from.SubjectFacing
                : Math.Abs(dx) > Math.Abs(dy) ? dx < 0 ? Facing.Left : Facing.Right
                : dy < 0 ? Facing.Up : Facing.Down;
            to = to with { SubjectFacing = facing };
        }
        _shot = new(execution, from, to, _tick, duration, actor, follow);
    }

    private bool IsAvailable(Shot shot) => world.CurrentMap == shot.To.Map &&
        (shot.Actor is null || IsVisible(shot.To.Map, shot.Actor));

    private bool IsVisible(string map, ActorTarget target) => target.Id == "PLAYER"
        ? !world.IsPlayerHidden
        : target.Instance is { IsInvisible: false } actor &&
            ReferenceEquals(actor, objects.FindScoped(map, target.Id));

    private CinematicCameraPoint ActorPoint(string map, ActorTarget actor, string execution, float fraction)
    {
        var pose = movement.PoseFor(actor.Id);
        if (pose is { DurationTicks: > 0 } && pose.ExecutionId == execution &&
            pose.From.Map == map && pose.To.Map == map)
        {
            float progress = Math.Clamp((pose.ElapsedTicks + fraction) / pose.DurationTicks, 0, 1);
            return Interpolate(new(map, pose.From.X, pose.From.Y), new(map, pose.To.X, pose.To.Y), progress);
        }
        return actor.Instance is { } npc ? new(map, npc.X, npc.Y) : new(map, world.Position.X, world.Position.Y);
    }

    private static CinematicCameraPoint Interpolate(CinematicCameraPoint from, CinematicCameraPoint to, float progress) =>
        to with { X = from.X + (to.X - from.X) * progress, Y = from.Y + (to.Y - from.Y) * progress };
}

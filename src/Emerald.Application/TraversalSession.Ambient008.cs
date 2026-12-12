using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private sealed record AmbientWalk(MapPosition From, MapPosition To, long Started, long? NextStep);
    private readonly Dictionary<string, AmbientWalk> _ambientWalks008 = new(StringComparer.Ordinal);
    private long _ambientEntry008;
    private long _authoredAmbientTick;

    public TimedMovementPose? AmbientActorPose008(string localId)
    {
        if (!IsAmbientActorWalking(localId) || _objects.Find(localId) is not { } actor)
            return null;
        var walk = _ambientWalks008[localId];
        if (actor.Position != walk.To)
            return null;
        return new("ambient", localId, localId, walk.From, walk.To, actor.Facing, "walk_ambient",
            checked((int)(_tick - walk.Started)), WalkTicks, 0);
    }

    private bool IsAmbientActorWalking(string localId) =>
        _ambientWalks008.TryGetValue(localId, out var walk) && walk.From != walk.To && _tick - walk.Started < WalkTicks;

    private void ReleaseSettledAmbientOrigins()
    {
        foreach (var (localId, walk) in _ambientWalks008)
            if (walk.From != walk.To && _tick - walk.Started == WalkTicks)
                _world.SetDynamicObjectStepOrigin($"{walk.From.Map}:{localId}", null);
    }

    private void AdvanceAmbientActors()
    {
        if (!IsCampaign || SurfOwnsInput002 ||
            Events is { IsActive: true } or { RequiresNeutralInput: true } ||
            Events?.Menus001?.IsOpen == true ||
            _lifecycle?.Snapshot.InputLocked == true || _warpNeutral)
            return;

        var map = Catalogue.Find(_world.CurrentMap)!;
        bool authored = map.AuthoredPackageId is not null;
        if (authored && _remaining > 0 && _from.Map != map.Id)
            return;
        AdvanceAmbientWalks008(authored);
        AdvanceAmbientFacing002(map);
    }

    private void AdvanceAmbientWalks008(bool authored)
    {
        // Legacy actors retain their established cadence. Authored wanderers use the
        // source direction table and medium pauses on the campaign random stream.
        long now = authored ? ++_authoredAmbientTick : _tick;
        int index = 0;
        foreach (var actor in _objects.ActiveObjects)
        {
            bool sequence = authored && SourceNpcFacing002.IsWalkSequence(actor.MovementType);
            bool legacyLookAround = !authored && actor.MovementType == "MOVEMENT_TYPE_LOOK_AROUND";
            if (actor.IsInvisible || actor.MovementLocked || actor.Definition.Map != _world.CurrentMap ||
                (!SourceNpcFacing002.IsWander(actor.MovementType) && !sequence && !legacyLookAround))
                continue;
            if (!SourceNpcFacing002.InView(actor.X, actor.Y, _world.Position.X, _world.Position.Y) &&
                !SourceNpcFacing002.InView(actor.Definition.X, actor.Definition.Y, _world.Position.X, _world.Position.Y))
                continue;
            string id = actor.Definition.LocalId;
            int offset = index++ * 16;
            var from = actor.Position;
            _ambientWalks008.TryGetValue(id, out var prior);
            bool drawsDirection = authored && !sequence;
            if (drawsDirection && prior?.NextStep is null)
            {
                if (!IsAmbientActorWalking(id))
                    _ambientWalks008[id] = new(from, from, _tick, now + SourceNpcFacing002.MediumDelay(GameState.Random.Next16()));
                continue;
            }
            long next = prior?.NextStep ?? (sequence ? now : _ambientEntry008 + 64 + offset);
            if (now < next)
                continue;
            ushort? direction = drawsDirection ? GameState.Random.Next16() : null;
            bool moved = actor.Tick(_world, _remaining > 0 ? _from : null, direction);
            if (authored && moved)
                _world.SetDynamicObjectStepOrigin($"{from.Map}:{id}", from);
            long? nextStep;
            if (sequence)
                nextStep = now + WalkTicks + 1;
            else if (drawsDirection)
                nextStep = moved ? null : now + SourceNpcFacing002.MediumDelay(GameState.Random.Next16());
            else
                nextStep = now + 32 * (1 + ((actor.AcceptedMoves + offset / 16) % 4)) + (moved ? WalkTicks : 0);
            _ambientWalks008[id] = new(from, actor.Position, _tick, nextStep);
        }
    }
}

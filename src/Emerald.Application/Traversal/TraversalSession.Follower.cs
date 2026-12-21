using Emerald.Core;
using Emerald.World;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application;

public readonly record struct FollowerPose(MapPosition From, MapPosition To, Facing Facing, bool Jumping = false);

public sealed partial class TraversalSession
{
    public const int FollowerReactionTicks = 16;
    private uint? _followerPersonality;
    private FollowerPose? _followerPose;
    private MapPosition _followerLeader;
    private Facing _lastPlayerStepFacing;
    private bool _lastPlayerStepWasJump;
    private long _followerReactionUntil;
    private Func<PartyPokemon, bool>? _canPresentFollower;

    private PartyPokemon? FollowerMember => _followerPersonality is { } personality
        ? Party.Slots.FirstOrDefault(member => member?.Personality == personality && member.Origin005?.IsEgg != true)
        : null;

    public uint? FollowerPersonality => FollowerMember?.Personality;

    public (PartyPokemon Member, FollowerPose Pose)? Follower =>
        _followerPose is { } pose && FollowerMember is { IsFainted: false } member &&
        _world.Position == _followerLeader && !FollowerIsSuppressed()
            ? (member, pose)
            : null;
    public int FollowerReactionElapsed => _followerReactionUntil > _tick
        ? FollowerReactionTicks - (int)(_followerReactionUntil - _tick) + 1
        : 0;

    public void ConfigureFollowerMenu(Func<PartyPokemon, bool> canPresent)
    {
        _canPresentFollower = canPresent;
        if (Events?.Menus is not { } menu) return;
        menu.FollowerAction = member => member.Personality == FollowerPersonality ? "STOP FOLLOW"
            : member is { IsFainted: false } && member.Origin005?.IsEgg != true && canPresent(member) ? "FOLLOW" : null;
        menu.SelectFollower = member => SetFollower(member.Personality == FollowerPersonality ? null : member.Personality);
    }

    internal void SetFollower(uint? personality)
    {
        if (personality is { } id &&
            !Party.Slots.Any(member => member?.Personality == id && member.Origin005?.IsEgg != true))
            throw new InvalidDataException("A follower must be a non-egg member of the party.");
        _followerPersonality = personality;
        ClearFollowerTrail();
    }

    private void ClearFollowerTrail()
    {
        _followerPose = null;
        _followerReactionUntil = 0;
    }

    private bool CanFollowOnFoot() => FollowerMember is { IsFainted: false } && !FollowerIsSuppressed();

    private bool FollowerIsSuppressed() =>
        MountedBike is not null || IsSurfing || SurfOwnsInput || EvolutionOwnsInput || RecoveryOwnsInput ||
        WildOwnsInput || _world.IsPlayerHidden || _warpTicks > 0 || _warpNeutral ||
        Truck?.Snapshot.InputLocked == true ||
        // A queued map callback never hides the companion on its own. A
        // cutscene will take event ownership separately if it starts.
        Events is { IsActive: true } or { RequiresNeutralInput: true };

    private bool CanSeedFollowerAt(MapPosition position) =>
        _world.EffectiveCell(position.Map, position.X, position.Y) is { Collision: 0 } cell &&
        (TerrainRules.SupportsWalking(cell) ||
            (_warpResources is not null && WorldWarpResolver.IsSupported(cell.Behavior) &&
                WorldWarpResolver.Find(Catalogue.Find(position.Map)!, position.X, position.Y, cell.Elevation) >= 0)) &&
        !_objects.IsOccupied(position.Map, position.X, position.Y);

    private void StartFollowerStep()
    {
        if (_followerPose is not { } pose || _followerLeader != _from || !IsFollowerFootStep() || !CanFollowOnFoot())
        {
            ClearFollowerTrail();
            return;
        }

        // The follower traverses the previous accepted step. If the player
        // doubles back, both actors swap cells using the same step clock.
        _followerReactionUntil = 0;
        _followerPose = new(pose.To, _from, _lastPlayerStepFacing, _lastPlayerStepWasJump);
        _followerLeader = _to;
    }

    private void FinishFollowerStep()
    {
        if (!IsFollowerFootStep() || !CanFollowOnFoot() || (_followerPose is null && !CanSeedFollowerAt(_from)))
        {
            ClearFollowerTrail();
            return;
        }
        _followerPose = new(_from, _from, _followerPose?.Facing ?? _world.Facing);
        _followerLeader = _to;
        _lastPlayerStepFacing = _world.Facing;
        _lastPlayerStepWasJump = _movementPhase == MovementPhase.LedgeJump;
    }

    private bool IsFollowerFootStep() => _movementPhase is
        MovementPhase.Walking or MovementPhase.Transition or MovementPhase.LedgeJump;

    private bool TryReactWithFollower()
    {
        if (Follower is not { } follower || _canPresentFollower?.Invoke(follower.Member) == false) return false;

        var position = _world.Position;
        var facing = _world.Facing;
        int x = position.X + (facing == Facing.Right ? 1 : facing == Facing.Left ? -1 : 0);
        int y = position.Y + (facing == Facing.Down ? 1 : facing == Facing.Up ? -1 : 0);
        if (WorldConnectionCoordinates.Resolve(Catalogue, position.Map, x, y) != (MapFramePoint)follower.Pose.To)
            return false;

        _followerPose = follower.Pose with { Facing = TerrainRules.Opposite(facing) };
        _followerReactionUntil = _tick + FollowerReactionTicks;
        return true;
    }
}

using Emerald.Core;
using Emerald.World;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application;

public readonly record struct FollowerPose(MapPosition From, MapPosition To, Facing Facing);

public sealed partial class TraversalSession
{
    private uint? _followerPersonality;
    private FollowerPose? _followerPose;
    private Facing _lastPlayerStepFacing;

    private PartyPokemon? FollowerMember => _followerPersonality is { } personality
        ? Party.Slots.FirstOrDefault(member => member?.Personality == personality && member.Origin005?.IsEgg != true)
        : null;

    public uint? FollowerPersonality => FollowerMember?.Personality;

    public (PartyPokemon Member, FollowerPose Pose)? Follower =>
        _followerPose is { } pose && FollowerMember is { IsFainted: false } member &&
        !FollowerIsSuppressed() && CanFollowerStand(pose.To) && (pose.From == pose.To || CanFollowerStand(pose.From))
            ? (member, pose)
            : null;

    public void ConfigureFollowerMenu(Func<PartyPokemon, bool> canPresent)
    {
        if (Events?.Menus001 is not { } menu) return;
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
        _followerPose = null;
    }

    private bool CanFollowOnFoot() => FollowerMember is { IsFainted: false } && !FollowerIsSuppressed();

    private bool FollowerIsSuppressed() =>
        IsSurfing002 || SurfOwnsInput002 || EvolutionOwnsInput105 || RecoveryOwnsInput ||
        WildOwnsInput || _world.IsPlayerHidden || _warpTicks > 0 || _warpNeutral ||
        Truck?.Snapshot.InputLocked == true || _lifecycle?.Snapshot.InputLocked == true ||
        Events is { IsActive: true } or { RequiresNeutralInput: true };

    private bool CanFollowerStand(MapPosition position) =>
        _world.EffectiveCell(position.Map, position.X, position.Y) is { Collision: 0 } cell &&
        TerrainRules.SupportedWalkBehavior(cell.Behavior) &&
        !_objects.IsOccupied(position.Map, position.X, position.Y);

    private void StartFollowerStep()
    {
        if (_followerPose is not { } pose) return;
        // The leader can double back or be moved by a scene. Re-anchor on the
        // next completed step instead of inventing a route through the world.
        if (_phase is not ("Walking" or "Transition") || !CanFollowOnFoot() ||
            _to == pose.To || !CanFollowerStand(_from) || !CanFollowerStand(pose.To))
        {
            _followerPose = null;
            return;
        }
        _followerPose = new(pose.To, _from, _lastPlayerStepFacing);
    }

    private void FinishFollowerStep()
    {
        if (_phase is not ("Walking" or "Transition") || !CanFollowOnFoot() || !CanFollowerStand(_from))
        {
            _followerPose = null;
            return;
        }
        _followerPose = new(_from, _from, _followerPose?.Facing ?? _world.Facing);
        _lastPlayerStepFacing = _world.Facing;
    }
}

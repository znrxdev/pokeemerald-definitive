using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private sealed record AmbientWalk(MapPosition From, MapPosition To, long Started, long NextStep);
    private readonly Dictionary<string,AmbientWalk> _ambientWalks008 = new(StringComparer.Ordinal);
    private long _ambientEntry008;

    public TimedMovementPose? AmbientActorPose008(string localId)
    {
        if (!_ambientWalks008.TryGetValue(localId,out var walk) || walk.From==walk.To ||
            _tick-walk.Started>=WalkTicks || _objects.Find(localId) is not {} actor)
            return null;
        return new("ambient",localId,localId,walk.From,walk.To,actor.Facing,"walk_ambient",
            checked((int)(_tick-walk.Started)),WalkTicks,0);
    }

    private void AdvanceAmbientWalks008()
    {
        if (!IsCampaign ||
            Events is { IsActive:true } or { RequiresNeutralInput:true } ||
            Events?.Menus001?.IsOpen==true ||
            _lifecycle?.Snapshot.InputLocked==true || _warpNeutral)
            return;

        // Reuse the established deterministic idle scheduler and its medium pauses.
        // Trainer-facing callbacks retain their separate, source-verified RNG contract.
        int index=0;
        foreach (var actor in _objects.ActiveObjects)
        {
            if ((!SourceNpcFacing002.IsWander(actor.MovementType)&&actor.MovementType!="MOVEMENT_TYPE_LOOK_AROUND") ||
                actor.IsInvisible) continue;
            if(!SourceNpcFacing002.InView(actor.X,actor.Y,_world.Position.X,_world.Position.Y)&&
                !SourceNpcFacing002.InView(actor.Definition.X,actor.Definition.Y,_world.Position.X,_world.Position.Y))continue;
            string id = actor.Definition.LocalId;
            int offset=index++*16;
            long next=_ambientWalks008.TryGetValue(id,out var prior)?prior.NextStep:_ambientEntry008+64+offset;
            if(_tick<next)continue;
            var from = actor.Position;
            bool moved=actor.Tick(_world,_remaining>0?_from:null);
            int pause=32*(1+((actor.AcceptedMoves+offset/16)%4));
            _ambientWalks008[id]=new(from,actor.Position,_tick,_tick+pause+(moved?WalkTicks:0));
        }
    }
}

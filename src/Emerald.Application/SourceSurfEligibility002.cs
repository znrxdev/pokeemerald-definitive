using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed record SurfEligibility002(int PartySlot,string Reason)
{
    public bool Allowed=>PartySlot>=0 && PartySlot<PartyState.MaxPartySize;
}

/// <summary>Read-only field preflight. The active Application party owns the
/// learned move; the source badge flag owns the field permission.</summary>
internal static class SourceSurfEligibility002
{
    internal static int FindMember(PartyState party)
    {
        for(int slot=0;slot<PartyState.MaxPartySize;slot++)
        {
            if(party.Slots[slot] is not {} member) break;
            if(member.Origin005?.IsEgg!=true && member.Moves.Any(m=>m.MoveId==SourceSurfRules002.Move))
                return slot;
        }
        return PartyState.MaxPartySize;
    }

    internal static SurfEligibility002 Inspect(WorldState world,PartyState party)
    {
        SurfEligibility002 Reject(string reason)=>new(PartyState.MaxPartySize,reason);
        if(world.IsSurfing002) return Reject("AlreadySurfing");
        if(!world.HasFlag(SourceSurfRules002.Badge)) return Reject("FieldMoveBadgeRequired");
        int slot=FindMember(party);
        if(slot==PartyState.MaxPartySize) return Reject("NoPartyMemberKnowsSurf");
        int x=world.Position.X+(world.Facing==Facing.Left?-1:world.Facing==Facing.Right?1:0);
        int y=world.Position.Y+(world.Facing==Facing.Up?-1:world.Facing==Facing.Down?1:0);
        var target=WorldConnectionCoordinates002.Resolve(world.Maps,world.CurrentMap,x,y);
        if(target is null || world.EffectiveCell(world.CurrentMap,world.Position.X,world.Position.Y) is not {} source ||
            world.EffectiveCell(target.Value.Map,target.Value.X,target.Value.Y) is not {} destination)
            return Reject("NoSurfableDestination");
        var collision=SourceSurfRules002.Check(source,destination,world.Facing,world.Elevation,WorldTravelMode002.EnteringSurf);
        if(collision!=WorldMovementBlockReason.None) return Reject("SurfTerrain:"+collision);
        if(world.DynamicObjects.Any(o=>o.Visible && o.Map==target.Value.Map && o.X==target.Value.X && o.Y==target.Value.Y) ||
            world.Maps.Find(target.Value.Map)!.Objects.Any(o=>o.X==target.Value.X && o.Y==target.Value.Y &&
                world.IsSourceObjectVisible(target.Value.Map,o.LocalId) && (o.Flag=="0" || !world.HasFlag(o.Flag))))
            return Reject("SurfDestinationOccupied");
        using var header=System.Text.Json.JsonDocument.Parse(world.Maps.Find(world.CurrentMap)!.OriginalHeaderJson);
        if(!header.RootElement.TryGetProperty("map_type", out var mapType) ||
           mapType.GetString() is not ("MAP_TYPE_TOWN" or "MAP_TYPE_CITY" or "MAP_TYPE_ROUTE"))
            return Reject("IndoorFieldMoveBannerUnavailable");
        return new(slot,"SourceFieldRequirementsSatisfied");
    }
}

public sealed partial class TraversalSession
{
    public SurfEligibility002 InspectSurf002()
    {
        if(!IsCampaign || FieldInputBlocked() || Events?.IsActive==true || Events?.RequiresNeutralInput==true ||
            Events?.Menus001?.IsOpen==true)
            return new(PartyState.MaxPartySize,"FieldControlsUnavailable");
        return SourceSurfEligibility002.Inspect(_world,Party);
    }
}

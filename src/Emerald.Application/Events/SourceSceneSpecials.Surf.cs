using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed partial class SourceSceneSpecials
{
    private (string Owner,int Slot,uint Personality)? _surfMember;
    internal Action<string,int>? SurfRequested {get;set;}

    private int CheckSurfParty()
    {
        int slot=SourceSurfEligibility.FindMember(state.Party);
        if(slot<PartyState.MaxPartySize)world.SetVar("VAR_0x8004",(ushort)state.Party.Slots[slot]!.Pokemon.Species);
        return slot;
    }
    private bool ExecuteSurf(string execution,string special)
    {
        int slot=world.GetVar("VAR_RESULT");
        if(special is "BufferSurfMember002" or "BindSurfMember002")
        {
            if(slot<0 || slot>=PartyState.MaxPartySize || state.Party.Slots[slot] is not {} member ||
                !member.Moves.Any(m=>m.MoveId==SourceSurfRules002.Move))
                throw new InvalidOperationException("The source Surf party result is stale.");
            if(special=="BufferSurfMember002")world.SetTextVariable("STR_VAR_1",member.Nickname??SpeciesCatalog.Get(member.Pokemon.Species).Name);
            else _surfMember=(execution,slot,member.Personality);
            return true;
        }
        if(special!="UseSurf002")throw new NotSupportedException(special);
        if(_surfMember is not {} selected || selected.Owner!=execution ||
            state.Party.Slots[selected.Slot]?.Personality!=selected.Personality)
            throw new InvalidOperationException("The selected Surf member changed during the dialogue.");
        (SurfRequested??throw new InvalidOperationException("The field traversal owner is not bound."))(execution,selected.Slot);
        _surfMember=null;
        return true;
    }
    internal void ReleaseSurfMember(string owner)
    {
        if(_surfMember?.Owner==owner)_surfMember=null;
    }
}

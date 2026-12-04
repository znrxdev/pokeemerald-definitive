using Emerald.Core;
namespace Emerald.Battle;
public sealed partial class BattleState
{
    public bool CanSelectDoublesSwitch067(int actor,uint personality)
    {
        if(!IsDoubleBattle||Status!=BattleStatus.AwaitingAction||RequiresDoublesReplacements)return false;
        try{PrepareDoublesSwitches067([new(actor,personality)]);return true;}
        catch(ArgumentException){return false;}
        catch(NotSupportedException){return false;}
    }
    private IReadOnlyList<(int Actor,PartyPokemon Member)> PrepareDoublesSwitches067(IReadOnlyList<DoublesReplacementChoice067> switches)
    {
        if(switches.Count==0)return [];
        if(switches.Select(s=>s.Personality).Distinct().Count()!=switches.Count)throw new ArgumentException("A reserve cannot fill two positions.");
        // Explicit ordinary profile. Trapping, switch-out abilities and entry KO
        // continuation require their own source phases, never an approximation.
        var incoming=new List<(int Actor,PartyPokemon Member)>();var proposed=(BattleParticipant067[])_participants.Clone();
        foreach(var choice in switches.OrderBy(s=>s.Actor))
        {
            CheckBattler(choice.Actor);
            if(_participants[choice.Actor].Hp==0)throw new ArgumentException("A voluntary switch needs a living actor.");
            if (RequiredMove(_participants[choice.Actor]) == MoveId.Bide)
                throw new ArgumentException("Bide prevents voluntary switching.");
            if (_participants[choice.Actor].Volatile.RechargeMove is not null)
                throw new ArgumentException("The current battler must recharge before switching.");
            if (BindingBlocksSwitch067(_participants[choice.Actor]))
                throw new ArgumentException("Binding prevents this voluntary switch.");
            var member=_doublesReserves[choice.Actor&1].SingleOrDefault(p=>p.Personality==choice.Personality&&!p.IsFainted)??throw new ArgumentException("Select a healthy reserve on the correct side.");
            _=SourceTurnOrderRules067.Parameter(member.HeldItem);
            proposed[choice.Actor]=CreateBattleParticipant(choice.Actor,member);PreflightEntry067(proposed,[choice.Actor]);incoming.Add((choice.Actor,member));
            ApplyEntryHazards067(choice.Actor,proposed[choice.Actor],projectHpOnly:true);
        }
        if(_participants.Concat(proposed).Any(p=>p.Hp>0&&!SourceEntryRules067.SupportsOrdinarySwitchAbility067(p.Pokemon.AbilityId)))throw new NotSupportedException("Unreviewed trapping, suppression or switch-out ability context.");
        foreach(int side in Enumerable.Range(0,2).Where(side=>!proposed.Where((p,id)=>(id&1)==side).Any(p=>p.Hp>0)))
        {
            var queued=switches.Select(s=>s.Personality).ToHashSet();
            var pool=_doublesReserves[side].Where(p=>!p.IsFainted&&!queued.Contains(p.Personality)).Concat(switches.Where(s=>(s.Actor&1)==side).Select(s=>_participants[s.Actor].Export()));
            if(pool.Any(p=>!SourceEntryRules067.SupportsOrdinarySwitchAbility067(p.Pokemon.AbilityId)))throw new NotSupportedException("Immediate replacement ability pool is outside the reviewed continuation profile; no choices committed.");
        }
        return incoming.AsReadOnly();
    }
}

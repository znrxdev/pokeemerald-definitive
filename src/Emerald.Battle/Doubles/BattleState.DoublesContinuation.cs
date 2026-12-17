using Emerald.Core;
namespace Emerald.Battle;
public sealed partial class BattleState
{
    private sealed record DoublesContinuation(List<(int Actor,PartyPokemon Member)> Incoming,List<DoublesMoveChoice> Pending,HashSet<int> Acted,List<DoublesAction> Results,List<DoublesResidual> Residuals,List<DoublesSwitchEvent> Switches,int[] Alive)
    {
        public Sfc32State? SavedRandom {get;set;}
    }
    private DoublesContinuation? _suspendedDoubles;
    public bool IsCommittedDoublesReserve(uint personality)=>_suspendedDoubles?.Incoming.Any(c=>c.Member.Personality==personality)==true;
    public bool HasSuspendedDoublesTurn=>_suspendedDoubles is not null;
    private bool NeedsImmediateDoublesReplacement()=>Status==BattleStatus.AwaitingAction&&RequiresDoublesReplacements&&Enumerable.Range(0,2).Any(side=>!_participants.Where((p,id)=>(id&1)==side).Any(p=>p.Hp>0));
    public DoublesTurn ResumeDoublesTurn(ref Sfc32Random random)
    {
        RequireDoubles();var state=_suspendedDoubles??throw new InvalidOperationException("No suspended doubles turn.");
        if(state.SavedRandom!=random.Capture())throw new InvalidOperationException("Suspended turn RNG changed before resumption.");
        if(RequiresDoublesReplacements||RequiresEntryEvents)throw new InvalidOperationException("Complete replacement and entry before resuming.");
        if(Status is BattleStatus.Won or BattleStatus.Lost or BattleStatus.Draw)
        {
            _suspendedDoubles=null;
            return new(state.Results.ToArray(),Status,ParticipantSnapshots(),random.Capture(),CurrentTurnTieIndex!.Value,_nextTieIndex,state.Residuals.ToArray(),state.Switches.ToArray());
        }
        if(Status!=BattleStatus.AwaitingAction)throw new InvalidOperationException("Suspended turn has no action boundary.");
        return ContinueDoublesTurn(state,ref random);
    }
}

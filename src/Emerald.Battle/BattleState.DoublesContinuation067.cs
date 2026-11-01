using Emerald.Core;
namespace Emerald.Battle;
public sealed partial class BattleState
{
    private sealed record DoublesContinuation067(List<(int Actor,PartyPokemon Member)> Incoming,List<DoublesMoveChoice067> Pending,HashSet<int> Acted,List<DoublesAction067> Results,List<DoublesResidual067> Residuals,List<DoublesSwitchEvent067> Switches,int[] Alive)
    {
        public Sfc32State? SavedRandom {get;set;}
    }
    private DoublesContinuation067? _suspendedDoubles067;
    public bool IsCommittedDoublesReserve067(uint personality)=>_suspendedDoubles067?.Incoming.Any(c=>c.Member.Personality==personality)==true;
    public bool HasSuspendedDoublesTurn067=>_suspendedDoubles067 is not null;
    private bool NeedsImmediateDoublesReplacement067()=>Status==BattleStatus.AwaitingAction&&RequiresDoublesReplacements&&Enumerable.Range(0,2).Any(side=>!_participants.Where((p,id)=>(id&1)==side).Any(p=>p.Hp>0));
    public DoublesTurn067 ResumeDoublesTurn067(ref Sfc32Random random)
    {
        RequireDoubles();var state=_suspendedDoubles067??throw new InvalidOperationException("No suspended doubles turn.");
        if(state.SavedRandom!=random.Capture())throw new InvalidOperationException("Suspended turn RNG changed before resumption.");
        if(RequiresDoublesReplacements||RequiresEntryEvents067)throw new InvalidOperationException("Complete replacement and entry before resuming.");
        if(Status is BattleStatus.Won or BattleStatus.Lost or BattleStatus.Draw)
        {
            _suspendedDoubles067=null;
            return new(state.Results.ToArray(),Status,ParticipantSnapshots(),random.Capture(),CurrentTurnTieIndex!.Value,_nextTieIndex,state.Residuals.ToArray(),state.Switches.ToArray());
        }
        if(Status!=BattleStatus.AwaitingAction)throw new InvalidOperationException("Suspended turn has no action boundary.");
        return ContinueDoublesTurn067(state,ref random);
    }
}

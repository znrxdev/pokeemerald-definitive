using Emerald.Core;
namespace Emerald.Battle;

public sealed record DoublesReplacementChoice067(int Actor,uint Personality);

public sealed partial class BattleState
{
    // Immutable persistent member snapshots, disjoint from the active owners.
    // Replacements transfer ownership into an existing position, never a new battle.
    private readonly List<PartyPokemon>[] _doublesReserves=[[],[]];
    private void InitializeDoublesReserves(IReadOnlyList<PartyPokemon> player,IReadOnlyList<PartyPokemon> opponent)
    {
        var all=_participants.Select(p=>p.Export()).Concat(player).Concat(opponent).ToArray();
        if(player.Count>4||opponent.Count>4||all.Select(p=>p.Personality).Distinct().Count()!=all.Length)
            throw new ArgumentException("Reserve identities must be distinct and each party has at most six members.");
        foreach(var member in player.Concat(opponent))
        {
            member.Validate();foreach(var move in member.Moves)ValidateDoublesMove((MoveId)move.MoveId);
        }
        _doublesReserves[0].AddRange(player);_doublesReserves[1].AddRange(opponent);
    }
    public IReadOnlyList<PartyPokemon> DoublesReserveMembers(int side)
    {
        RequireDoubles();if(side is <0 or >1)throw new ArgumentOutOfRangeException(nameof(side));
        return _doublesReserves[side].AsReadOnly();
    }
    public IReadOnlyList<int> PendingDoublesReplacementActors()
    {
        RequireDoubles();if(Status!=BattleStatus.AwaitingAction)return [];
        // Native faint processing visits absolute battler positions in order.
        return Enumerable.Range(0,2).SelectMany(side=>Enumerable.Range(0,4)
            .Where(id=>(id&1)==side&&_participants[id].Hp==0)
            .Take(_doublesReserves[side].Count(p=>!p.IsFainted))).Order().ToArray();
    }
    public bool RequiresDoublesReplacements=>IsDoubleBattle&&PendingDoublesReplacementActors().Count>0;
    public void ReplaceDoublesFainted(IReadOnlyList<DoublesReplacementChoice067> choices)
    {
        RequireDoubles();var required=PendingDoublesReplacementActors();
        if(required.Count==0)throw new InvalidOperationException("No forced doubles replacement is pending.");
        if(choices.Count!=required.Count||!choices.Select(c=>c.Actor).Order().SequenceEqual(required)
            ||choices.Select(c=>c.Personality).Distinct().Count()!=choices.Count)
            throw new ArgumentException("Commit every required position exactly once with distinct reserves.",nameof(choices));
        var prepared=new List<(int Actor,PartyPokemon Member,BattleParticipant067 Participant)>();
        foreach(var choice in choices)
        {
            var member=_doublesReserves[choice.Actor&1].SingleOrDefault(m=>m.Personality==choice.Personality&&!m.IsFainted&&!IsCommittedDoublesReserve067(m.Personality))
                ??throw new ArgumentException("Replacement must be a usable reserve on the correct side.",nameof(choices));
            if(HasSuspendedDoublesTurn067&&!SourceEntryRules067.SupportsOrdinarySwitchAbility067(member.Pokemon.AbilityId))throw new NotSupportedException("Suspended replacement ability interactions require separate source review.");
            prepared.Add((choice.Actor,member,CreateBattleParticipant(choice.Actor,member)));
        }
        PreflightIncoming067(prepared.Select(e=>(e.Actor,e.Participant)).ToArray());
        if(_suspendedDoubles067 is{} suspended)
        {
            var proposed=(BattleParticipant067[])_participants.Clone();
            foreach(var entry in prepared)proposed[entry.Actor]=entry.Participant;
            foreach(var entry in suspended.Incoming)proposed[entry.Actor]=CreateBattleParticipant(entry.Actor,entry.Member);
            foreach(var choice in suspended.Pending)PreflightSemanticMove067(choice.Actor,choice.Move,choice.Target,proposed);
        }
        // All bilateral choices are validated before state changes. No move, PP,
        // residual, action-order selector or RNG draw occurs during this boundary.
        foreach(var entry in prepared)
        {
            _doublesReserves[entry.Actor&1].Remove(entry.Member);
            ClearBindingOnExit067(entry.Actor);
            _participants[entry.Actor]=entry.Participant;_pendingEntries.Add(entry.Actor);
        }
        _actionEpoch++;LastMessage="Forced doubles replacements committed";
    }
}

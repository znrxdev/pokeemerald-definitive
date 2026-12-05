using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Application;

/// <summary>Persists the move decisions of a party slot while its presentation owns input.</summary>
internal sealed class PartyMoveLearningSession(PartyState party, int slot, PartyPokemon member, MoveLearningSession learning)
{
    private PartyPokemon _member = member;

    public int Slot { get; } = slot;
    public MoveId? PendingMove => learning.PendingMove;

    public PartyPokemon Member => ReferenceEquals(_member, party.Slots[Slot])
        ? _member : throw new InvalidOperationException("The party slot changed while learning a move.");

    public PartyPokemon Resolve(int? replacementSlot, bool decline)
    {
        var owner = Member;
        if (PendingMove is null) throw new InvalidOperationException("No move is awaiting a decision.");
        if (decline)
        {
            learning.CancelPendingMove();
            return owner;
        }

        if (learning.Resolve(replacementSlot) == MoveLearningStatus.NeedsReplacement) return owner;
        var moves = MovePpPersistence.Learn(owner.Moves, learning.Moves);
        var updated = owner with { Moves = Array.AsReadOnly(moves) };
        party.SetSlot(Slot, updated);
        return _member = updated;
    }
}

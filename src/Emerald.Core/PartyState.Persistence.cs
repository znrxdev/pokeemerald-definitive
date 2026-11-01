namespace Emerald.Core;

public sealed partial class PartyState
{
    /// <summary>Preserves a fainted active slot after a confirmed defeat; this is
    /// restoration, not permission to select a fainted battler for a new action.</summary>
    public static PartyState FromPersistentState(PartyPokemon?[] slots, int activeSlot)
    {
        if (slots.Length != MaxPartySize || activeSlot is < -1 or >= MaxPartySize
            || activeSlot >= 0 && slots[activeSlot] is null)
            throw new InvalidDataException("Invalid persistent party slots or active identity.");
        var party = new PartyState(slots); party._activeSlot = activeSlot; return party;
    }
}

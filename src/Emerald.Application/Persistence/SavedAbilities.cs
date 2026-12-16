using Emerald.Core;

namespace Emerald.Application;

internal static class SavedAbilityMasks
{
    internal static IReadOnlyList<SavedAbilityKnowledge> Capture(TraversalSession session) =>
        Array.AsReadOnly(Capture(session.GameState.CaptureOwnedMembers()));

    internal static SavedAbilityKnowledge[] Capture(PartyPokemon[] members) =>
        members.Where(member => member.AbilitySlotMask107.HasValue)
            .OrderBy(member => member.Personality)
            .Select(member => new SavedAbilityKnowledge(member.Personality, member.AbilitySlotMask107!.Value)).ToArray();

    internal static void Restore(TraversalSession session, IReadOnlyList<SavedAbilityKnowledge> rows)
    {
        var party = session.Party.Slots.Select((member, slot) => (Member: member, Slot: slot))
            .Where(entry => entry.Member is not null).ToArray();
        var storage = session.GameState.CampaignServices?.Storage;
        var snapshot = storage?.Snapshot();
        var owned = session.GameState.CaptureOwnedMembers();
        var masks = ValidateRows(rows, owned.ToDictionary(member => member.Personality));
        foreach (var member in owned.Where(member => member.AbilitySlotMask107.HasValue && masks.ContainsKey(member.Personality)))
        {
            int compatible = EvolutionRules.CompatibleAbilitySlots(member.Pokemon.Species, member.Pokemon.AbilityId);
            int exact = member.AbilitySlot105 is { } slot ? 1 << slot : 7;
            int oldSet = member.AbilitySlotMask107!.Value & compatible & exact;
            int restored = masks[member.Personality] & compatible & exact;
            if (restored == 0 || (restored & oldSet) != restored)
                throw new InvalidDataException("Restoring ability knowledge cannot widen already known possibilities.");
        }
        var replacements = party.Where(entry => masks.ContainsKey(entry.Member!.Personality))
            .Select(entry => (entry.Slot, Member: (entry.Member! with
                { AbilitySlotMask107 = masks[entry.Member!.Personality] }).Validate())).ToArray();
        PokemonStorageSnapshot? restoredBox = snapshot is null ? null : snapshot with
        {
            Members = snapshot.Members.Select(entry => masks.TryGetValue(entry.Member.Personality, out var mask)
                ? entry with { Member = (entry.Member with { AbilitySlotMask107 = mask }).Validate() } : entry).ToArray()
        };
        // Preflight all structural PC constraints before the first shared-owner write.
        if (restoredBox is not null) _ = PokemonStorageState.FromCheckpoint(restoredBox);
        if (restoredBox is not null) storage!.RestoreInPlace(restoredBox);
        foreach (var replacement in replacements) session.Party.SetSlot(replacement.Slot, replacement.Member);
    }

    internal static Dictionary<uint, byte> ValidateRows(IReadOnlyList<SavedAbilityKnowledge> rows,
        IReadOnlyDictionary<uint, PartyPokemon> members)
    {
        if (rows is null || rows.Count == 0 || rows.Count > members.Count ||
            members.Count > PartyState.MaxPartySize + PokemonStorageRules.BoxCount * PokemonStorageRules.BoxSize)
            throw new InvalidDataException("Ability knowledge requires nonempty rows for existing owned members.");
        var result = new Dictionary<uint, byte>();
        foreach (var row in rows)
            if (row is null || !result.TryAdd(row.Personality, row.Mask) || !members.TryGetValue(row.Personality, out var member) ||
                !EvolutionRules.ValidateAbilitySlotMask(member.Pokemon.Species, member.Pokemon.AbilityId, row.Mask, member.AbilitySlot105))
                throw new InvalidDataException("Invalid, incompatible or duplicate ability knowledge row.");
        return result;
    }
}

internal static class SavedAbilitySlots
{
    internal static IReadOnlyList<SavedAbilitySlot> Capture(TraversalSession session) =>
        Array.AsReadOnly(Capture(session.GameState.CaptureOwnedMembers()));

    internal static SavedAbilitySlot[] Capture(PartyPokemon[] members) =>
        members.Where(member => member.AbilitySlot105.HasValue)
            .OrderBy(member => member.Personality)
            .Select(member => new SavedAbilitySlot(member.Personality, member.AbilitySlot105!.Value)).ToArray();

    internal static void Restore(TraversalSession session, IReadOnlyList<SavedAbilitySlot> rows)
    {
        var party = session.Party.Slots.Select((member, slot) => (Member: member, Slot: slot))
            .Where(entry => entry.Member is not null).ToArray();
        var storage = session.GameState.CampaignServices?.Storage;
        var checkpoint = storage?.Snapshot();
        var members = party.Select(entry => entry.Member!).Concat(
            checkpoint?.Members.Select(entry => entry.Member) ?? Enumerable.Empty<PartyPokemon>()).ToArray();
        if (members.Select(member => member.Personality).Distinct().Count() != members.Length)
            throw new InvalidDataException("An ability slot requires one restored identity across Party and PC.");
        var slots = ValidateRows(rows, members.ToDictionary(member => member.Personality, member => member.Pokemon));
        foreach (var member in members)
        {
            member.Validate();
            if (member.AbilitySlot105 is { } known &&
                (!slots.TryGetValue(member.Personality, out var restored) || restored != known))
                throw new InvalidDataException("Restoring ability slots cannot erase or replace existing explicit knowledge.");
        }
        var replacements = party.Where(entry => slots.ContainsKey(entry.Member!.Personality))
            .Select(entry => (entry.Slot, Member: (entry.Member! with
                { AbilitySlot105 = slots[entry.Member!.Personality] }).Validate())).ToArray();
        PokemonStorageSnapshot? restoredBox = checkpoint is null ? null : checkpoint with
        {
            Members = checkpoint.Members.Select(entry => slots.TryGetValue(entry.Member.Personality, out var slot)
                ? entry with { Member = (entry.Member with { AbilitySlot105 = slot }).Validate() } : entry).ToArray()
        };
        // Preflight the whole plan before updating the shared owners. Party IDs
        // and positions are identical, and SetSlot receives validated members.
        if (restoredBox is not null) storage!.RestoreInPlace(restoredBox);
        foreach (var replacement in replacements) session.Party.SetSlot(replacement.Slot, replacement.Member);
    }

    internal static Dictionary<uint, byte> ValidateRows(IReadOnlyList<SavedAbilitySlot> rows,
        IReadOnlyDictionary<uint, PersistentPokemon> members)
    {
        if (rows is null || rows.Count == 0 || rows.Count > members.Count)
            throw new InvalidDataException("V15 requires explicit ability-slot records for existing Pokémon.");
        var slots = new Dictionary<uint, byte>();
        foreach (var row in rows)
            if (row is null || !slots.TryAdd(row.Personality, row.Slot) ||
                !members.TryGetValue(row.Personality, out var pokemon) ||
                !EvolutionRules.ValidateAbilitySlot(pokemon.Species, pokemon.AbilityId, row.Slot))
                throw new InvalidDataException("Invalid, missing or duplicate Pokémon identity/ability-slot record.");
        return slots;
    }
}

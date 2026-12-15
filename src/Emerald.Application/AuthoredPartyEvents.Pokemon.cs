using Emerald.Battle;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed partial class AuthoredPartyEvents
{
    public int Count => state.Party.Count;

    public bool HasSpecies(ushort species) => state.Party.Slots.Any(member =>
        member is not null && member.Origin005?.IsEgg != true && (ushort)member.Pokemon.Species == species);

    public uint? ReceivedPokemon(string receipt) => world.Vars.TryGetValue(receipt, out int personality)
        ? unchecked((uint)personality) : null;

    public void BufferSpecies(EventSpeciesBinding binding)
    {
        uint? identity = ReceivedPokemon(binding.Receipt);
        // A pre-receipt save can identify a gift unambiguously only with one party member.
        if (identity is null && binding.RecoverSoleMember && Count == 1)
        {
            var only = state.Party.Slots.OfType<PartyPokemon>().Single();
            if (only.Origin005?.IsEgg != true && only.OriginalTrainerId == state.PlayerIdentity?.OriginalTrainerId)
            {
                identity = only.Personality;
                world.SetVar(binding.Receipt, unchecked((int)identity.Value));
            }
        }
        var member = state.Party.Slots.OfType<PartyPokemon>().SingleOrDefault(mon => mon.Personality == identity)
            ?? throw new InvalidOperationException("The referenced gift is not in the party.");
        world.SetTextVariable("STR_VAR_1", SpeciesCatalog.Get(member.Pokemon.Species).Name.ToUpperInvariant());
    }

    public EventPokemonNamingStatus NamePokemon(string execution, string receipt) =>
        naming.Continue(execution, ReceivedPokemon(receipt));

    public void CancelNaming(string execution) => naming.Cancel(execution);

    public bool TryGivePokemon(ushort speciesId, byte level, string receipt)
    {
        if (ReceivedPokemon(receipt).HasValue || Count >= PartyState.MaxPartySize)
            return false;

        if (world.IsFreshNewGame && (state.PlayerIdentity is null || state.IsPlayerIdentityInitializationPending))
            return false;

        var random = state.Random;
        var member = PartyAcquisition.Prepare(state, world, (SpeciesId)speciesId, level, ref random);
        PartyAcquisition.Add(state, member);
        world.SetVar(receipt, unchecked((int)member.Personality));
        state.Random = random;
        return true;
    }
}

// Keep generation on the caller's candidate RNG until it has validated any dependent encounter.
internal static class PartyAcquisition
{
    public static PartyPokemon Prepare(ApplicationGameState state, WorldState world, SpeciesId species,
        byte level, ref Sfc32Random random)
    {
        var storage = state.CampaignServices005?.Storage;
        PartyPokemon member;
        do
        {
            member = SourceProgressionRules067.CreateOrdinaryWild(species, level, ref random);
        }
        while (state.Party.Slots.Any(other => other?.Personality == member.Personality) ||
            storage?.Contains(member.Personality) == true);

        if (world.IsFreshNewGame && state.PlayerIdentity is { } owner)
        {
            ushort location = CampaignSummaryMetadata005.Instance.LocationId(world.Maps.Find(world.CurrentMap)) ?? ushort.MaxValue;
            member = (member with
            {
                OriginalTrainerId = owner.OriginalTrainerId,
                Origin005 = new(world.PlayerName, (byte)world.PlayerGender, level, location, 3, (byte)ItemId.PokeBall,
                    SpeciesCatalog.Get(species).Friendship, 0, 0, false, false),
                Pokerus = 0
            }).Validate();
        }

        return member;
    }

    public static void Add(ApplicationGameState state, PartyPokemon member)
    {
        int slot = state.Party.Add(member);
        if (state.Party.ActiveSlot < 0)
            state.Party.SelectActive(slot);
        state.CampaignServices005?.Acquisition006?.Pokedex?.RegisterCaught(member.Pokemon.Species);
    }
}

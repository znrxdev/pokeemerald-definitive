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

    public EventPokemonNamingStatus NamePokemon(string execution, string receipt) =>
        naming.Continue(execution, ReceivedPokemon(receipt));

    public void CancelNaming(string execution) => naming.Cancel(execution);

    public bool TryGivePokemon(ushort speciesId, byte level, string receipt)
    {
        if (ReceivedPokemon(receipt).HasValue || Count >= PartyState.MaxPartySize)
            return false;

        var owner = state.PlayerIdentity;
        if (world.IsFreshNewGame && owner is null)
            return false;

        var species = (SpeciesId)speciesId;
        var storage = state.CampaignServices005?.Storage;
        var random = state.Random;
        PartyPokemon member;
        do
        {
            member = SourceProgressionRules067.CreateOrdinaryWild(species, level, ref random);
        }
        while (state.Party.Slots.Any(other => other?.Personality == member.Personality) ||
            storage?.Contains(member.Personality) == true);

        if (world.IsFreshNewGame && owner is not null)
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

        int slot = state.Party.Add(member);
        if (state.Party.ActiveSlot < 0)
            state.Party.SelectActive(slot);
        state.CampaignServices005?.Acquisition006?.Pokedex?.RegisterCaught(species);

        // The saved world record is both the receipt and the stable identity of its Pokémon.
        world.SetVar(receipt, unchecked((int)member.Personality));
        state.Random = random;
        return true;
    }
}

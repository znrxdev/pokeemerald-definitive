using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal static class CampaignPokemonTrade
{
    private const ushort InGameTradeLocation = 0xFE;

    internal static bool Available(ApplicationGameState state, WorldState world, string receipt, NativeTradeOffer offer) =>
        world.IsFreshNewGame && state.PlayerIdentity is { } player && !state.IsPlayerIdentityInitializationPending &&
        state.CampaignServices?.Acquisition?.Pokedex is not null && player.OriginalTrainerId != offer.TrainerId &&
        !world.Vars.ContainsKey(receipt) && !state.OwnsPokemon(offer.Personality);

    internal static bool Eligible(ApplicationGameState state, int slot, PartyPokemon outgoing, NativeTradeOffer offer) =>
        (uint)slot < PartyState.MaxPartySize && ReferenceEquals(state.Party.Slots[slot], outgoing) &&
        outgoing.Origin005 is { IsEgg: false } && outgoing.OriginalTrainerId is { } trainer &&
        (!offer.RequireOriginalTrainer || trainer == state.PlayerIdentity?.OriginalTrainerId) &&
        outgoing.HeldItem is null && outgoing.HeldMail002 is null &&
        outgoing.Pokemon.Species == (SpeciesId)offer.RequestedSpecies &&
        outgoing.Pokemon.Level >= offer.MinimumLevel && outgoing.Pokemon.Level <= offer.MaximumLevel &&
        state.CampaignServices?.Storage.Contains(outgoing.Personality) == false &&
        !state.DayCare.Contains(outgoing.Personality);

    internal static bool TryExchange(ApplicationGameState state, WorldState world, string receipt,
        NativeTradeOffer offer, int slot, PartyPokemon outgoing)
    {
        // La confirmación puede llegar después de cambiar el equipo o mover un residente al PC.
        if (!Available(state, world, receipt, offer) || !Eligible(state, slot, outgoing, offer))
            return false;

        var incoming = Create(offer, outgoing.Pokemon.Level);
        state.Party.SetSlot(slot, incoming);
        if (state.Party.Active is null)
            state.Party.SelectActive(slot);
        state.CampaignServices!.Acquisition!.Pokedex!.RegisterCaught(incoming.Pokemon.Species);
        world.SetVar(receipt, unchecked((int)incoming.Personality));
        return true;
    }

    private static PartyPokemon Create(NativeTradeOffer offer, byte level)
    {
        var species = (SpeciesId)offer.Species;
        var data = SpeciesCatalog.Get(species);
        var moves = SourceProgressionRules.InitialMoves(species, level).Select(move =>
        {
            byte pp = MoveCatalog.Get(move).Pp;
            return new MoveState((int)move, pp, pp);
        });
        int[] iv = offer.Ivs;
        var stats = new IndividualValues((byte)iv[0], (byte)iv[1], (byte)iv[2], (byte)iv[3], (byte)iv[4], (byte)iv[5]);
        var pokemon = new PersistentPokemon(species, level, ExperienceTables.For(data.GrowthRate, level),
            (NatureId)(offer.Personality % 25), stats, new(), checked((ushort)data.Abilities[offer.AbilitySlot]));
        var member = PartyPokemon.Create(offer.Personality, pokemon, moves, heldItem: (ItemId?)offer.HeldItem) with
        {
            Nickname = offer.Nickname,
            AbilitySlot105 = offer.AbilitySlot,
            OriginalTrainerId = offer.TrainerId,
            Origin005 = new(offer.TrainerName, offer.TrainerGender, level, InGameTradeLocation, 3, (byte)ItemId.PokeBall,
                data.Friendship, 0, 0, false, false),
            Pokerus = 0
        };
        return member.Validate();
    }
}

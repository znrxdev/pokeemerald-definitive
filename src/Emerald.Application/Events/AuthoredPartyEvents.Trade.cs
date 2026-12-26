using Emerald.Content;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed partial class AuthoredPartyEvents
{
    private sealed record PendingTrade(string Execution, string Receipt, NativeTradeOffer Offer,
        PartyPokemon?[] Party, EventChoiceMenu Menu, int? SelectedSlot = null);

    private PendingTrade? _trade;

    public EventTradeResult TradePokemon(string execution, string receipt, NativeTradeOffer offer, int? selection)
    {
        if (_trade is null)
        {
            if (selection is not null || Count == 0 || !CampaignPokemonTrade.Available(state, world, receipt, offer))
                return new(EventTradeStatus.Unavailable);

            var party = state.Party.Slots.ToArray();
            var choices = party.Select((member, slot) => (member, slot))
                .Where(row => row.member is not null)
                .Select(row => new EventChoiceOption(Label(row.member!), row.slot)).ToArray();
            string requested = SpeciesCatalog.Get((SpeciesId)offer.RequestedSpecies).Name;
            string offered = SpeciesCatalog.Get((SpeciesId)offer.Species).Name;
            var menu = new EventChoiceMenu(choices, choices.Length)
            {
                Prompt = $"Trade a {requested} for\n{offer.TrainerName}'s {offered}?"
            };
            _trade = new(execution, receipt, offer, party, menu);
            return new(EventTradeStatus.Waiting, menu);
        }

        var pending = _trade;
        if (pending.Execution != execution || pending.Receipt != receipt || pending.Offer != offer)
            throw new InvalidOperationException("Another event owns the Pokémon trade.");
        if (selection is not int index)
            return new(EventTradeStatus.Waiting, pending.Menu);
        _trade = null;
        if (index == pending.Menu.CancelIndex)
            return new(EventTradeStatus.Cancelled);
        if ((uint)index >= pending.Menu.Options.Length)
            return new(EventTradeStatus.Unavailable);

        int slot = pending.SelectedSlot ?? pending.Menu.Options[index].Target;
        var outgoing = pending.Party[slot]!;
        if (pending.SelectedSlot is null)
        {
            if (!CampaignPokemonTrade.Eligible(state, slot, outgoing, offer))
                return new(EventTradeStatus.Unavailable);
            var confirm = new EventChoiceMenu([new("Trade", 0), new("Cancel", 1)], 1)
            {
                Prompt = $"Give {Label(outgoing)}\nfor {offer.Nickname}?"
            };
            _trade = pending with { SelectedSlot = slot, Menu = confirm };
            return new(EventTradeStatus.Waiting, confirm);
        }

        return CampaignPokemonTrade.TryExchange(state, world, receipt, offer, slot, outgoing)
            ? new(EventTradeStatus.Complete) : new(EventTradeStatus.Unavailable);
    }

    public void CancelTrade(string execution)
    {
        if (_trade?.Execution == execution)
            _trade = null;
    }

    private static string Label(PartyPokemon member) =>
        $"{member.Nickname ?? SpeciesCatalog.Get(member.Pokemon.Species).Name} Lv.{member.Pokemon.Level}";
}

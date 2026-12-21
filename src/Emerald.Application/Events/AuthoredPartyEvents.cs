using Emerald.Content;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed partial class AuthoredPartyEvents(ApplicationGameState state, WorldState world, EventPokemonNicknameSession naming) : IAuthoredPartyEvents
{
    // Field use takes the first non-egg in party order, even at zero HP or PP.
    public string? FieldMoveUser(FieldMove move) => FindUser(state, move);

    internal static string? FindUser(ApplicationGameState game, FieldMove move)
    {
        var user = game.Party.Slots.OfType<PartyPokemon>().FirstOrDefault(member =>
            member.Origin005?.IsEgg != true && member.Moves.Any(slot => slot.MoveId == (int)move));
        return user is null ? null : user.Nickname ?? SpeciesCatalog.Get(user.Pokemon.Species).Name;
    }

    public ushort CountItem(ushort item) => state.Inventory.Count((ItemId)item);

    public bool TryRemoveItem(ushort item, ushort quantity) =>
        item != 0 && ItemCatalog.IsDefined((ItemId)item) && quantity > 0 && state.Inventory.TryRemove((ItemId)item, quantity);

    public bool TryPayMoney(uint amount) =>
        amount > 0 && amount <= state.Wallet.Money && state.Wallet.RemoveCapped(amount) == amount;

    public bool TryExchangeItem(EventItemExchange exchange) => CampaignRewards.TryExchangeItem(state, exchange);

    public bool TryGiveItem(ushort item, ushort quantity, string? receipt = null, bool bufferGift = false) =>
        CampaignRewards.TryGiveItem(state, world, item, quantity, receipt, bufferGift);

    public void UnlockPokedex() => CampaignRewards.UnlockPokedex(state, world);
    public void HealParty() => state.HealPlayerParty();
}

internal static class CampaignRewards
{
    public static bool TryExchangeItem(ApplicationGameState state, EventItemExchange exchange)
    {
        var outgoing = (ItemId)exchange.OutgoingItem;
        var incoming = (ItemId)exchange.IncomingItem;
        if (outgoing == incoming || !ItemCatalog.IsDefined(outgoing) || !ItemCatalog.IsDefined(incoming) ||
            exchange.OutgoingQuantity == 0 || exchange.IncomingQuantity == 0)
            return false;

        var inventory = state.Inventory;
        var before = inventory.CaptureCheckpoint();
        bool changeRegistration = state.RegisteredKeyItem == outgoing && inventory.Count(outgoing) == exchange.OutgoingQuantity;
        var replacement = changeRegistration && CampaignItemServices.Describe(incoming).Pocket == "POCKET_KEY_ITEMS"
            ? incoming : (ItemId)0;
        if (!inventory.TryRemove(outgoing, exchange.OutgoingQuantity))
            return false;
        if (!inventory.TryAdd(incoming, exchange.IncomingQuantity))
        {
            inventory.RestoreCheckpointInPlace(before);
            return false;
        }
        if (changeRegistration)
            state.RestoreRegisteredKeyItem(replacement);
        return true;
    }

    public static bool TryGiveItem(ApplicationGameState state, WorldState world, ushort item, ushort quantity, string? receipt, bool bufferGift = false)
    {
        if (receipt is null && !bufferGift) return state.Inventory.TryAdd((ItemId)item, quantity);
        var details = CampaignItemServices.Describe((ItemId)item);
        string name = quantity == 1 ? details.Name :
            Emerald.Content.GiftItemNames.Plural((ItemId)item, details.Name) ??
                throw new InvalidDataException("Unsupported gift quantity.");
        string pocket = details.Pocket switch
        {
            "POCKET_KEY_ITEMS" => "KEY ITEMS",
            "POCKET_ITEMS" => "ITEMS",
            "POCKET_POKE_BALLS" => "POKé BALLS",
            "POCKET_BERRIES" => "BERRIES",
            "POCKET_TM_HM" => "TMs & HMs",
            _ => throw new InvalidDataException("Unsupported story gift pocket.")
        };
        world.SetTextVariable("STR_VAR_1", quantity.ToString(System.Globalization.CultureInfo.InvariantCulture));
        world.SetTextVariable("STR_VAR_2", name);
        world.SetTextVariable("STR_VAR_3", pocket);
        if (receipt is null) return state.Inventory.TryAdd((ItemId)item, quantity);
        // Una partida puede conservar el recibo aunque aún falte cerrar el diálogo.
        if (!world.HasCommittedItem(receipt))
        {
            var before = state.Inventory.CaptureCheckpoint();
            if (!state.Inventory.TryAdd((ItemId)item, quantity)) return false;
            if (!world.TryCommitItem(receipt))
            {
                state.Inventory.RestoreCheckpointInPlace(before);
                throw new InvalidOperationException("Conflicting gift receipt.");
            }
        }
        return true;
    }

    public static void UnlockPokedex(ApplicationGameState state, WorldState world)
    {
        var services = state.CampaignServices ?? throw new InvalidOperationException("Campaign services required.");
        services.Acquisition ??= CampaignAcquisitionState.LegacyAtPokedexGift();
        services.Acquisition.ReceiveSourcePokedex();
        world.SetFlag("FLAG_SYS_POKEDEX_GET");
    }
}

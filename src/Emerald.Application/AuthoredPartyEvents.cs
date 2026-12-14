using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed partial class AuthoredPartyEvents(ApplicationGameState state, WorldState world, EventPokemonNicknameSession naming) : IAuthoredPartyEvents
{
    public ushort CountItem(ushort item) => state.Inventory.Count((ItemId)item);

    public bool TryRemoveItem(ushort item, ushort quantity) =>
        item != 0 && Enum.IsDefined((ItemId)item) && quantity > 0 && state.Inventory.TryRemove((ItemId)item, quantity);

    public bool TryGiveItem(ushort item, ushort quantity, string? receipt = null)
    {
        if (receipt is null) return state.Inventory.TryAdd((ItemId)item, quantity);
        var details = CampaignItemServices001.Describe((ItemId)item);
        string pocket = details.Pocket switch
        {
            "POCKET_ITEMS" => "ITEMS",
            "POCKET_POKE_BALLS" => "POKé BALLS",
            "POCKET_BERRIES" => "BERRIES",
            _ => throw new InvalidDataException("Unsupported story gift pocket.")
        };
        // Una partida puede conservar el recibo aunque aún falte cerrar el diálogo.
        if (!world.HasCommittedItem(receipt))
        {
            var before = state.Inventory.CaptureCheckpoint104();
            if (!state.Inventory.TryAdd((ItemId)item, quantity)) return false;
            if (!world.TryCommitItem(receipt))
            {
                state.Inventory.RestoreCheckpointInPlace008(before);
                throw new InvalidOperationException("Conflicting gift receipt.");
            }
        }
        world.SetTextVariable("STR_VAR_1", quantity.ToString(System.Globalization.CultureInfo.InvariantCulture));
        world.SetTextVariable("STR_VAR_2", details.Name);
        world.SetTextVariable("STR_VAR_3", pocket);
        return true;
    }
    public void HealParty() => state.HealPlayerParty005();
}

using Emerald.Core;

namespace Emerald.Application;

internal sealed partial class SourceSceneSpecials
{
    // The original Std_ObtainItem lowering owns messages/fanfare/branches; this
    // service only mutates the existing inventory owner and its recovery ledger.
    // Keep the old special name readable for previously published lab bundles.
    private bool ObtainSourceGift008(string special)
    {
        int item = world.GetVar("VAR_0x8000"), count = world.GetVar("VAR_0x8001");
        var gift = (item, count) switch
        {
            ((int)ItemId.PokeBall, 5) when
                world.CurrentMap == "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB" &&
                world.GetVar("VAR_BIRCH_LAB_STATE") == 4 && world.HasFlag("FLAG_RECEIVED_POKEDEX_FROM_BIRCH")
                => (ItemId.PokeBall, "Poké Balls", "POKé BALLS", "story:birch-poke-balls"),
            ((int)ItemId.Potion, 1) when special == "AddSourceGift008" &&
                world.CurrentMap == "MAP_OLDALE_TOWN" && world.HasFlag("FLAG_TEMP_1")
                => (ItemId.Potion, "Potion", "ITEMS", "story:oldale-potion"),
            _ => throw new NotSupportedException("Unsupported source item gift operands or story context.")
        };
        bool added = world.HasCommittedItem(gift.Item4);
        if (!added)
        {
            var before = state.Inventory.CaptureCheckpoint104();
            if (state.Inventory.TryAdd(gift.Item1, checked((ushort)count)))
            {
                if (!world.TryCommitItem(gift.Item4))
                {
                    state.Inventory.RestoreCheckpointInPlace008(before);
                    throw new InvalidOperationException("Unexpected concurrent source gift claim.");
                }
                added = true;
            }
        }
        world.SetTextVariable("STR_VAR_1", count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        world.SetTextVariable("STR_VAR_2", gift.Item2);
        world.SetTextVariable("STR_VAR_3", gift.Item3);
        return added;
    }
}

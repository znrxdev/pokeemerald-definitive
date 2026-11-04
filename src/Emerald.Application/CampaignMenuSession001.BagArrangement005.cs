using Emerald.Core;

namespace Emerald.Application;

public sealed partial class CampaignMenuSession001
{
    private int _bagMoveFrom005;

    private bool HandleBagArrangement005(CampaignMenuCommand001 command)
    {
        if (_page == "BagSortNotice" && command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)
        {
            Set("Bag");
            return true;
        }
        if (_page == "MoveBag" && command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel or CampaignMenuCommand001.Select)
        {
            FinishBagMove005(command != CampaignMenuCommand001.Cancel);
            return true;
        }
        if (_page != "Bag" || state.CampaignServices005 is null) return false;
        if (command == CampaignMenuCommand001.Select && _pocket is not (2 or 3) && _selected < Bag.Length)
        {
            _bagMoveFrom005 = _selected;
            Set("MoveBag");
            return true;
        }
        if (command != CampaignMenuCommand001.Start) return false;
        if (Bag.Length <= 1)
        {
            _notice = "There's nothing to sort!";
            Set("BagSortNotice");
        }
        else Set("SortBag");
        return true;
    }

    private void FinishBagMove005(bool confirmed)
    {
        int target = _selected > _bagMoveFrom005 ? _selected - 1 : _selected;
        if (confirmed && target != _bagMoveFrom005)
        {
            var indices = Enumerable.Range(0, BagStacks008.Length).ToList();
            int moving = indices[_bagMoveFrom005];
            indices.RemoveAt(_bagMoveFrom005);
            indices.Insert(target, moving);
            state.Inventory.ReorderSourceStacks008(Pockets[_pocket], indices);
        }
        _selected = target;
        Set("Bag");
    }

    private string[] SortOptions005() => _pocket switch
    {
        0 => ["Name", "Type", "Amount", "CANCEL"],
        1 => ["Name", "Amount", "", "CANCEL"],
        2 or 3 => ["Name", "Amount", "Index", "CANCEL"],
        _ => ["Name", "CANCEL"]
    };

    private void ApplyBagSort005(string option)
    {
        var items = Bag;
        // The TM/HM comparators use native move names and physical indices.
        // This opening has no legal TMs. Preserve the bag if such data arrives
        // from an unsupported context.
        if (_pocket == 2 || option == "Type" && items.Any(item => SourceSortType005(item) is null))
        {
            _notice = "This pocket can't be sorted yet.";
            Set("BagSortNotice");
            return;
        }

        var slots = Enumerable.Range(0, items.Length);
        var stacks = BagStacks008;
        var ordered = option switch
        {
            "Name" => slots.OrderBy(slot => Definition(items[slot]).Name, StringComparer.Ordinal),
            "Type" => slots.OrderBy(slot => SourceSortType005(items[slot])).ThenBy(slot => Definition(items[slot]).Name, StringComparer.Ordinal),
            "Amount" => slots.OrderByDescending(slot => stacks[slot].Quantity).ThenBy(slot => Definition(items[slot]).Name, StringComparer.Ordinal),
            "Index" when _pocket == 3 => slots.OrderBy(slot => items[slot]),
            _ => throw new InvalidOperationException("Unexpected source bag sort command.")
        };
        state.Inventory.ReorderSourceStacks008(Pockets[_pocket], ordered.ToArray());
        _notice = "Items sorted by " + option.ToLowerInvariant() + "!";
        Set("BagSortNotice");
    }

    private static int? SourceSortType005(ItemId item) => item switch
    {
        // Effective ItemSortType enum and src/data/items.h for the Oldale catalog.
        ItemId.Potion => 3,
        ItemId.Antidote or ItemId.ParalyzeHeal or ItemId.Awakening => 4,
        _ => null
    };
}

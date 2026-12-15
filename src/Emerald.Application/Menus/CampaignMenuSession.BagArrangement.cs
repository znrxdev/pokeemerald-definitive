using Emerald.Core;

namespace Emerald.Application;

public sealed partial class CampaignMenuSession
{
    private int _bagMoveFrom;

    private bool HandleBagArrangement(CampaignMenuCommand command)
    {
        if (_page == "BagSortNotice" && command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)
        {
            Set("Bag");
            return true;
        }
        if (_page == "MoveBag" && command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel or CampaignMenuCommand.Select)
        {
            FinishBagMove(command != CampaignMenuCommand.Cancel);
            return true;
        }
        if (_page != "Bag" || state.CampaignServices is null) return false;
        if (command == CampaignMenuCommand.Select && _pocket is not (2 or 3) && _selected < Bag.Length)
        {
            _bagMoveFrom = _selected;
            Set("MoveBag");
            return true;
        }
        if (command != CampaignMenuCommand.Start) return false;
        if (Bag.Length <= 1)
        {
            _notice = "There's nothing to sort!";
            Set("BagSortNotice");
        }
        else Set("SortBag");
        return true;
    }

    private void FinishBagMove(bool confirmed)
    {
        int target = _selected > _bagMoveFrom ? _selected - 1 : _selected;
        if (confirmed && target != _bagMoveFrom)
        {
            var indices = Enumerable.Range(0, BagStacks.Length).ToList();
            int moving = indices[_bagMoveFrom];
            indices.RemoveAt(_bagMoveFrom);
            indices.Insert(target, moving);
            state.Inventory.ReorderSourceStacks(Pockets[_pocket], indices);
        }
        _selected = target;
        Set("Bag");
    }

    private string[] SortOptions() => _pocket switch
    {
        0 => ["Name", "Type", "Amount", "CANCEL"],
        1 => ["Name", "Amount", "", "CANCEL"],
        2 or 3 => ["Name", "Amount", "Index", "CANCEL"],
        _ => ["Name", "CANCEL"]
    };

    private void ApplyBagSort(string option)
    {
        var items = Bag;
        // The TM/HM comparators use native move names and physical indices.
        // This opening has no legal TMs. Preserve the bag if such data arrives
        // from an unsupported context.
        if (_pocket == 2 || option == "Type" && items.Any(item => SourceSortType(item) is null))
        {
            _notice = "This pocket can't be sorted yet.";
            Set("BagSortNotice");
            return;
        }

        var slots = Enumerable.Range(0, items.Length);
        var stacks = BagStacks;
        var ordered = option switch
        {
            "Name" => slots.OrderBy(slot => Definition(items[slot]).Name, StringComparer.Ordinal),
            "Type" => slots.OrderBy(slot => SourceSortType(items[slot])).ThenBy(slot => Definition(items[slot]).Name, StringComparer.Ordinal),
            "Amount" => slots.OrderByDescending(slot => stacks[slot].Quantity).ThenBy(slot => Definition(items[slot]).Name, StringComparer.Ordinal),
            "Index" when _pocket == 3 => slots.OrderBy(slot => items[slot]),
            _ => throw new InvalidOperationException("Unexpected source bag sort command.")
        };
        state.Inventory.ReorderSourceStacks(Pockets[_pocket], ordered.ToArray());
        _notice = "Items sorted by " + option.ToLowerInvariant() + "!";
        Set("BagSortNotice");
    }

    private static int? SourceSortType(ItemId item) => item switch
    {
        // Effective ItemSortType enum and src/data/items.h for the Oldale catalog.
        ItemId.Potion => 3,
        ItemId.Antidote or ItemId.ParalyzeHeal or ItemId.Awakening => 4,
        _ => null
    };
}

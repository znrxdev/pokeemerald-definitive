using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Application;

/// <summary>The source BAG list and USE/CANCEL context for both battle owners.</summary>
internal sealed class BattleBagMenu005
{
    private readonly int[] _selection = new int[CampaignMenuSession001.Pockets.Length];
    private readonly int[] _scroll = new int[CampaignMenuSession001.Pockets.Length];
    private int _pocket;
    private int? _context;
    private string? _notice;

    public void RejectUse(string message) => _notice = message;

    private static bool CanUse(ItemId item) => BattleItemEffects.StatBoost(item) is not null ||
        BattleItemEffects.IsBagMedicine(item) || CaptureMechanics.IsActiveBall(item);

    private CampaignMenuItemView001[] Items(InventoryState inventory) => inventory.PocketStacks008(CampaignMenuSession001.Pockets[_pocket])
        .Select(row => (Definition: CampaignItemServices001.Describe(row.Item), Quantity: row.Quantity))
        .Select(row => new CampaignMenuItemView001(row.Definition.Item, row.Definition.Name, row.Quantity, row.Definition.Description))
        .ToArray();

    private int Selection(int count)
    {
        _selection[_pocket] = Math.Min(_selection[_pocket], count);
        _scroll[_pocket] = Math.Clamp(_scroll[_pocket], Math.Max(0, _selection[_pocket] - 7),
            Math.Min(_selection[_pocket], Math.Max(0, count - 7)));
        return _selection[_pocket];
    }

    public CampaignMenuView001 View(InventoryState inventory, ItemId? registeredKeyItem = null)
    {
        var items = Items(inventory);
        int selection = Selection(items.Length);
        string[] context = _context.HasValue && selection < items.Length && CanUse(items[selection].Id)
            ? ["USE", "CANCEL"] : ["CANCEL"];
        var view = new CampaignMenuView001(_context.HasValue ? "BattleBagAction" : "Bag", "BAG",
            _context.HasValue ? context : items.Select(item => item.Name).Append("CLOSE BAG").ToArray(),
            _context ?? selection, [], "", 0, _pocket)
        {
            Items = items,
            BagSelection = selection,
            BagScroll = _scroll[_pocket],
            RegisteredKeyItem002 = registeredKeyItem
        };
        return _notice is { } message ? view with { Page = "Notice", ParentPage = "Bag", Details = [message] } : view;
    }

    public (bool Closed, ItemId? Used) Handle(InventoryState inventory, CampaignBattleCommand command)
    {
        if (_notice is not null)
        {
            if (command is CampaignBattleCommand.Confirm or CampaignBattleCommand.Cancel) _notice = null;
            return default;
        }
        var items = Items(inventory);
        int selection = Selection(items.Length);
        if (_context.HasValue)
        {
            bool usable = selection < items.Length && CanUse(items[selection].Id);
            if (usable && command is CampaignBattleCommand.Up or CampaignBattleCommand.Down)
                _context = command == CampaignBattleCommand.Up ? 0 : 1;
            else if (command is CampaignBattleCommand.Confirm or CampaignBattleCommand.Cancel)
            {
                bool use = command == CampaignBattleCommand.Confirm && usable && _context == 0;
                _context = null;
                return (false, use ? items[selection].Id : null);
            }
            return default;
        }
        switch (command)
        {
            case CampaignBattleCommand.Cancel:
                return (true, null);
            case CampaignBattleCommand.Confirm:
                if (selection == items.Length) return (true, null);
                _context = 0;
                break;
            case CampaignBattleCommand.Up:
            case CampaignBattleCommand.Down:
                (_selection[_pocket], _scroll[_pocket]) =
                    CampaignSourceUi001.BagListStep(selection, _scroll[_pocket], items.Length + 1, command == CampaignBattleCommand.Down);
                break;
            case CampaignBattleCommand.Left:
            case CampaignBattleCommand.Right:
                _pocket = (_pocket + (command == CampaignBattleCommand.Left ? _selection.Length - 1 : 1)) % _selection.Length;
                break;
        }
        return default;
    }
}

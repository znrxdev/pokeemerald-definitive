using Emerald.Core;

namespace Emerald.Application;

public sealed record CampaignCommerceView(string List, int Selection, uint Money,
    IReadOnlyList<CampaignItemDefinition> Stock, CampaignItemDefinition? Item,
    int BagCount, uint Total, string? Message, int? PcMoveFrom)
{
    public int Scroll { get; init; }
}

public sealed partial class CampaignMenuSession
{
    private int _commerceListSelection;
    private int? _pcItemMoveFrom;
    private ushort _pendingPremierBonus;
    private ItemId[]? _martStock;
    private int _martScroll;
    private IReadOnlyList<CampaignItemDefinition> CurrentStock =>
        (_martStock ?? throw new InvalidOperationException("No source shop owns this purchase menu."))
        .Select(item=>Definition(item) with {SoldOut=_items.SoldOut(item)}).ToArray();

    private ushort CompletePremierBonus()
    {
        if (_pendingPremierBonus == 0) return 0;
        ushort awarded = _items.AwardPremierBonus(_pendingPremierBonus);
        _pendingPremierBonus = 0;
        return awarded;
    }

    private bool HandleCommerceList(CampaignMenuCommand command)
    {
        if (_page is not ("Buy" or "Withdraw" or "TossPc")) return false;
        int count=Entries.Length;
        if (_page!="Buy" && command==CampaignMenuCommand.Select && _pcItemMoveFrom is null)
        {
            if (_selected<state.PcItems.SlotCount)
            {
                _pcItemMoveFrom=_selected;
                PlayBoxSelect();
                _revision++;
            }
            return true;
        }
        if (command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
        {
            if(_page=="Buy")
                (_selected,_martScroll)=CampaignSourceUi.ListStep(_selected,_martScroll,count,command==CampaignMenuCommand.Down,8);
            else _selected=Math.Clamp(_selected+(command==CampaignMenuCommand.Down?1:-1),0,count-1);
            _revision++;
            return true;
        }
        if (_pcItemMoveFrom is not { } from) return false;
        if (command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Select or CampaignMenuCommand.Cancel)
        {
            if (command!=CampaignMenuCommand.Cancel) _selected=state.PcItems.MoveBefore(from,_selected);
            _pcItemMoveFrom=null;
            PlayBoxSelect();
            _revision++;
        }
        return true;
    }

    private CampaignCommerceView? CommerceView()
    {
        string list = _page is "Mart" or "Buy" or "Sell" or "Deposit" or "Withdraw" or "TossPc" ? _page
            : _page is "Quantity" or "Confirm" or "Notice" ? _return : "";
        if (list is not ("Mart" or "Buy" or "Sell" or "Deposit" or "Withdraw" or "TossPc")) return null;
        bool child = list != _page;
        int selection = child ? _commerceListSelection : _selected;
        var stock = list == "Buy" ? CurrentStock : [];
        var item = child && _item != 0 ? Definition(_item) :
            list == "Buy" && selection < stock.Count ? stock[selection] : null;
        uint total = item is null ? 0 : list == "Sell" ? CampaignItemServices.SalePrice(item, SelectedQuantity) : item.Price * (uint)SelectedQuantity;
        string name = item?.Name ?? "";
        string? message = _page switch
        {
            "Notice" => _notice,
            "Quantity" => list switch
            {
                "Buy" => $"{name}? Certainly.\nHow many would you like?",
                "Sell" => $"{name}?\nHow many would you like to sell?",
                "Withdraw" => $"Withdraw how many\n{PluralItem(name,2)}?",
                "TossPc" => $"Toss out how many\n{PluralItem(name,2)}?",
                "Deposit" => $"Deposit how many\n{PluralItem(name,2)}?",
                _ => null
            },
            "Confirm" => list switch
            {
                "Buy" when item?.Important==true => $"You wanted {name}?\nThat'll be ¥{total}. Will that be okay?",
                "Buy" => $"{name}? And you wanted {SelectedQuantity}?\nThat will be ¥{total}.",
                "Sell" => $"I can pay ¥{total}.\nWould that be okay?",
                "TossPc" => $"Is it okay to\nthrow away {SelectedQuantity}\n{PluralItem(name,SelectedQuantity)}?",
                _ => null
            },
            _ => null
        };
        if (_pcItemMoveFrom is { } from && list is "Withdraw" or "TossPc")
        {
            item=Definition(state.PcItems.Get(from).Item);
            message=$"Move the\n{item.Name}\nwhere?";
        }
        return new(list,selection,state.Wallet.Money,stock,item,
            item is null ? 0 : state.Inventory.Count(item.Item),total,message,_pcItemMoveFrom)
            {Scroll=list=="Buy"?_martScroll:0};
    }

    private static string PluralItem(string name,int quantity) => quantity == 1 ? name : name + "s";

    private enum ItemAction { Buy, Sell, Withdraw, Deposit, TossPc, TossBag }

    // The selection belongs to one prompt and its receipt. List navigation must
    // never inherit a quantity from a previous purchase or cancelled sale.
    private sealed class ItemTransaction(ItemAction action, int maximum, int slot)
    {
        public ItemAction Action { get; } = action;
        public int Maximum { get; } = maximum;
        public int Slot { get; } = slot;
        public int Quantity { get; private set; } = 1;

        public void Adjust(CampaignMenuCommand command)
        {
            Quantity = command switch
            {
                CampaignMenuCommand.Up => Quantity == Maximum ? 1 : Quantity + 1,
                CampaignMenuCommand.Down => Quantity == 1 ? Maximum : Quantity - 1,
                CampaignMenuCommand.Left => Math.Max(1, Quantity - 10),
                CampaignMenuCommand.Right => Math.Min(Maximum, Quantity + 10),
                _ => Quantity
            };
        }
    }

    private ItemTransaction? _transaction;
    private ItemTransaction Transaction => _transaction ??
        throw new InvalidOperationException("No active item transaction.");
    private int SelectedQuantity => _transaction?.Quantity ?? 1;

    private void BeginPurchase()
    {
        var item = CurrentStock[_selected];
        _item = item.Item;
        _commerceListSelection = _selected;
        if (item.SoldOut)
        {
            Notice("I'm sorry, but that item is sold out.", "Buy");
            return;
        }
        int maximum = item.Price == 0 ? 999 : (int)Math.Min(999, state.Wallet.Money / item.Price);
        if (maximum == 0)
        {
            Notice("You don't have enough money.", "Buy");
            return;
        }
        BeginTransaction(ItemAction.Buy, item.Important ? 1 : maximum, item.Important);
    }

    private void StartPcItemAction()
    {
        var stack = state.PcItems.Get(_selected);
        _item = stack.Item;
        BeginTransaction(_page == "Withdraw" ? ItemAction.Withdraw : ItemAction.TossPc, stack.Quantity);
    }

    private void BeginTransaction(ItemAction action, int maximum, bool important = false)
    {
        int slot = action is ItemAction.Withdraw or ItemAction.TossPc ? _selected : _bagItemSlot;
        _transaction = new(action, maximum, slot);
        _return = action == ItemAction.TossBag ? "Bag" : _page;
        _commerceListSelection = _selected;
        // Ordinary purchases still show the quantity picker when only one is affordable.
        if (maximum == 1 && (action != ItemAction.Buy || important)) ConfirmQuantity();
        else Set("Quantity");
    }

    private void ConfirmQuantity()
    {
        if (Transaction.Action is ItemAction.Withdraw or ItemAction.Deposit) CommitQuantity();
        else Set("Confirm");
    }

    private void CommitQuantity()
    {
        var order = Transaction;
        ushort quantity = checked((ushort)order.Quantity);
        CampaignItemResult result = order.Action switch
        {
            ItemAction.Withdraw => _items.Withdraw(order.Slot, quantity),
            ItemAction.Deposit => _items.Deposit(_item, quantity, order.Slot),
            ItemAction.TossPc => _items.Toss(order.Slot, quantity, true),
            ItemAction.Buy => _items.Buy(_martStock!, _item, quantity),
            ItemAction.Sell => _items.Sell(_item, quantity, order.Slot),
            ItemAction.TossBag => _items.TossBag(Pockets[_pocket], order.Slot, _item, quantity),
            _ => throw new InvalidOperationException("Unknown item transaction.")
        };
        if (result.Accepted && order.Action == ItemAction.Buy)
            _tvPurchases = TelevisionRules.RecordPurchase(_tvPurchases, (ushort)_item, quantity);
        if (result.Accepted && order.Action is ItemAction.Buy or ItemAction.Sell)
            SourceSounds?.Play(_eventOwner ?? "mart", "SE_SHOP");
        _pendingPremierBonus = result.PendingPremierBonus;
        Notice(CommerceResult(result), _return);
    }

    private string CommerceResult(CampaignItemResult result)
    {
        if (Transaction.Action == ItemAction.TossBag) return result.Reason;
        string name = Definition(_item).Name;
        string plural = PluralItem(name,SelectedQuantity);
        if (!result.Accepted)
        {
            if (Transaction.Action==ItemAction.Buy && result.Reason=="There is no room in the BAG.")
                return "You have no more room for this\nitem.";
            if (Transaction.Action==ItemAction.Withdraw && result.Reason=="No room in the BAG.")
                return "There is no more\nroom in the BAG.";
            return result.Reason;
        }
        return Transaction.Action switch
        {
            ItemAction.Buy => "Here you go!\nThank you very much.",
            ItemAction.Sell => $"Turned over the {plural}\nand received ¥{CampaignItemServices.SalePrice(Definition(_item), SelectedQuantity)}.",
            ItemAction.Withdraw => $"Withdrew {SelectedQuantity}\n{plural}.",
            ItemAction.Deposit => $"Deposited {SelectedQuantity}\n{plural}.",
            ItemAction.TossPc => $"Threw away {SelectedQuantity}\n{plural}.",
            _ => result.Reason
        };
    }
}

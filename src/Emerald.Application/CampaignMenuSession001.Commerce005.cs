using Emerald.Core;

namespace Emerald.Application;

public sealed record CampaignCommerceView005(string List, int Selection, uint Money,
    IReadOnlyList<CampaignItemDefinition001> Stock, CampaignItemDefinition001? Item,
    int BagCount, uint Total, string? Message, int? PcMoveFrom)
{
    public int Scroll { get; init; }
}

public sealed partial class CampaignMenuSession001
{
    private int _commerceListSelection005;
    private int? _pcItemMoveFrom005;
    private ushort _pendingPremierBonus;
    private ItemId[]? _martStock002;
    private int _martScroll002;
    private IReadOnlyList<CampaignItemDefinition001> CurrentStock002 =>
        (_martStock002 ?? throw new InvalidOperationException("No source shop owns this purchase menu."))
        .Select(item=>Definition(item) with {SoldOut=_items.SoldOut(item)}).ToArray();

    private ushort CompletePremierBonus()
    {
        if (_pendingPremierBonus == 0) return 0;
        ushort awarded = _items.AwardPremierBonus(_pendingPremierBonus);
        _pendingPremierBonus = 0;
        return awarded;
    }

    private bool HandleCommerceList005(CampaignMenuCommand001 command)
    {
        if (_page is not ("Buy" or "Withdraw" or "TossPc")) return false;
        int count=Entries.Length;
        if (_page!="Buy" && command==CampaignMenuCommand001.Select && _pcItemMoveFrom005 is null)
        {
            if (_selected<state.PcItems001.SlotCount)
            {
                _pcItemMoveFrom005=_selected;
                PlayBoxSelect005();
                _revision++;
            }
            return true;
        }
        if (command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
        {
            if(_page=="Buy")
                (_selected,_martScroll002)=CampaignSourceUi001.ListStep(_selected,_martScroll002,count,command==CampaignMenuCommand001.Down,8);
            else _selected=Math.Clamp(_selected+(command==CampaignMenuCommand001.Down?1:-1),0,count-1);
            _revision++;
            return true;
        }
        if (_pcItemMoveFrom005 is not { } from) return false;
        if (command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Select or CampaignMenuCommand001.Cancel)
        {
            if (command!=CampaignMenuCommand001.Cancel) _selected=state.PcItems001.MoveBefore(from,_selected);
            _pcItemMoveFrom005=null;
            PlayBoxSelect005();
            _revision++;
        }
        return true;
    }

    private CampaignCommerceView005? CommerceView005()
    {
        string list = _page is "Mart" or "Buy" or "Sell" or "Deposit" or "Withdraw" or "TossPc" ? _page
            : _page is "Quantity" or "Confirm" or "Notice" ? _return : "";
        if (list is not ("Mart" or "Buy" or "Sell" or "Deposit" or "Withdraw" or "TossPc")) return null;
        bool child = list != _page;
        int selection = child ? _commerceListSelection005 : _selected;
        var stock = list == "Buy" ? CurrentStock002 : [];
        var item = child && _item != 0 ? Definition(_item) :
            list == "Buy" && selection < stock.Count ? stock[selection] : null;
        uint total = item is null ? 0 : list == "Sell" ? CampaignItemServices001.SalePrice(item, SelectedQuantity) : item.Price * (uint)SelectedQuantity;
        string name = item?.Name ?? "";
        string? message = _page switch
        {
            "Notice" => _notice,
            "Quantity" => list switch
            {
                "Buy" => $"{name}? Certainly.\nHow many would you like?",
                "Sell" => $"{name}?\nHow many would you like to sell?",
                "Withdraw" => $"Withdraw how many\n{PluralItem005(name,2)}?",
                "TossPc" => $"Toss out how many\n{PluralItem005(name,2)}?",
                "Deposit" => $"Deposit how many\n{PluralItem005(name,2)}?",
                _ => null
            },
            "Confirm" => list switch
            {
                "Buy" when item?.Important==true => $"You wanted {name}?\nThat'll be ¥{total}. Will that be okay?",
                "Buy" => $"{name}? And you wanted {SelectedQuantity}?\nThat will be ¥{total}.",
                "Sell" => $"I can pay ¥{total}.\nWould that be okay?",
                "TossPc" => $"Is it okay to\nthrow away {SelectedQuantity}\n{PluralItem005(name,SelectedQuantity)}?",
                _ => null
            },
            _ => null
        };
        if (_pcItemMoveFrom005 is { } from && list is "Withdraw" or "TossPc")
        {
            item=Definition(state.PcItems001.Get(from).Item);
            message=$"Move the\n{item.Name}\nwhere?";
        }
        return new(list,selection,state.Wallet.Money,stock,item,
            item is null ? 0 : state.Inventory.Count(item.Item),total,message,_pcItemMoveFrom005)
            {Scroll=list=="Buy"?_martScroll002:0};
    }

    private static string PluralItem005(string name,int quantity) => quantity == 1 ? name : name + "s";

    private enum ItemAction { Buy, Sell, Withdraw, Deposit, TossPc, TossBag }

    // The selection belongs to one prompt and its receipt. List navigation must
    // never inherit a quantity from a previous purchase or cancelled sale.
    private sealed class ItemTransaction(ItemAction action, int maximum, int slot)
    {
        public ItemAction Action { get; } = action;
        public int Maximum { get; } = maximum;
        public int Slot { get; } = slot;
        public int Quantity { get; private set; } = 1;

        public void Adjust(CampaignMenuCommand001 command)
        {
            Quantity = command switch
            {
                CampaignMenuCommand001.Up => Quantity == Maximum ? 1 : Quantity + 1,
                CampaignMenuCommand001.Down => Quantity == 1 ? Maximum : Quantity - 1,
                CampaignMenuCommand001.Left => Math.Max(1, Quantity - 10),
                CampaignMenuCommand001.Right => Math.Min(Maximum, Quantity + 10),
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
        var item = CurrentStock002[_selected];
        _item = item.Item;
        _commerceListSelection005 = _selected;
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

    private void StartPcItemAction005()
    {
        var stack = state.PcItems001.Get(_selected);
        _item = stack.Item;
        BeginTransaction(_page == "Withdraw" ? ItemAction.Withdraw : ItemAction.TossPc, stack.Quantity);
    }

    private void BeginTransaction(ItemAction action, int maximum, bool important = false)
    {
        int slot = action is ItemAction.Withdraw or ItemAction.TossPc ? _selected : _bagItemSlot008;
        _transaction = new(action, maximum, slot);
        _return = action == ItemAction.TossBag ? "Bag" : _page;
        _commerceListSelection005 = _selected;
        // Ordinary purchases still show the quantity picker when only one is affordable.
        if (maximum == 1 && (action != ItemAction.Buy || important)) ConfirmQuantity005();
        else Set("Quantity");
    }

    private void ConfirmQuantity005()
    {
        if (Transaction.Action is ItemAction.Withdraw or ItemAction.Deposit) CommitQuantity();
        else Set("Confirm");
    }

    private void CommitQuantity()
    {
        var order = Transaction;
        ushort quantity = checked((ushort)order.Quantity);
        CampaignItemResult001 result = order.Action switch
        {
            ItemAction.Withdraw => _items.Withdraw(order.Slot, quantity),
            ItemAction.Deposit => _items.Deposit(_item, quantity, order.Slot),
            ItemAction.TossPc => _items.Toss(order.Slot, quantity, true),
            ItemAction.Buy => _items.Buy(_martStock002!, _item, quantity),
            ItemAction.Sell => _items.Sell(_item, quantity, order.Slot),
            ItemAction.TossBag => _items.TossBag(Pockets[_pocket], order.Slot, _item, quantity),
            _ => throw new InvalidOperationException("Unknown item transaction.")
        };
        if (result.Accepted && order.Action == ItemAction.Buy)
            _tvPurchases002 = TelevisionRules.RecordPurchase(_tvPurchases002, (ushort)_item, quantity);
        if (result.Accepted && order.Action is ItemAction.Buy or ItemAction.Sell)
            SourceSounds005?.Play(_eventOwner ?? "mart", "SE_SHOP");
        _pendingPremierBonus = result.PendingPremierBonus;
        Notice(CommerceResult005(result), _return);
    }

    private string CommerceResult005(CampaignItemResult001 result)
    {
        if (Transaction.Action == ItemAction.TossBag) return result.Reason;
        string name = Definition(_item).Name;
        string plural = PluralItem005(name,SelectedQuantity);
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
            ItemAction.Sell => $"Turned over the {plural}\nand received ¥{CampaignItemServices001.SalePrice(Definition(_item), SelectedQuantity)}.",
            ItemAction.Withdraw => $"Withdrew {SelectedQuantity}\n{plural}.",
            ItemAction.Deposit => $"Deposited {SelectedQuantity}\n{plural}.",
            ItemAction.TossPc => $"Threw away {SelectedQuantity}\n{plural}.",
            _ => result.Reason
        };
    }
}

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
        uint total = item is null ? 0 : list == "Sell" ? item.Price / 4 * (uint)_quantity : item.Price * (uint)_quantity;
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
                "Buy" => $"{name}? And you wanted {_quantity}?\nThat will be ¥{total}.",
                "Sell" => $"I can pay ¥{total}.\nWould that be okay?",
                "TossPc" => $"Is it okay to\nthrow away {_quantity}\n{PluralItem005(name,_quantity)}?",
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

    private void StartPcItemAction005(string list)
    {
        _pcSlot = _selected;
        var stack = state.PcItems001.Get(_pcSlot);
        _item = stack.Item;
        Quantity(list,stack.Quantity,list);
        if (stack.Quantity != 1) return;
        if (list == "Withdraw") CommitQuantity();
        else Set("Confirm");
    }

    private void ConfirmQuantity005()
    {
        if (_transaction is "Withdraw" or "Deposit") CommitQuantity();
        else Set("Confirm");
    }

    private string CommerceResult005(CampaignItemResult001 result)
    {
        if (_transaction is not ("Buy" or "Sell" or "Withdraw" or "Deposit" or "TossPc")) return result.Reason;
        string name = Definition(_item).Name;
        string plural = PluralItem005(name,_quantity);
        if (!result.Accepted)
        {
            if (_transaction=="Buy" && result.Reason=="There is no room in the BAG.")
                return "You have no more room for this\nitem.";
            if (_transaction=="Withdraw" && result.Reason=="No room in the BAG.")
                return "There is no more\nroom in the BAG.";
            return result.Reason;
        }
        return _transaction switch
        {
            "Buy" => "Here you go!\nThank you very much.",
            "Sell" => $"Turned over the {plural}\nand received ¥{Definition(_item).Price/4*(uint)_quantity}.",
            "Withdraw" => $"Withdrew {_quantity}\n{plural}.",
            "Deposit" => $"Deposited {_quantity}\n{plural}.",
            "TossPc" => $"Threw away {_quantity}\n{plural}.",
            _ => result.Reason
        };
    }
}

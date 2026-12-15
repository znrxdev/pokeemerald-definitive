using Emerald.Core;

namespace Emerald.Application;

public sealed record StorageItemHand(ItemId Item, bool Party, int Box, int Slot, bool PutInBag, bool Yes);
public sealed record StorageItemInfo(string Description, int Columns);
public enum StorageItemMotionKind { Take, Give, Switch, Bag, PutAway }
public sealed record StorageItemMotion(StorageItemMotionKind Kind,ItemId Item,ItemId? Incoming,int Frame);

public sealed partial class CampaignMenuSession
{
    private StorageLocation? _storageItemOrigin;
    private PartyPokemon? _storageItemOwner;
    private bool _storageItemBagPrompt, _storageItemYes;
    private string? _storageItemDescription;
    private int _storageItemColumns;
    private bool _storageItemInfoClosing;
    private StorageItemMotion? _storageItemMotion;
    private string? _storageItemMotionNotice;

    private void BeginStorageItemMotion(StorageItemMotionKind kind,ItemId item,ItemId? incoming=null,string? notice=null)
    {
        _storageItemMotion=new(kind,item,incoming,0);
        _storageItemMotionNotice=notice;
        _storageNotice=null;
        PlayBoxSelect();
    }

    private bool TickStorageItemMotion()
    {
        if(_page!="Storage"||_storageItemMotion is not {} motion)return false;
        int duration=motion.Kind switch
        {StorageItemMotionKind.Bag=>8,StorageItemMotionKind.PutAway=>16,_=>12};
        if(motion.Frame+1<duration)_storageItemMotion=motion with{Frame=motion.Frame+1};
        else
        {
            _storageItemMotion=null;
            _storageNotice=_storageItemMotionNotice;
            _storageItemMotionNotice=null;
        }
        _revision++;
        return true;
    }

    private void OpenStorageItemInfo(ItemId item)
    {
        _storageItemDescription = Definition(item).Description;
        _storageItemColumns = 0;
        _storageItemInfoClosing = false;
        SourceSounds?.Play(_eventOwner ?? "storage-item-info", "SE_WIN_OPEN");
    }

    private bool TickStorageItemInfo()
    {
        if (_storageItemDescription is null) return false;
        if (_storageItemInfoClosing)
        {
            if (--_storageItemColumns == 0) _storageItemDescription = null;
        }
        else if (_storageItemColumns < 21) _storageItemColumns++;
        else return true;
        _revision++;
        return true;
    }

    private bool HandleStorageItemInfo(CampaignMenuCommand command)
    {
        if (_storageItemDescription is null) return false;
        if (!_storageItemInfoClosing && _storageItemColumns == 21 &&
            command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel or
                CampaignMenuCommand.Up or CampaignMenuCommand.Down or CampaignMenuCommand.Left or CampaignMenuCommand.Right)
        {
            _storageItemInfoClosing = true;
            SourceSounds?.Play(_eventOwner ?? "storage-item-info", "SE_WIN_OPEN");
            _revision++;
        }
        return true;
    }

    private StorageItemHand? StorageItemHandView() => _storageItemOwner?.HeldItem is { } item
        ? new(item, _storageItemOrigin!.Party, _storageItemOrigin.Box, _storageItemOrigin.Slot,
            _storageItemBagPrompt, _storageItemYes) : null;

    private void ClearStorageItemHand()
    {
        _storageItemOrigin = null;
        _storageItemOwner = null;
        _storageItemBagPrompt = false;
    }

    private string[] StorageItemActions(PartyPokemon member)
    {
        var equipped = _storageItemOrigin == StoragePoint ? null : member.HeldItem;
        if (_storageItemOwner is not null)
            return equipped is null ? ["GIVE", "CANCEL"] :
                CanMoveStorageItem(equipped.Value) ? ["SWITCH", "CANCEL"] : [];
        if (equipped is null) return ["GIVE", "CANCEL"];
        if (CanMoveStorageItem(equipped.Value))
            return Definition(equipped.Value).Description.Length>0 ? ["TAKE", "BAG", "INFO", "CANCEL"] : ["TAKE", "BAG", "CANCEL"];
        return [];
    }

    private static bool CanMoveStorageItem(ItemId item)
    {
        if (SourceStorageReleaseRules.IsMail(item)) return false;
        try { return CampaignItemServices.Describe(item).OrdinaryTransferReviewed; }
        catch (KeyNotFoundException) { return false; }
    }

    private void BeginStorageItemHand()
    {
        var point = StoragePoint;
        var member = AtStoragePoint(point)!;
        if (member.HeldItem is not { } item || !CanMoveStorageItem(item))
            throw new InvalidOperationException("This held item is outside the supported PC transfer rules.");
        _storageItemOrigin = point;
        _storageItemOwner = member;
        BeginStorageItemMotion(StorageItemMotionKind.Take,item);
    }

    private void WriteStorageItemOwner(StorageLocation point, PartyPokemon before, PartyPokemon after)
    {
        if (point.Party) state.Party.UpdateSlot(point.Slot, _ => after);
        else StorageOwner.Storage.ReplaceFromPc(new(point.Box, point.Slot), before, after);
    }

    private void MoveStorageItemFromHand()
    {
        var origin = _storageItemOrigin!;
        var target = StoragePoint;
        var source = _storageItemOwner!;
        var destination = AtStoragePoint(target) ?? throw new InvalidOperationException("Select a POKéMON.");
        if (!ReferenceEquals(AtStoragePoint(origin), source))
            throw new InvalidOperationException("The Pokémon holding the reserved item changed.");
        var item = source.HeldItem!.Value;
        var displaced = origin == target ? null : destination.HeldItem;
        if (displaced is { } prior && !CanMoveStorageItem(prior))
            throw new InvalidOperationException("The destination item cannot be moved.");
        if (origin != target)
        {
            var updatedSource = (source with { HeldItem = displaced }).Validate();
            var updatedTarget = (destination with { HeldItem = item }).Validate();
            WriteStorageItemOwner(origin, source, updatedSource);
            WriteStorageItemOwner(target, destination, updatedTarget);
            if (displaced is not null) _storageItemOwner = updatedSource;
        }
        if (displaced is null) ClearStorageItemHand();
        string notice = displaced is { } moving
            ? SourcePcUi.FormatStorageMessage("MSG_CHANGED_TO_ITEM", Definition(moving).Name)
            : SourcePcUi.FormatStorageMessage("MSG_ITEM_IS_HELD", Definition(item).Name);
        BeginStorageItemMotion(displaced.HasValue?StorageItemMotionKind.Switch:StorageItemMotionKind.Give,
            item,displaced,notice);
    }

    private void BeginStorageItemBagPrompt()
    {
        _storageItemBagPrompt = true;
        _storageItemYes = true;
        PlayBoxSelect();
    }

    private bool HandleStorageItemBagPrompt(CampaignMenuCommand command)
    {
        if (!_storageItemBagPrompt) return false;
        if (command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
            _storageItemYes = command == CampaignMenuCommand.Up;
        else if (command == CampaignMenuCommand.Cancel || command == CampaignMenuCommand.Confirm && !_storageItemYes)
            _storageItemBagPrompt = false;
        else if (command == CampaignMenuCommand.Confirm)
        {
            var origin = _storageItemOrigin!;
            if (!ReferenceEquals(AtStoragePoint(origin), _storageItemOwner))
                throw new InvalidOperationException("The Pokémon holding the reserved item changed.");
            var item=_storageItemOwner!.HeldItem!.Value;
            var result = _items.ChangeHeld(origin.Party ? origin.Slot : null,
                origin.Party ? null : new(origin.Box, origin.Slot), null);
            _storageItemBagPrompt = false;
            if (result.Accepted)
            {
                ClearStorageItemHand();
                BeginStorageItemMotion(StorageItemMotionKind.PutAway,item);
            }
            else _storageNotice = SourcePcUi.FormatStorageMessage("MSG_BAG_FULL");
        }
        _revision++;
        return true;
    }
}

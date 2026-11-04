using Emerald.Core;

namespace Emerald.Application;

public sealed record StorageItemHand005(ItemId Item, bool Party, int Box, int Slot, bool PutInBag, bool Yes);
public sealed record StorageItemInfo005(string Description, int Columns);
public enum StorageItemMotionKind005 { Take, Give, Switch, Bag, PutAway }
public sealed record StorageItemMotion005(StorageItemMotionKind005 Kind,ItemId Item,ItemId? Incoming,int Frame);

public sealed partial class CampaignMenuSession001
{
    private StoragePoint005? _storageItemOrigin005;
    private PartyPokemon? _storageItemOwner005;
    private bool _storageItemBagPrompt005, _storageItemYes005;
    private string? _storageItemDescription005;
    private int _storageItemColumns005;
    private bool _storageItemInfoClosing005;
    private StorageItemMotion005? _storageItemMotion005;
    private string? _storageItemMotionNotice005;

    private void BeginStorageItemMotion005(StorageItemMotionKind005 kind,ItemId item,ItemId? incoming=null,string? notice=null)
    {
        _storageItemMotion005=new(kind,item,incoming,0);
        _storageItemMotionNotice005=notice;
        _storageNotice005=null;
        PlayBoxSelect005();
    }

    private bool TickStorageItemMotion005()
    {
        if(_page!="Storage"||_storageItemMotion005 is not {} motion)return false;
        int duration=motion.Kind switch
        {StorageItemMotionKind005.Bag=>8,StorageItemMotionKind005.PutAway=>16,_=>12};
        if(motion.Frame+1<duration)_storageItemMotion005=motion with{Frame=motion.Frame+1};
        else
        {
            _storageItemMotion005=null;
            _storageNotice005=_storageItemMotionNotice005;
            _storageItemMotionNotice005=null;
        }
        _revision++;
        return true;
    }

    private void OpenStorageItemInfo005(ItemId item)
    {
        _storageItemDescription005 = Definition(item).Description;
        _storageItemColumns005 = 0;
        _storageItemInfoClosing005 = false;
        SourceSounds005?.Play(_eventOwner ?? "storage-item-info", "SE_WIN_OPEN");
    }

    private bool TickStorageItemInfo005()
    {
        if (_storageItemDescription005 is null) return false;
        if (_storageItemInfoClosing005)
        {
            if (--_storageItemColumns005 == 0) _storageItemDescription005 = null;
        }
        else if (_storageItemColumns005 < 21) _storageItemColumns005++;
        else return true;
        _revision++;
        return true;
    }

    private bool HandleStorageItemInfo005(CampaignMenuCommand001 command)
    {
        if (_storageItemDescription005 is null) return false;
        if (!_storageItemInfoClosing005 && _storageItemColumns005 == 21 &&
            command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel or
                CampaignMenuCommand001.Up or CampaignMenuCommand001.Down or CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)
        {
            _storageItemInfoClosing005 = true;
            SourceSounds005?.Play(_eventOwner ?? "storage-item-info", "SE_WIN_OPEN");
            _revision++;
        }
        return true;
    }

    private StorageItemHand005? StorageItemHandView005() => _storageItemOwner005?.HeldItem is { } item
        ? new(item, _storageItemOrigin005!.Party, _storageItemOrigin005.Box, _storageItemOrigin005.Slot,
            _storageItemBagPrompt005, _storageItemYes005) : null;

    private void ClearStorageItemHand005()
    {
        _storageItemOrigin005 = null;
        _storageItemOwner005 = null;
        _storageItemBagPrompt005 = false;
    }

    private string[] StorageItemActions005(PartyPokemon member)
    {
        var equipped = _storageItemOrigin005 == StoragePoint ? null : member.HeldItem;
        if (_storageItemOwner005 is not null)
            return equipped is null ? ["GIVE", "CANCEL"] :
                CanMoveStorageItem005(equipped.Value) ? ["SWITCH", "CANCEL"] : [];
        if (equipped is null) return ["GIVE", "CANCEL"];
        if (CanMoveStorageItem005(equipped.Value))
            return Definition(equipped.Value).Description.Length>0 ? ["TAKE", "BAG", "INFO", "CANCEL"] : ["TAKE", "BAG", "CANCEL"];
        return [];
    }

    private static bool CanMoveStorageItem005(ItemId item)
    {
        if (SourceStorageReleaseRules005.IsMail(item)) return false;
        try { return CampaignItemServices001.Describe(item).OrdinaryTransferReviewed; }
        catch (KeyNotFoundException) { return false; }
    }

    private void BeginStorageItemHand005()
    {
        var point = StoragePoint;
        var member = AtStoragePoint005(point)!;
        if (member.HeldItem is not { } item || !CanMoveStorageItem005(item))
            throw new InvalidOperationException("This held item is outside the supported PC transfer rules.");
        _storageItemOrigin005 = point;
        _storageItemOwner005 = member;
        BeginStorageItemMotion005(StorageItemMotionKind005.Take,item);
    }

    private void WriteStorageItemOwner005(StoragePoint005 point, PartyPokemon before, PartyPokemon after)
    {
        if (point.Party) state.Party.UpdateSlot(point.Slot, _ => after);
        else StorageOwner005.Storage.ReplaceFromPc005(new(point.Box, point.Slot), before, after);
    }

    private void MoveStorageItemFromHand005()
    {
        var origin = _storageItemOrigin005!;
        var target = StoragePoint;
        var source = _storageItemOwner005!;
        var destination = AtStoragePoint005(target) ?? throw new InvalidOperationException("Select a POKéMON.");
        if (!ReferenceEquals(AtStoragePoint005(origin), source))
            throw new InvalidOperationException("The Pokémon holding the reserved item changed.");
        var item = source.HeldItem!.Value;
        var displaced = origin == target ? null : destination.HeldItem;
        if (displaced is { } prior && !CanMoveStorageItem005(prior))
            throw new InvalidOperationException("The destination item cannot be moved.");
        if (origin != target)
        {
            var updatedSource = (source with { HeldItem = displaced }).Validate();
            var updatedTarget = (destination with { HeldItem = item }).Validate();
            WriteStorageItemOwner005(origin, source, updatedSource);
            WriteStorageItemOwner005(target, destination, updatedTarget);
            if (displaced is not null) _storageItemOwner005 = updatedSource;
        }
        if (displaced is null) ClearStorageItemHand005();
        string notice = displaced is { } moving
            ? SourcePcUi005.StorageMessage005("MSG_CHANGED_TO_ITEM", Definition(moving).Name)
            : SourcePcUi005.StorageMessage005("MSG_ITEM_IS_HELD", Definition(item).Name);
        BeginStorageItemMotion005(displaced.HasValue?StorageItemMotionKind005.Switch:StorageItemMotionKind005.Give,
            item,displaced,notice);
    }

    private void BeginStorageItemBagPrompt005()
    {
        _storageItemBagPrompt005 = true;
        _storageItemYes005 = true;
        PlayBoxSelect005();
    }

    private bool HandleStorageItemBagPrompt005(CampaignMenuCommand001 command)
    {
        if (!_storageItemBagPrompt005) return false;
        if (command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
            _storageItemYes005 = command == CampaignMenuCommand001.Up;
        else if (command == CampaignMenuCommand001.Cancel || command == CampaignMenuCommand001.Confirm && !_storageItemYes005)
            _storageItemBagPrompt005 = false;
        else if (command == CampaignMenuCommand001.Confirm)
        {
            var origin = _storageItemOrigin005!;
            if (!ReferenceEquals(AtStoragePoint005(origin), _storageItemOwner005))
                throw new InvalidOperationException("The Pokémon holding the reserved item changed.");
            var item=_storageItemOwner005!.HeldItem!.Value;
            var result = _items.ChangeHeld005(origin.Party ? origin.Slot : null,
                origin.Party ? null : new(origin.Box, origin.Slot), null);
            _storageItemBagPrompt005 = false;
            if (result.Accepted)
            {
                ClearStorageItemHand005();
                BeginStorageItemMotion005(StorageItemMotionKind005.PutAway,item);
            }
            else _storageNotice005 = SourcePcUi005.StorageMessage005("MSG_BAG_FULL");
        }
        _revision++;
        return true;
    }
}

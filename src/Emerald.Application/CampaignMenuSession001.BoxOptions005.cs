using Emerald.Core;

namespace Emerald.Application;

public sealed record StorageBoxChooser005(int Index, string Name, int Occupancy);
public sealed record StorageBoxOptions005(IReadOnlyList<string> Entries, int Selection, string Message,
    StorageBoxChooser005? Chooser);
public sealed record StorageBoxScroll005(string Name, int Wallpaper, IReadOnlyList<StoredPokemon> Members,
    int Offset, int IncomingOffset);

public sealed record StorageWithdrawView005(int PartyOffsetY,int HandOffsetY);

public sealed partial class CampaignMenuSession001
{
    private enum BoxDialog005 { None, Options, Jump, Themes, Wallpapers, Deposit }
    private static readonly string[] BoxActions005 = ["JUMP", "WALLPAPER", "NAME", "CANCEL"];
    private static readonly string[] Themes005 = ["SCENERY 1", "SCENERY 2", "SCENERY 3", "ETCETERA"];
    private static readonly string[] WaldaThemes005 = [..Themes005, "FRIENDS"];
    private static readonly string[][] Wallpapers005 =
    [
        ["FOREST", "CITY", "DESERT", "SAVANNA"],
        ["CRAG", "VOLCANO", "SNOW", "CAVE"],
        ["BEACH", "SEAFLOOR", "RIVER", "SKY"],
        ["POLKA-DOT", "POKéCENTER", "MACHINE", "SIMPLE"]
    ];
    private BoxDialog005 _boxDialog005;
    private int _boxDialogSelection005, _boxTheme005, _boxCandidate005, _lastDepositBox005;
    private StoragePoint005? _boxDepositPoint005;
    private PartyPokemon? _boxDepositMember005;
    private int? _boxScrollTarget005;
    private int _boxScrollFrame005, _boxScrollDirection005;
    private int? _wallpaperChangeTick005;
    private byte _previousWallpaper005;
    public PokemonNicknameEditor005? BoxNameEditor005 { get; private set; }

    private StorageBoxScroll005? BoxScrollView005()
    {
        if (_boxScrollTarget005 is not { } target) return null;
        int offset = -6 * _boxScrollDirection005 * _boxScrollFrame005;
        return new(StorageOwner005.BoxNames[target], StorageOwner005.Wallpapers[target],
            VisibleBoxMembers005(target),
            offset, offset + 192 * _boxScrollDirection005);
    }

    private void BeginBoxJump005()
    {
        int current = StorageOwner005.Storage.CurrentBox;
        if (_boxCandidate005 == current) return;
        int count = PokemonStorageRules.BoxCount;
        BeginBoxScroll005(_boxCandidate005,(_boxCandidate005-current+count)%count<count/2?1:-1);
    }

    private void BeginBoxScroll005(int target,int direction)
    {
        _boxScrollDirection005=direction;
        _boxScrollTarget005=target;
        _boxScrollFrame005 = 0;
    }

    private bool TickBoxScroll005()
    {
        if (_page != "Storage" || _boxScrollTarget005 is not { } target) return false;
        if (++_boxScrollFrame005 >= 32)
        {
            StorageOwner005.Storage.SelectBox(target);
            _boxScrollTarget005 = null;
        }
        _revision++;
        return true;
    }

    private void BeginBoxDialog005(BoxDialog005 dialog)
    {
        _boxDialog005 = dialog;
        _boxDialogSelection005 = 0;
    }

    private void EndBoxDialog005()
    {
        _boxDialog005 = BoxDialog005.None;
        _boxDepositPoint005 = null;
        _boxDepositMember005 = null;
    }

    private StorageBoxOptions005? BoxOptionsView005()
    {
        if (_boxDialog005 == BoxDialog005.None) return null;
        var (entries, message) = _boxDialog005 switch
        {
            BoxDialog005.Options => (BoxActions005, "MSG_WHAT_YOU_DO"),
            BoxDialog005.Themes => (StorageOwner005.Walda.Unlocked ? WaldaThemes005 : Themes005, "MSG_PICK_A_THEME"),
            BoxDialog005.Wallpapers => (Wallpapers005[_boxTheme005], "MSG_PICK_A_WALLPAPER"),
            BoxDialog005.Deposit => (Array.Empty<string>(), "MSG_DEPOSIT_IN_WHICH_BOX"),
            _ => (Array.Empty<string>(), "MSG_JUMP_TO_WHICH_BOX")
        };
        StorageBoxChooser005? chooser = entries.Length == 0
            ? new(_boxCandidate005, StorageOwner005.BoxNames[_boxCandidate005],
                StorageOwner005.Storage.Snapshot().Members.Count(row =>
                    row.Slot.Box == _boxCandidate005 && row.Member.Personality != _storageHeld005?.Personality))
            : null;
        return new(Array.AsReadOnly(entries), _boxDialogSelection005, SourcePcUi005.StorageMessage005(message), chooser);
    }

    public bool SubmitBoxName005(long revision)
    {
        if (_page != "Storage" || revision != _revision || BoxNameEditor005 is not { Complete: true } editor) return false;
        if (editor.Result is { } name) StorageOwner005.RenameCurrentBox005(name);
        BoxNameEditor005 = null;
        _revision++;
        return true;
    }

    private bool HandleBoxDialog005(CampaignMenuCommand001 command)
    {
        if (_boxScrollTarget005 is not null || _wallpaperChangeTick005 is not null) return true;
        if (BoxNameEditor005 is { } editor)
        {
            editor.Handle(command);
            if (editor.Complete) SubmitBoxName005(_revision);
            else _revision++;
            return true;
        }
        if (_boxDialog005 == BoxDialog005.None) return false;
        var view = BoxOptionsView005()!;
        if (_storageNotice005 is not null)
        {
            if (command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel or
                CampaignMenuCommand001.Up or CampaignMenuCommand001.Down or CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)
                _storageNotice005 = null;
        }
        else if (command == CampaignMenuCommand001.Cancel)
        {
            PlayBoxSelect005();
            if (_boxDialog005 == BoxDialog005.Wallpapers) BeginBoxDialog005(BoxDialog005.Themes);
            else EndBoxDialog005();
        }
        else if (view.Chooser is not null)
        {
            if (command is CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)
            {
                PlayBoxSelect005();
                int count = PokemonStorageRules.BoxCount;
                _boxCandidate005 = (_boxCandidate005 + count + (command == CampaignMenuCommand001.Left ? -1 : 1)) % count;
            }
            else if (command == CampaignMenuCommand001.Confirm)
            {
                PlayBoxSelect005();
                if (_boxDialog005 == BoxDialog005.Deposit) ConfirmDepositBox005();
                else
                {
                    BeginBoxJump005();
                    EndBoxDialog005();
                }
            }
        }
        else if (command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
        {
            PlayBoxSelect005();
            int count = view.Entries.Count;
            _boxDialogSelection005 = (_boxDialogSelection005 + count + (command == CampaignMenuCommand001.Up ? -1 : 1)) % count;
        }
        else if (command == CampaignMenuCommand001.Confirm)
        {
            PlayBoxSelect005();
            switch (_boxDialog005)
            {
                case BoxDialog005.Options:
                    switch (_boxDialogSelection005)
                    {
                        case 0: _boxCandidate005 = StorageOwner005.Storage.CurrentBox; BeginBoxDialog005(BoxDialog005.Jump); break;
                        case 1: BeginBoxDialog005(BoxDialog005.Themes); break;
                        case 2: EndBoxDialog005(); BoxNameEditor005 = new(boxName: true); break;
                        default: EndBoxDialog005(); break;
                    }
                    break;
                case BoxDialog005.Themes:
                    if (_boxDialogSelection005 == Themes005.Length)
                        ChangeWallpaper005(WaldaWallpaper005.Friends);
                    else
                    {
                        _boxTheme005 = _boxDialogSelection005;
                        BeginBoxDialog005(BoxDialog005.Wallpapers);
                    }
                    break;
                case BoxDialog005.Wallpapers:
                    ChangeWallpaper005((byte)(_boxTheme005 * 4 + _boxDialogSelection005));
                    break;
            }
        }
        _revision++;
        return true;
    }

    private void ChangeWallpaper005(byte next)
    {
        _previousWallpaper005 = StorageOwner005.Wallpapers[StorageOwner005.Storage.CurrentBox];
        StorageOwner005.SetWallpaper005(next);
        _wallpaperChangeTick005 = 0;
        EndBoxDialog005();
    }

    private bool TickWallpaperChange005()
    {
        if (_page != "Storage" || _wallpaperChangeTick005 is not { } tick) return false;
        _wallpaperChangeTick005 = tick + 1 < 66 ? tick + 1 : null;
        _revision++;
        return true;
    }

    private int WallpaperFade005() => _wallpaperChangeTick005 is { } tick
        // BeginNormalPaletteFade(delay=1) advances by two after both BG/OBJ
        // banks, with an intervening delay tick. Source colors are RGB5.
        ? tick < 33 ? 2 * Math.Clamp((tick - 1) / 3, 0, 8)
            : 16 - 2 * Math.Clamp((tick - 33) / 3, 0, 8)
        : 0;

    private void PlayBoxSelect005() => SourceSounds005?.Play(_eventOwner ?? "storage-box-options", "SE_SELECT");

    private void BeginDepositBox005()
    {
        var point = _storageHeldFrom005 ?? StoragePoint;
        var member = _storageHeld005 ?? AtStoragePoint005(point)!;
        if (point.Party&&!state.Party.UsableSlots().Any(slot => slot != point.Slot))
        {
            _storageNotice005 = SourcePcUi005.StorageMessage005("MSG_LAST_POKE");
            SourceSounds005?.Play(_eventOwner ?? "storage-box-options", "SE_FAILURE");
            return;
        }
        if (member.HeldItem is { } item && SourceStorageReleaseRules005.IsMail(item))
        {
            _storageNotice005 = SourcePcUi005.StorageMessage005("MSG_PLEASE_REMOVE_MAIL");
            SourceSounds005?.Play(_eventOwner ?? "storage-box-options", "SE_FAILURE");
            return;
        }
        _boxDepositPoint005 = point;
        _boxDepositMember005 = member;
        _boxCandidate005 = _lastDepositBox005;
        BeginBoxDialog005(BoxDialog005.Deposit);
    }

    private void ConfirmDepositBox005()
    {
        var point = _boxDepositPoint005!;
        if (!ReferenceEquals(AtStoragePoint005(point), _boxDepositMember005))
        {
            EndBoxDialog005();
            _storageNotice005 = "The selected Pokémon changed before deposit.";
            return;
        }
        var storage = StorageOwner005.Storage;
        int free = Enumerable.Range(0, PokemonStorageRules.BoxSize).FirstOrDefault(slot =>
            storage.Get(new(_boxCandidate005, slot)) is null ||
            _storageHeldFrom005==new StoragePoint005(false,_boxCandidate005,slot), -1);
        if (free < 0)
        {
            _storageNotice005 = SourcePcUi005.StorageMessage005("MSG_BOX_IS_FULL");
            return;
        }
        if(_storageHeld005 is not null)
        {
            PlaceStorageHeldAt005(new(false,_boxCandidate005,free));
            if(_storageHeld005 is not null)return;
            state.Party.CompactForPc();
        }
        else StorageOwner005.Deposit(point.Slot, new(_boxCandidate005, free));
        _lastDepositBox005 = _boxCandidate005;
        _storagePosition005 = Math.Clamp(_storagePosition005,0,Math.Max(0,state.Party.Count-1));
        EndBoxDialog005();
    }

    private const int WithdrawPanelFrames005=20;
    private const int WithdrawHandFrames005=8;
    private int? _withdrawFrame005;
    private int _withdrawBoxCursor005,_withdrawPartySlot005;

    private StorageWithdrawView005? WithdrawView005()
    {
        if(_withdrawFrame005 is not {} frame)return null;
        int partyOffset=frame<WithdrawPanelFrames005?8*(frame-WithdrawPanelFrames005):
            -8*Math.Max(0,frame-WithdrawPanelFrames005-2*WithdrawHandFrames005);
        int handOffset=Math.Max(0,WithdrawHandFrames005-Math.Abs(frame-WithdrawPanelFrames005-WithdrawHandFrames005));
        return new(partyOffset,handOffset);
    }

    private void BeginWithdraw005()
    {
        // Expansion removes the moving member from its origin while it is
        // held. Here the durable origin remains reserved until placement.
        int reservedPartySlot=_storageHeldFrom005 is {Party:true} source?source.Slot:-1;
        _withdrawPartySlot005=Enumerable.Range(0,PartyState.MaxPartySize)
            .FirstOrDefault(slot=>slot==reservedPartySlot||state.Party.Slots[slot] is null,-1);
        if(_withdrawPartySlot005<0)
        {
            _storageNotice005=SourcePcUi005.StorageMessage005("MSG_PARTY_FULL");
            return;
        }
        if(_storageHeld005 is null)BeginStorageHold005();
        _withdrawBoxCursor005=_storagePosition005;
        _storageParty005=true;
        _withdrawFrame005=0;
        SourceSounds005?.Play(_eventOwner??"storage-withdraw","SE_WIN_OPEN");
    }

    private bool TickStorageWithdraw005()
    {
        if(_page!="Storage"||_withdrawFrame005 is not {} frame)return false;
        _withdrawFrame005=++frame;
        if(frame==WithdrawPanelFrames005)
        {
            _storageArea005="Party";
            _storagePosition005=_withdrawPartySlot005;
        }
        else if(frame==WithdrawPanelFrames005+WithdrawHandFrames005)
        {
            PlaceStorageHeld005();
            if(_storageHeld005 is not null)FinishStorageWithdraw005();
        }
        else if(frame==WithdrawPanelFrames005+2*WithdrawHandFrames005)PlayBoxSelect005();
        else if(frame==2*WithdrawPanelFrames005+2*WithdrawHandFrames005)
        {
            state.Party.CompactForPc();
            FinishStorageWithdraw005();
        }
        _revision++;
        return true;
    }

    private void FinishStorageWithdraw005()
    {
        _storageParty005=false;
        _storageArea005="Box";
        _storagePosition005=_withdrawBoxCursor005;
        _withdrawFrame005=null;
    }
}

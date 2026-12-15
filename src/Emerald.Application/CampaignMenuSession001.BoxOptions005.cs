using Emerald.Core;

namespace Emerald.Application;

public sealed record StorageBoxChooser(int Index, string Name, int Occupancy);
public sealed record StorageBoxOptions(IReadOnlyList<string> Entries, int Selection, string Message,
    StorageBoxChooser? Chooser);
public sealed record StorageBoxScroll(string Name, int Wallpaper, IReadOnlyList<StoredPokemon> Members,
    int Offset, int IncomingOffset);

public sealed record StorageWithdrawView(int PartyOffsetY,int HandOffsetY);

public sealed partial class CampaignMenuSession
{
    private enum BoxDialog { None, Options, Jump, Themes, Wallpapers, Deposit }
    private static readonly string[] BoxActions = ["JUMP", "WALLPAPER", "NAME", "CANCEL"];
    private static readonly string[] Themes = ["SCENERY 1", "SCENERY 2", "SCENERY 3", "ETCETERA"];
    private static readonly string[] WaldaThemes = [..Themes, "FRIENDS"];
    private static readonly string[][] Wallpapers =
    [
        ["FOREST", "CITY", "DESERT", "SAVANNA"],
        ["CRAG", "VOLCANO", "SNOW", "CAVE"],
        ["BEACH", "SEAFLOOR", "RIVER", "SKY"],
        ["POLKA-DOT", "POKéCENTER", "MACHINE", "SIMPLE"]
    ];
    private BoxDialog _boxDialog;
    private int _boxDialogSelection, _boxTheme, _boxCandidate, _lastDepositBox;
    private StorageLocation? _boxDepositPoint;
    private PartyPokemon? _boxDepositMember;
    private int? _boxScrollTarget;
    private int _boxScrollFrame, _boxScrollDirection;
    private int? _wallpaperChangeTick;
    private byte _previousWallpaper;
    public PokemonNicknameEditor? BoxNameEditor { get; private set; }

    private StorageBoxScroll? BoxScrollView()
    {
        if (_boxScrollTarget is not { } target) return null;
        int offset = -6 * _boxScrollDirection * _boxScrollFrame;
        return new(StorageOwner.BoxNames[target], StorageOwner.Wallpapers[target],
            VisibleBoxMembers(target),
            offset, offset + 192 * _boxScrollDirection);
    }

    private void BeginBoxJump()
    {
        int current = StorageOwner.Storage.CurrentBox;
        if (_boxCandidate == current) return;
        int count = PokemonStorageRules.BoxCount;
        BeginBoxScroll(_boxCandidate,(_boxCandidate-current+count)%count<count/2?1:-1);
    }

    private void BeginBoxScroll(int target,int direction)
    {
        _boxScrollDirection=direction;
        _boxScrollTarget=target;
        _boxScrollFrame = 0;
    }

    private bool TickBoxScroll()
    {
        if (_page != "Storage" || _boxScrollTarget is not { } target) return false;
        if (++_boxScrollFrame >= 32)
        {
            StorageOwner.Storage.SelectBox(target);
            _boxScrollTarget = null;
        }
        _revision++;
        return true;
    }

    private void BeginBoxDialog(BoxDialog dialog)
    {
        _boxDialog = dialog;
        _boxDialogSelection = 0;
    }

    private void EndBoxDialog()
    {
        _boxDialog = BoxDialog.None;
        _boxDepositPoint = null;
        _boxDepositMember = null;
    }

    private StorageBoxOptions? BoxOptionsView()
    {
        if (_boxDialog == BoxDialog.None) return null;
        var (entries, message) = _boxDialog switch
        {
            BoxDialog.Options => (BoxActions, "MSG_WHAT_YOU_DO"),
            BoxDialog.Themes => (StorageOwner.Walda.Unlocked ? WaldaThemes : Themes, "MSG_PICK_A_THEME"),
            BoxDialog.Wallpapers => (Wallpapers[_boxTheme], "MSG_PICK_A_WALLPAPER"),
            BoxDialog.Deposit => (Array.Empty<string>(), "MSG_DEPOSIT_IN_WHICH_BOX"),
            _ => (Array.Empty<string>(), "MSG_JUMP_TO_WHICH_BOX")
        };
        StorageBoxChooser? chooser = entries.Length == 0
            ? new(_boxCandidate, StorageOwner.BoxNames[_boxCandidate],
                StorageOwner.Storage.Snapshot().Members.Count(row =>
                    row.Slot.Box == _boxCandidate && row.Member.Personality != _storageHeld?.Personality))
            : null;
        return new(Array.AsReadOnly(entries), _boxDialogSelection, SourcePcUi.FormatStorageMessage(message), chooser);
    }

    public bool SubmitBoxName(long revision)
    {
        if (_page != "Storage" || revision != _revision || BoxNameEditor is not { Complete: true } editor) return false;
        if (editor.Result is { } name) StorageOwner.RenameCurrentBox(name);
        BoxNameEditor = null;
        _revision++;
        return true;
    }

    private bool HandleBoxDialog(CampaignMenuCommand command)
    {
        if (_boxScrollTarget is not null || _wallpaperChangeTick is not null) return true;
        if (BoxNameEditor is { } editor)
        {
            editor.Handle(command);
            if (editor.Complete) SubmitBoxName(_revision);
            else _revision++;
            return true;
        }
        if (_boxDialog == BoxDialog.None) return false;
        var view = BoxOptionsView()!;
        if (_storageNotice is not null)
        {
            if (command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel or
                CampaignMenuCommand.Up or CampaignMenuCommand.Down or CampaignMenuCommand.Left or CampaignMenuCommand.Right)
                _storageNotice = null;
        }
        else if (command == CampaignMenuCommand.Cancel)
        {
            PlayBoxSelect();
            if (_boxDialog == BoxDialog.Wallpapers) BeginBoxDialog(BoxDialog.Themes);
            else EndBoxDialog();
        }
        else if (view.Chooser is not null)
        {
            if (command is CampaignMenuCommand.Left or CampaignMenuCommand.Right)
            {
                PlayBoxSelect();
                int count = PokemonStorageRules.BoxCount;
                _boxCandidate = (_boxCandidate + count + (command == CampaignMenuCommand.Left ? -1 : 1)) % count;
            }
            else if (command == CampaignMenuCommand.Confirm)
            {
                PlayBoxSelect();
                if (_boxDialog == BoxDialog.Deposit) ConfirmDepositBox();
                else
                {
                    BeginBoxJump();
                    EndBoxDialog();
                }
            }
        }
        else if (command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
        {
            PlayBoxSelect();
            int count = view.Entries.Count;
            _boxDialogSelection = (_boxDialogSelection + count + (command == CampaignMenuCommand.Up ? -1 : 1)) % count;
        }
        else if (command == CampaignMenuCommand.Confirm)
        {
            PlayBoxSelect();
            switch (_boxDialog)
            {
                case BoxDialog.Options:
                    switch (_boxDialogSelection)
                    {
                        case 0: _boxCandidate = StorageOwner.Storage.CurrentBox; BeginBoxDialog(BoxDialog.Jump); break;
                        case 1: BeginBoxDialog(BoxDialog.Themes); break;
                        case 2: EndBoxDialog(); BoxNameEditor = new(boxName: true); break;
                        default: EndBoxDialog(); break;
                    }
                    break;
                case BoxDialog.Themes:
                    if (_boxDialogSelection == Themes.Length)
                        ChangeWallpaper(WaldaWallpaper.Friends);
                    else
                    {
                        _boxTheme = _boxDialogSelection;
                        BeginBoxDialog(BoxDialog.Wallpapers);
                    }
                    break;
                case BoxDialog.Wallpapers:
                    ChangeWallpaper((byte)(_boxTheme * 4 + _boxDialogSelection));
                    break;
            }
        }
        _revision++;
        return true;
    }

    private void ChangeWallpaper(byte next)
    {
        _previousWallpaper = StorageOwner.Wallpapers[StorageOwner.Storage.CurrentBox];
        StorageOwner.SetWallpaper(next);
        _wallpaperChangeTick = 0;
        EndBoxDialog();
    }

    private bool TickWallpaperChange()
    {
        if (_page != "Storage" || _wallpaperChangeTick is not { } tick) return false;
        _wallpaperChangeTick = tick + 1 < 66 ? tick + 1 : null;
        _revision++;
        return true;
    }

    private int ComputeWallpaperFade() => _wallpaperChangeTick is { } tick
        // BeginNormalPaletteFade(delay=1) advances by two after both BG/OBJ
        // banks, with an intervening delay tick. Source colors are RGB5.
        ? tick < 33 ? 2 * Math.Clamp((tick - 1) / 3, 0, 8)
            : 16 - 2 * Math.Clamp((tick - 33) / 3, 0, 8)
        : 0;

    private void PlayBoxSelect() => SourceSounds?.Play(_eventOwner ?? "storage-box-options", "SE_SELECT");

    private void BeginDepositBox()
    {
        var point = _storageHeldFrom ?? StoragePoint;
        var member = _storageHeld ?? AtStoragePoint(point)!;
        if (point.Party&&!state.Party.UsableSlots().Any(slot => slot != point.Slot))
        {
            _storageNotice = SourcePcUi.FormatStorageMessage("MSG_LAST_POKE");
            SourceSounds?.Play(_eventOwner ?? "storage-box-options", "SE_FAILURE");
            return;
        }
        if (member.HeldItem is { } item && SourceStorageReleaseRules.IsMail(item))
        {
            _storageNotice = SourcePcUi.FormatStorageMessage("MSG_PLEASE_REMOVE_MAIL");
            SourceSounds?.Play(_eventOwner ?? "storage-box-options", "SE_FAILURE");
            return;
        }
        _boxDepositPoint = point;
        _boxDepositMember = member;
        _boxCandidate = _lastDepositBox;
        BeginBoxDialog(BoxDialog.Deposit);
    }

    private void ConfirmDepositBox()
    {
        var point = _boxDepositPoint!;
        if (!ReferenceEquals(AtStoragePoint(point), _boxDepositMember))
        {
            EndBoxDialog();
            _storageNotice = "The selected Pokémon changed before deposit.";
            return;
        }
        var storage = StorageOwner.Storage;
        int free = Enumerable.Range(0, PokemonStorageRules.BoxSize).FirstOrDefault(slot =>
            storage.Get(new(_boxCandidate, slot)) is null ||
            _storageHeldFrom==new StorageLocation(false,_boxCandidate,slot), -1);
        if (free < 0)
        {
            _storageNotice = SourcePcUi.FormatStorageMessage("MSG_BOX_IS_FULL");
            return;
        }
        if(_storageHeld is not null)
        {
            PlaceStorageHeldAt(new(false,_boxCandidate,free));
            if(_storageHeld is not null)return;
            state.Party.CompactForPc();
        }
        else StorageOwner.Deposit(point.Slot, new(_boxCandidate, free));
        _lastDepositBox = _boxCandidate;
        _storagePosition = Math.Clamp(_storagePosition,0,Math.Max(0,state.Party.Count-1));
        EndBoxDialog();
    }

    private const int WithdrawPanelFrames=20;
    private const int WithdrawHandFrames=8;
    private int? _withdrawFrame;
    private int _withdrawBoxCursor,_withdrawPartySlot;

    private StorageWithdrawView? WithdrawView()
    {
        if(_withdrawFrame is not {} frame)return null;
        int partyOffset=frame<WithdrawPanelFrames?8*(frame-WithdrawPanelFrames):
            -8*Math.Max(0,frame-WithdrawPanelFrames-2*WithdrawHandFrames);
        int handOffset=Math.Max(0,WithdrawHandFrames-Math.Abs(frame-WithdrawPanelFrames-WithdrawHandFrames));
        return new(partyOffset,handOffset);
    }

    private void BeginWithdraw()
    {
        // Expansion removes the moving member from its origin while it is
        // held. Here the durable origin remains reserved until placement.
        int reservedPartySlot=_storageHeldFrom is {Party:true} source?source.Slot:-1;
        _withdrawPartySlot=Enumerable.Range(0,PartyState.MaxPartySize)
            .FirstOrDefault(slot=>slot==reservedPartySlot||state.Party.Slots[slot] is null,-1);
        if(_withdrawPartySlot<0)
        {
            _storageNotice=SourcePcUi.FormatStorageMessage("MSG_PARTY_FULL");
            return;
        }
        if(_storageHeld is null)BeginStorageHold();
        _withdrawBoxCursor=_storagePosition;
        _storageParty=true;
        _withdrawFrame=0;
        SourceSounds?.Play(_eventOwner??"storage-withdraw","SE_WIN_OPEN");
    }

    private bool TickStorageWithdraw()
    {
        if(_page!="Storage"||_withdrawFrame is not {} frame)return false;
        _withdrawFrame=++frame;
        if(frame==WithdrawPanelFrames)
        {
            _storageArea="Party";
            _storagePosition=_withdrawPartySlot;
        }
        else if(frame==WithdrawPanelFrames+WithdrawHandFrames)
        {
            PlaceStorageHeld();
            if(_storageHeld is not null)FinishStorageWithdraw();
        }
        else if(frame==WithdrawPanelFrames+2*WithdrawHandFrames)PlayBoxSelect();
        else if(frame==2*WithdrawPanelFrames+2*WithdrawHandFrames)
        {
            state.Party.CompactForPc();
            FinishStorageWithdraw();
        }
        _revision++;
        return true;
    }

    private void FinishStorageWithdraw()
    {
        _storageParty=false;
        _storageArea="Box";
        _storagePosition=_withdrawBoxCursor;
        _withdrawFrame=null;
    }
}

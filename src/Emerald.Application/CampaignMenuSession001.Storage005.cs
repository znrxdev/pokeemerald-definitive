using Emerald.Core;

namespace Emerald.Application;

public sealed record StorageView(string Mode,int Box,string BoxName,int Wallpaper,bool PartyVisible,
    string Area,int Position,PartyPokemon? Selected,PartyPokemon? Held,IReadOnlyList<StoredPokemon> BoxMembers,
    IReadOnlyList<PartyPokemonSnapshot> Party,IReadOnlyList<string> Actions,int ActionSelection,
    string? Notice,CampaignPokemonSummary? Summary)
{
    public PokemonMarkingsView? Markings { get; init; }
    public StorageReleaseView? Release { get; init; }
    public StorageBoxOptions? BoxOptions { get; init; }
    public StorageBoxScroll? BoxScroll { get; init; }
    public StorageItemHand? ItemHand { get; init; }
    public StorageItemInfo? ItemInfo { get; init; }
    public bool QuickAction { get; init; }
    public StorageGroupView? Group { get; init; }
    public StorageWithdrawView? Withdrawal { get; init; }
    public StorageItemMotion? ItemMotion { get; init; }
    public WaldaWallpaper? FriendsWallpaper { get; init; }
    public int WallpaperFade { get; init; }
    public bool WallpaperChanging { get; init; }
    public StorageExitPrompt? ExitPrompt { get; init; }
}

public sealed partial class CampaignMenuSession
{
    private sealed record StorageLocation(bool Party,int Box,int Slot);
    private string _storageMode="OPTION_MOVE_MONS",_storageArea="Box";
    private int _storagePosition,_storageAction,_storageSummaryPage;
    private int _storagePartyHorizontal=1;
    private int? _storageSummarySelected;
    private bool _storageParty,_storageActions;
    private bool _storageQuickAction;
    private StorageExitPrompt? _storageExitPrompt;
    private StorageLocation? _storageHeldFrom;
    private PartyPokemon? _storageHeld;
    private string? _storageNotice;
    private StorageLocation? _storageGiveTarget;
    private PokemonMarkingsMenu? _storageMarkings;
    private StorageLocation? _storageMarkingsTarget;
    private PartyPokemon? _storageMarkingsExpected;
    private CampaignServicesStateOwner StorageOwner=>state.CampaignServices
        ??throw new NotSupportedException("This save lacks the explicit campaign storage owner.");
    private StorageLocation StoragePoint=>_storageArea=="Party"?new(true,-1,_storagePosition):
        new(false,StorageOwner.Storage.CurrentBox,_storagePosition);
    private PartyPokemon? AtStoragePoint(StorageLocation point)=>point.Party?state.Party.Slots[point.Slot]
        :StorageOwner.Storage.Get(new(point.Box,point.Slot));
    private PartyPokemon? StorageSummaryMember() => _storageHeld ?? AtStoragePoint(StoragePoint);
    private void OpenStorage(string option)
    {
        _=StorageOwner;
        _storageMode=option;_storageParty=option=="OPTION_DEPOSIT";
        _storageArea=_storageParty?"Party":"Box";_storagePosition=0;
        _storagePartyHorizontal=1;
        _storageHeld=null;_storageHeldFrom=null;_storageNotice=null;_storageActions=false;
        _storageMarkings=null;_storageMarkingsTarget=null;_storageMarkingsExpected=null;Set("Storage");
        _storageReleasePhase=null;_storageReleaseTarget=null;_storageReleaseMember=null;
        EndBoxDialog();BoxNameEditor=null;_boxScrollTarget=null;_wallpaperChangeTick=null;
        ClearStorageItemHand();
        _storageItemDescription=null;
        _storageItemMotion=null;_storageItemMotionNotice=null;
        _storageQuickAction=false;
        _storageExitPrompt=null;
        ClearStorageGroup();
        _withdrawFrame=null;
        SourceSounds?.Play(_eventOwner??"storage-open","SE_PC_LOGIN");
    }
    private string[] StorageActions()
    {
        if(_storageHeld is not null)
        {
            if(_storageArea is not("Party" or "Box"))return [];
            string placement=StoragePoint==_storageHeldFrom||AtStoragePoint(StoragePoint) is null?"PLACE":"SHIFT";
            return [placement,"SUMMARY",_storageArea=="Party"?"STORE":"WITHDRAW","MARK","RELEASE","CANCEL"];
        }
        var mon=AtStoragePoint(StoragePoint);if(mon is null)return [];
        if(_storageMode=="OPTION_MOVE_ITEMS")return StorageItemActions(mon);
        if(_storageMode=="OPTION_DEPOSIT")return ["STORE","SUMMARY","MARK","RELEASE","CANCEL"];
        if(_storageMode=="OPTION_WITHDRAW")return ["WITHDRAW","SUMMARY","MARK","RELEASE","CANCEL"];
        return _storageArea=="Party"?["MOVE","SUMMARY","STORE","MARK","RELEASE","CANCEL"]:
            ["MOVE","SUMMARY","WITHDRAW","MARK","RELEASE","CANCEL"];
    }
    private StorageView StorageView()
    {
        int box=StorageOwner.Storage.CurrentBox;
        var member=_storageArea=="Box"||_storageArea=="Party"&&_storagePosition<6
            ?AtStoragePoint(StoragePoint):null;
        var summaryMember=_page=="StorageSummary"?StorageSummaryMember():null;
        int wallpaper = _wallpaperChangeTick is < 33 ? _previousWallpaper : StorageOwner.Wallpapers[box];
        return new(_storageMode,box,StorageOwner.BoxNames[box],wallpaper,_storageParty,
            _storageArea,_storagePosition,member,_storageHeld,
            VisibleBoxMembers(box),
            state.Party.Snapshot().Slots.OfType<PartyPokemonSnapshot>().ToArray(),
            _storageActions?StorageActions():[],_storageAction,_storageNotice,
            summaryMember is not null?CampaignPokemonSummary.Create(summaryMember,_storageSummaryPage,_storageSummarySelected,null,state.PlayerIdentity,playerName?.Invoke(),CurrentAvatar)
                with{CanRename=false,LockedMoves=true}:null)
        { Markings = _storageMarkings?.Snapshot, Release = ReleaseView(),
            BoxOptions = BoxOptionsView(), BoxScroll = BoxScrollView(), ItemHand=StorageItemHandView(),
            ItemInfo = _storageItemDescription is {} description ? new(description,_storageItemColumns) : null,
            QuickAction = _storageQuickAction, Group = StorageGroupView(),Withdrawal=WithdrawView(),
            ItemMotion=_storageItemMotion, WallpaperFade=ComputeWallpaperFade(), WallpaperChanging=_wallpaperChangeTick.HasValue,
            ExitPrompt=_storageExitPrompt,
            FriendsWallpaper=wallpaper==WaldaWallpaper.Friends || (_boxScrollTarget is { } target &&
                StorageOwner.Wallpapers[target]==WaldaWallpaper.Friends) ? StorageOwner.Walda : null };
    }
    private bool HandleStorage(CampaignMenuCommand command)
    {
        if(_page=="StorageGiveBag")
        {
            if(command==CampaignMenuCommand.Cancel){Set("Storage");_revision++;return true;}
            return false;
        }
        if(_page is not ("Storage" or "StorageSummary"))return false;
        if(_page=="StorageSummary")
        {
            if(_storageSummarySelected is {} current)
            {
                if(command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
                {
                    int[] rows=Enumerable.Range(0,StorageSummaryMember()!.Moves.Count).Append(4).ToArray();
                    _storageSummarySelected=rows[(Array.IndexOf(rows,current)+(command==CampaignMenuCommand.Up?rows.Length-1:1))%rows.Length];
                }
                else if(command==CampaignMenuCommand.Cancel||command==CampaignMenuCommand.Confirm&&current==4)_storageSummarySelected=null;
            }
            else if(command is CampaignMenuCommand.Left or CampaignMenuCommand.Right)
                _storageSummaryPage=Math.Clamp(_storageSummaryPage+(command==CampaignMenuCommand.Left?-1:1),0,3);
            else if(command==CampaignMenuCommand.Cancel)Set("Storage");
            else if(command==CampaignMenuCommand.Confirm)
            {if(_storageSummaryPage==0)Set("Storage");else if(_storageSummaryPage>=2)_storageSummarySelected=0;}
            _revision++;return true;
        }
        if(_withdrawFrame.HasValue||_storageItemMotion is not null||HandleStorageRelease(command)||HandleBoxDialog(command)||HandleStorageItemBagPrompt(command)||
            HandleStorageItemInfo(command)||HandleStorageGroup(command))return true;
        if (HandleStorageExitPrompt(command)) return true;
        if(_storageMarkings is not null)
        {
            if(command is CampaignMenuCommand.Up or CampaignMenuCommand.Down or CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)
                SourceSounds?.Play(_eventOwner??"storage-markings", "SE_SELECT");
            _storageMarkings.Handle(command);
            if(_storageMarkings.IsComplete)
            {
                var editor=_storageMarkings;var target=_storageMarkingsTarget!;var expected=_storageMarkingsExpected!;
                _storageMarkings=null;_storageMarkingsTarget=null;_storageMarkingsExpected=null;_storageNotice=null;
                if(editor.Accepted)
                {
                    try
                    {
                        StorageOwner.SetMarkings(target.Party?target.Slot:null,target.Party?null:new(target.Box,target.Slot),expected,editor.Result);
                        if(target==_storageHeldFrom&&ReferenceEquals(expected,_storageHeld))
                            _storageHeld=AtStoragePoint(target);
                    }
                    catch(InvalidOperationException ex){_storageNotice=ex.Message;}
                }
            }
            _revision++;return true;
        }
        if(_storageNotice is not null)
        {if(command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel or CampaignMenuCommand.Up or CampaignMenuCommand.Down or CampaignMenuCommand.Left or CampaignMenuCommand.Right)_storageNotice=null;_revision++;return true;}
        if(_storageActions)
        {
            string[] actions=StorageActions();
            if(command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
                _storageAction=(_storageAction+(command==CampaignMenuCommand.Up?actions.Length-1:1))%actions.Length;
            else if(command==CampaignMenuCommand.Cancel)_storageActions=false;
            else if(command==CampaignMenuCommand.Confirm)
            {
                string action=actions[_storageAction];_storageActions=false;
                ApplyStorageAction(action);
            }
            _revision++;return true;
        }
        if(command==CampaignMenuCommand.Cancel)
        {
            if(_storageItemOwner is not null)BeginStorageItemBagPrompt();
            else if(_storageHeld is not null)
            {
                if((_storageArea=="Box"||_storageArea=="Party"&&_storagePosition<6) &&
                    (StoragePoint==_storageHeldFrom||AtStoragePoint(StoragePoint) is null))
                    PlaceStorageHeld();
            }
            else if(_storageParty&&_storageMode!="OPTION_DEPOSIT")
            {state.Party.CompactForPc();_storageParty=false;_storageArea="Box";_storagePosition=0;}
            else BeginStorageExitPrompt(continueQuestion: true);
        }
        else if(command is CampaignMenuCommand.Left or CampaignMenuCommand.Right&&_storageArea=="Title")
            ChangeBox(command==CampaignMenuCommand.Left?-1:1);
        else if(command==CampaignMenuCommand.Confirm)
        {
            if(_storageArea=="Party"&&_storagePosition==6)
            {
                if(_storageMode=="OPTION_DEPOSIT")BeginStorageExitPrompt(continueQuestion:false);
                else HideStorageParty();
            }
            else if(_storageArea=="Buttons")
            {
                if(_storagePosition==0)
                {
                    _storageParty=true;_storageArea="Party";_storagePosition=0;
                    _storagePartyHorizontal=1;
                    if(_storageHeld is not null)
                        _storagePosition=Enumerable.Range(0,6).FirstOrDefault(slot=>state.Party.Slots[slot] is null||
                            _storageHeldFrom is {Party:true} origin&&origin.Slot==slot,5);
                    SourceSounds?.Play(_eventOwner??"storage-party","SE_WIN_OPEN");
                }
                else if(_storageItemOwner is not null)BeginStorageItemBagPrompt();
                else if(_storageHeld is null) BeginStorageExitPrompt(continueQuestion: false);
                else
                {
                    _storageNotice=SourcePcUi.FormatStorageMessage("MSG_HOLDING_POKE");
                    SourceSounds?.Play(_eventOwner??"storage-close", "SE_FAILURE");
                }
            }
            else if(_storageArea=="Title")BeginBoxDialog(BoxDialog.Options);
            else if(StorageActions().FirstOrDefault() is {} first)
            {
                if(_storageQuickAction&&first=="MOVE"&&_storageArea=="Box")_groupAnchor=_storagePosition;
                else if(_storageQuickAction) ApplyStorageAction(first);
                else {_storageActions=true;_storageAction=0;}
            }
        }
        else if(command==CampaignMenuCommand.Select)
            _storageQuickAction=!_storageQuickAction;
        else MoveStorageCursor(command);
        _revision++;return true;
    }
    private void ApplyStorageAction(string action)
    {
        try
        {
            switch(action)
            {
                case "MOVE":BeginStorageHold();break;
                case "PLACE":case "SHIFT":PlaceStorageHeld();break;
                case "WITHDRAW":BeginWithdraw();break;
                case "STORE":BeginDepositBox();break;
                case "SUMMARY":_storageSummaryPage=0;_storageSummarySelected=null;Set("StorageSummary");break;
                case "TAKE":BeginStorageItemHand();break;
                case "BAG":ChangeStorageHeld(null);break;
                case "INFO":OpenStorageItemInfo(AtStoragePoint(StoragePoint)!.HeldItem!.Value);break;
                case "SWITCH":MoveStorageItemFromHand();break;
                case "GIVE":
                    if(_storageItemOwner is not null)MoveStorageItemFromHand();
                    else{_storageGiveTarget=StoragePoint;Set("StorageGiveBag");}
                    break;
                case "MARK":
                    var point=_storageHeldFrom??StoragePoint;
                    var marked=AtStoragePoint(point)!;
                    if(marked.Origin005 is null)throw new InvalidOperationException("Markings are unavailable in this legacy Pokémon record; acquisition data will not be invented.");
                    _storageMarkingsTarget=point;_storageMarkingsExpected=marked;
                    _storageMarkings=new(marked.Origin005.Markings);_storageNotice=SourcePcUi.FormatStorageMessage("MSG_MARK_POKE");break;
                case "RELEASE":StartRelease();break;
            }
        }
        catch(InvalidOperationException ex){_storageNotice=ex.Message;}
    }
    private void ChangeStorageHeld(ItemId? item)
    {
        var target=item is null?StoragePoint:_storageGiveTarget??throw new InvalidOperationException("Missing boxed BAG continuation.");
        var prior=AtStoragePoint(target)?.HeldItem;
        var result=_items.ChangeHeld(target.Party?target.Slot:null,target.Party?null:new(target.Box,target.Slot),item);
        Set("Storage");
        _storageNotice=result.Accepted?item is {} given
            ?SourcePcUi.FormatStorageMessage("MSG_ITEM_IS_HELD",Definition(given).Name)
            :SourcePcUi.FormatStorageMessage("MSG_PLACED_IN_BAG")
            :result.Reason;
        if(result.Accepted&&item is null&&prior is {} bagged)
            BeginStorageItemMotion(StorageItemMotionKind.Bag,bagged,notice:_storageNotice);
        _storageGiveTarget=null;
    }
    private void ChangeBox(int direction)
        =>BeginBoxScroll((StorageOwner.Storage.CurrentBox+PokemonStorageRules.BoxCount+direction)%PokemonStorageRules.BoxCount,direction);
    private void MoveStorageCursor(CampaignMenuCommand command)
    {
        if(command==CampaignMenuCommand.Start&&_storageArea is "Box" or "Buttons")
        {_storageArea="Title";_storagePosition=0;return;}
        if(_storageArea=="Title")
        {
            if(command==CampaignMenuCommand.Down){_storageArea="Box";_storagePosition=2;}
            else if(command==CampaignMenuCommand.Up){_storageArea="Buttons";_storagePosition=0;}
            return;
        }
        if(_storageArea=="Buttons")
        {
            if(command is CampaignMenuCommand.Left or CampaignMenuCommand.Right)_storagePosition=1-_storagePosition;
            else if(command==CampaignMenuCommand.Up){_storageArea="Box";_storagePosition=_storagePosition==0?24:29;}
            else if(command==CampaignMenuCommand.Down){_storageArea="Title";_storagePosition=0;}
            return;
        }
        if(_storageArea=="Party")
        {
            if(command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
                _storagePosition=(_storagePosition+(command==CampaignMenuCommand.Up?6:1))%7;
            else if(command==CampaignMenuCommand.Left&&_storagePosition!=0)
            {_storagePartyHorizontal=_storagePosition;_storagePosition=0;}
            else if(command==CampaignMenuCommand.Right)
            {
                if(_storagePosition==0)_storagePosition=_storagePartyHorizontal;
                else HideStorageParty();
            }
            return;
        }
        int row=_storagePosition/6,col=_storagePosition%6;
        if(command==CampaignMenuCommand.Up)
        {if(row==0){_storageArea="Title";_storagePosition=0;}else _storagePosition-=6;}
        else if(command==CampaignMenuCommand.Down)
        {if(row==4){_storageArea="Buttons";_storagePosition=col<3?0:1;}else _storagePosition+=6;}
        else if(command==CampaignMenuCommand.Left)
        {_storagePosition+=col==0?5:-1;}
        else if(command==CampaignMenuCommand.Right)
        {_storagePosition+=col==5?-5:1;}
    }

    private void HideStorageParty()
    {
        if(_storageHeld is null&&_storageItemOwner is null)state.Party.CompactForPc();
        _storageArea="Box";_storagePosition=0;_storageParty=false;
    }
    private void BeginStorageHold()
    {
        var point=StoragePoint;
        if(point.Party&&!state.Party.UsableSlots().Any(slot=>slot!=point.Slot))
        {
            _storageNotice=SourcePcUi.FormatStorageMessage("MSG_LAST_POKE");
            SourceSounds?.Play(_eventOwner??"storage-move","SE_FAILURE");
            return;
        }
        _storageHeldFrom=point;
        _storageHeld=AtStoragePoint(point);
    }

    private void PlaceStorageHeld()=>PlaceStorageHeldAt(StoragePoint);

    private void PlaceStorageHeldAt(StorageLocation to)
    {
        var from=_storageHeldFrom!;
        try
        {
            if(!ReferenceEquals(AtStoragePoint(from),_storageHeld))throw new InvalidOperationException("Held storage identity changed.");
            var destination=AtStoragePoint(to);
            if(from==to)
            {
                _storageHeld=null;_storageHeldFrom=null;
                return;
            }
            if(from.Party&&to.Party)
            {
                if(destination is null)state.Party.MoveToEmptySlotForPc(from.Slot,to.Slot);
                else
                {
                    // The reserved origin is logically absent while the hand
                    // is active. It cannot satisfy CanShiftMon on its own.
                    if(_storageHeld!.IsFainted&&!state.Party.UsableSlots().Any(slot=>slot!=from.Slot&&slot!=to.Slot))
                        throw new InvalidOperationException(SourcePcUi.FormatStorageMessage("MSG_LAST_POKE"));
                    state.Party.SwapSlots(from.Slot,to.Slot);
                }
            }
            else if(!from.Party&&!to.Party)
                StorageOwner.Storage.SwapFromPc(new(from.Box,from.Slot),new(to.Box,to.Slot));
            else if(from.Party)
            {
                if(_storageHeld!.HeldItem is {} item&&SourceStorageReleaseRules.IsMail(item))
                    throw new InvalidOperationException(SourcePcUi.FormatStorageMessage("MSG_PLEASE_REMOVE_MAIL"));
                if(destination is null)StorageOwner.Deposit(from.Slot,new(to.Box,to.Slot));
                else StorageOwner.SwapPartyWithBox(from.Slot,new(to.Box,to.Slot));
            }
            else if(destination is null)StorageOwner.WithdrawToSlot(new(from.Box,from.Slot),to.Slot);
            else
            {
                if(destination.HeldItem is {} mail&&SourceStorageReleaseRules.IsMail(mail))
                    throw new InvalidOperationException(SourcePcUi.FormatStorageMessage("MSG_PLEASE_REMOVE_MAIL"));
                StorageOwner.SwapPartyWithBox(to.Slot,new(from.Box,from.Slot));
            }
            if(destination is not null)
            {
                // Keep the displaced member in the reserved origin so even an
                // interrupted menu never loses or duplicates a Pokémon owner.
                _storageHeld=destination;
                if(from.Party&&state.Party.ActiveSlot==from.Slot)
                    state.Party.SelectActive(state.Party.UsableSlots().First(slot=>slot!=from.Slot));
                return;
            }
            _storageHeld=null;_storageHeldFrom=null;
        }
        catch(InvalidOperationException ex){_storageNotice=ex.Message;}
    }
}

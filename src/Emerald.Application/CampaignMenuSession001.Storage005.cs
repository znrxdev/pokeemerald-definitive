using Emerald.Core;

namespace Emerald.Application;

public sealed record StorageView005(string Mode,int Box,string BoxName,int Wallpaper,bool PartyVisible,
    string Area,int Position,PartyPokemon? Selected,PartyPokemon? Held,IReadOnlyList<StoredPokemon067> BoxMembers,
    IReadOnlyList<PartyPokemonSnapshot> Party,IReadOnlyList<string> Actions,int ActionSelection,
    string? Notice,CampaignPokemonSummary005? Summary)
{
    public PokemonMarkingsView005? Markings { get; init; }
    public StorageReleaseView005? Release { get; init; }
    public StorageBoxOptions005? BoxOptions { get; init; }
    public StorageBoxScroll005? BoxScroll { get; init; }
    public StorageItemHand005? ItemHand { get; init; }
    public StorageItemInfo005? ItemInfo { get; init; }
    public bool QuickAction { get; init; }
    public StorageGroupView005? Group { get; init; }
    public StorageWithdrawView005? Withdrawal { get; init; }
    public StorageItemMotion005? ItemMotion { get; init; }
    public WaldaWallpaper005? FriendsWallpaper { get; init; }
    public int WallpaperFade { get; init; }
    public bool WallpaperChanging { get; init; }
    public StorageExitPrompt005? ExitPrompt { get; init; }
}

public sealed partial class CampaignMenuSession001
{
    private sealed record StoragePoint005(bool Party,int Box,int Slot);
    private string _storageMode005="OPTION_MOVE_MONS",_storageArea005="Box";
    private int _storagePosition005,_storageAction005,_storageSummaryPage005;
    private int _storagePartyHorizontal005=1;
    private int? _storageSummarySelected005;
    private bool _storageParty005,_storageActions005;
    private bool _storageQuickAction005;
    private StorageExitPrompt005? _storageExitPrompt005;
    private StoragePoint005? _storageHeldFrom005;
    private PartyPokemon? _storageHeld005;
    private string? _storageNotice005;
    private StoragePoint005? _storageGiveTarget005;
    private PokemonMarkingsMenu005? _storageMarkings005;
    private StoragePoint005? _storageMarkingsTarget005;
    private PartyPokemon? _storageMarkingsExpected005;
    private CampaignServicesStateOwner005 StorageOwner005=>state.CampaignServices005
        ??throw new NotSupportedException("This save lacks the explicit campaign storage owner.");
    private StoragePoint005 StoragePoint=>_storageArea005=="Party"?new(true,-1,_storagePosition005):
        new(false,StorageOwner005.Storage.CurrentBox,_storagePosition005);
    private PartyPokemon? AtStoragePoint005(StoragePoint005 point)=>point.Party?state.Party.Slots[point.Slot]
        :StorageOwner005.Storage.Get(new(point.Box,point.Slot));
    private PartyPokemon? StorageSummaryMember005() => _storageHeld005 ?? AtStoragePoint005(StoragePoint);
    private void OpenStorage005(string option)
    {
        _=StorageOwner005;
        _storageMode005=option;_storageParty005=option=="OPTION_DEPOSIT";
        _storageArea005=_storageParty005?"Party":"Box";_storagePosition005=0;
        _storagePartyHorizontal005=1;
        _storageHeld005=null;_storageHeldFrom005=null;_storageNotice005=null;_storageActions005=false;
        _storageMarkings005=null;_storageMarkingsTarget005=null;_storageMarkingsExpected005=null;Set("Storage");
        _storageReleasePhase005=null;_storageReleaseTarget005=null;_storageReleaseMember005=null;
        EndBoxDialog005();BoxNameEditor005=null;_boxScrollTarget005=null;_wallpaperChangeTick005=null;
        ClearStorageItemHand005();
        _storageItemDescription005=null;
        _storageItemMotion005=null;_storageItemMotionNotice005=null;
        _storageQuickAction005=false;
        _storageExitPrompt005=null;
        ClearStorageGroup005();
        _withdrawFrame005=null;
        SourceSounds005?.Play(_eventOwner??"storage-open","SE_PC_LOGIN");
    }
    private string[] StorageActions005()
    {
        if(_storageHeld005 is not null)
        {
            if(_storageArea005 is not("Party" or "Box"))return [];
            string placement=StoragePoint==_storageHeldFrom005||AtStoragePoint005(StoragePoint) is null?"PLACE":"SHIFT";
            return [placement,"SUMMARY",_storageArea005=="Party"?"STORE":"WITHDRAW","MARK","RELEASE","CANCEL"];
        }
        var mon=AtStoragePoint005(StoragePoint);if(mon is null)return [];
        if(_storageMode005=="OPTION_MOVE_ITEMS")return StorageItemActions005(mon);
        if(_storageMode005=="OPTION_DEPOSIT")return ["STORE","SUMMARY","MARK","RELEASE","CANCEL"];
        if(_storageMode005=="OPTION_WITHDRAW")return ["WITHDRAW","SUMMARY","MARK","RELEASE","CANCEL"];
        return _storageArea005=="Party"?["MOVE","SUMMARY","STORE","MARK","RELEASE","CANCEL"]:
            ["MOVE","SUMMARY","WITHDRAW","MARK","RELEASE","CANCEL"];
    }
    private StorageView005 StorageView005()
    {
        int box=StorageOwner005.Storage.CurrentBox;
        var member=_storageArea005=="Box"||_storageArea005=="Party"&&_storagePosition005<6
            ?AtStoragePoint005(StoragePoint):null;
        var summaryMember=_page=="StorageSummary"?StorageSummaryMember005():null;
        int wallpaper = _wallpaperChangeTick005 is < 33 ? _previousWallpaper005 : StorageOwner005.Wallpapers[box];
        return new(_storageMode005,box,StorageOwner005.BoxNames[box],wallpaper,_storageParty005,
            _storageArea005,_storagePosition005,member,_storageHeld005,
            VisibleBoxMembers005(box),
            state.Party.Snapshot().Slots.OfType<PartyPokemonSnapshot>().ToArray(),
            _storageActions005?StorageActions005():[],_storageAction005,_storageNotice005,
            summaryMember is not null?CampaignPokemonSummary005.Create(summaryMember,_storageSummaryPage005,_storageSummarySelected005,null,state.PlayerIdentity,playerName?.Invoke(),CurrentAvatar005)
                with{CanRename=false,LockedMoves=true}:null)
        { Markings = _storageMarkings005?.Snapshot, Release = ReleaseView005(),
            BoxOptions = BoxOptionsView005(), BoxScroll = BoxScrollView005(), ItemHand=StorageItemHandView005(),
            ItemInfo = _storageItemDescription005 is {} description ? new(description,_storageItemColumns005) : null,
            QuickAction = _storageQuickAction005, Group = StorageGroupView005(),Withdrawal=WithdrawView005(),
            ItemMotion=_storageItemMotion005, WallpaperFade=WallpaperFade005(), WallpaperChanging=_wallpaperChangeTick005.HasValue,
            ExitPrompt=_storageExitPrompt005,
            FriendsWallpaper=wallpaper==WaldaWallpaper005.Friends || (_boxScrollTarget005 is { } target &&
                StorageOwner005.Wallpapers[target]==WaldaWallpaper005.Friends) ? StorageOwner005.Walda : null };
    }
    private bool HandleStorage005(CampaignMenuCommand001 command)
    {
        if(_page=="StorageGiveBag")
        {
            if(command==CampaignMenuCommand001.Cancel){Set("Storage");_revision++;return true;}
            return false;
        }
        if(_page is not ("Storage" or "StorageSummary"))return false;
        if(_page=="StorageSummary")
        {
            if(_storageSummarySelected005 is {} current)
            {
                if(command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
                {
                    int[] rows=Enumerable.Range(0,StorageSummaryMember005()!.Moves.Count).Append(4).ToArray();
                    _storageSummarySelected005=rows[(Array.IndexOf(rows,current)+(command==CampaignMenuCommand001.Up?rows.Length-1:1))%rows.Length];
                }
                else if(command==CampaignMenuCommand001.Cancel||command==CampaignMenuCommand001.Confirm&&current==4)_storageSummarySelected005=null;
            }
            else if(command is CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)
                _storageSummaryPage005=Math.Clamp(_storageSummaryPage005+(command==CampaignMenuCommand001.Left?-1:1),0,3);
            else if(command==CampaignMenuCommand001.Cancel)Set("Storage");
            else if(command==CampaignMenuCommand001.Confirm)
            {if(_storageSummaryPage005==0)Set("Storage");else if(_storageSummaryPage005>=2)_storageSummarySelected005=0;}
            _revision++;return true;
        }
        if(_withdrawFrame005.HasValue||_storageItemMotion005 is not null||HandleStorageRelease005(command)||HandleBoxDialog005(command)||HandleStorageItemBagPrompt005(command)||
            HandleStorageItemInfo005(command)||HandleStorageGroup005(command))return true;
        if (HandleStorageExitPrompt005(command)) return true;
        if(_storageMarkings005 is not null)
        {
            if(command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down or CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)
                SourceSounds005?.Play(_eventOwner??"storage-markings", "SE_SELECT");
            _storageMarkings005.Handle(command);
            if(_storageMarkings005.IsComplete)
            {
                var editor=_storageMarkings005;var target=_storageMarkingsTarget005!;var expected=_storageMarkingsExpected005!;
                _storageMarkings005=null;_storageMarkingsTarget005=null;_storageMarkingsExpected005=null;_storageNotice005=null;
                if(editor.Accepted)
                {
                    try
                    {
                        StorageOwner005.SetMarkings005(target.Party?target.Slot:null,target.Party?null:new(target.Box,target.Slot),expected,editor.Result);
                        if(target==_storageHeldFrom005&&ReferenceEquals(expected,_storageHeld005))
                            _storageHeld005=AtStoragePoint005(target);
                    }
                    catch(InvalidOperationException ex){_storageNotice005=ex.Message;}
                }
            }
            _revision++;return true;
        }
        if(_storageNotice005 is not null)
        {if(command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel or CampaignMenuCommand001.Up or CampaignMenuCommand001.Down or CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)_storageNotice005=null;_revision++;return true;}
        if(_storageActions005)
        {
            string[] actions=StorageActions005();
            if(command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
                _storageAction005=(_storageAction005+(command==CampaignMenuCommand001.Up?actions.Length-1:1))%actions.Length;
            else if(command==CampaignMenuCommand001.Cancel)_storageActions005=false;
            else if(command==CampaignMenuCommand001.Confirm)
            {
                string action=actions[_storageAction005];_storageActions005=false;
                ApplyStorageAction005(action);
            }
            _revision++;return true;
        }
        if(command==CampaignMenuCommand001.Cancel)
        {
            if(_storageItemOwner005 is not null)BeginStorageItemBagPrompt005();
            else if(_storageHeld005 is not null)
            {
                if((_storageArea005=="Box"||_storageArea005=="Party"&&_storagePosition005<6) &&
                    (StoragePoint==_storageHeldFrom005||AtStoragePoint005(StoragePoint) is null))
                    PlaceStorageHeld005();
            }
            else if(_storageParty005&&_storageMode005!="OPTION_DEPOSIT")
            {state.Party.CompactForPc005();_storageParty005=false;_storageArea005="Box";_storagePosition005=0;}
            else BeginStorageExitPrompt005(continueQuestion: true);
        }
        else if(command is CampaignMenuCommand001.Left or CampaignMenuCommand001.Right&&_storageArea005=="Title")
            ChangeBox005(command==CampaignMenuCommand001.Left?-1:1);
        else if(command==CampaignMenuCommand001.Confirm)
        {
            if(_storageArea005=="Party"&&_storagePosition005==6)
            {
                if(_storageMode005=="OPTION_DEPOSIT")BeginStorageExitPrompt005(continueQuestion:false);
                else HideStorageParty005();
            }
            else if(_storageArea005=="Buttons")
            {
                if(_storagePosition005==0)
                {
                    _storageParty005=true;_storageArea005="Party";_storagePosition005=0;
                    _storagePartyHorizontal005=1;
                    if(_storageHeld005 is not null)
                        _storagePosition005=Enumerable.Range(0,6).FirstOrDefault(slot=>state.Party.Slots[slot] is null||
                            _storageHeldFrom005 is {Party:true} origin&&origin.Slot==slot,5);
                    SourceSounds005?.Play(_eventOwner??"storage-party","SE_WIN_OPEN");
                }
                else if(_storageItemOwner005 is not null)BeginStorageItemBagPrompt005();
                else if(_storageHeld005 is null) BeginStorageExitPrompt005(continueQuestion: false);
                else
                {
                    _storageNotice005=SourcePcUi005.StorageMessage005("MSG_HOLDING_POKE");
                    SourceSounds005?.Play(_eventOwner??"storage-close", "SE_FAILURE");
                }
            }
            else if(_storageArea005=="Title")BeginBoxDialog005(BoxDialog005.Options);
            else if(StorageActions005().FirstOrDefault() is {} first)
            {
                if(_storageQuickAction005&&first=="MOVE"&&_storageArea005=="Box")_groupAnchor005=_storagePosition005;
                else if(_storageQuickAction005) ApplyStorageAction005(first);
                else {_storageActions005=true;_storageAction005=0;}
            }
        }
        else if(command==CampaignMenuCommand001.Select)
            _storageQuickAction005=!_storageQuickAction005;
        else MoveStorageCursor005(command);
        _revision++;return true;
    }
    private void ApplyStorageAction005(string action)
    {
        try
        {
            switch(action)
            {
                case "MOVE":BeginStorageHold005();break;
                case "PLACE":case "SHIFT":PlaceStorageHeld005();break;
                case "WITHDRAW":BeginWithdraw005();break;
                case "STORE":BeginDepositBox005();break;
                case "SUMMARY":_storageSummaryPage005=0;_storageSummarySelected005=null;Set("StorageSummary");break;
                case "TAKE":BeginStorageItemHand005();break;
                case "BAG":ChangeStorageHeld005(null);break;
                case "INFO":OpenStorageItemInfo005(AtStoragePoint005(StoragePoint)!.HeldItem!.Value);break;
                case "SWITCH":MoveStorageItemFromHand005();break;
                case "GIVE":
                    if(_storageItemOwner005 is not null)MoveStorageItemFromHand005();
                    else{_storageGiveTarget005=StoragePoint;Set("StorageGiveBag");}
                    break;
                case "MARK":
                    var point=_storageHeldFrom005??StoragePoint;
                    var marked=AtStoragePoint005(point)!;
                    if(marked.Origin005 is null)throw new InvalidOperationException("Markings are unavailable in this legacy Pokémon record; acquisition data will not be invented.");
                    _storageMarkingsTarget005=point;_storageMarkingsExpected005=marked;
                    _storageMarkings005=new(marked.Origin005.Markings);_storageNotice005=SourcePcUi005.StorageMessage005("MSG_MARK_POKE");break;
                case "RELEASE":StartRelease005();break;
            }
        }
        catch(InvalidOperationException ex){_storageNotice005=ex.Message;}
    }
    private void ChangeStorageHeld005(ItemId? item)
    {
        var target=item is null?StoragePoint:_storageGiveTarget005??throw new InvalidOperationException("Missing boxed BAG continuation.");
        var prior=AtStoragePoint005(target)?.HeldItem;
        var result=_items.ChangeHeld005(target.Party?target.Slot:null,target.Party?null:new(target.Box,target.Slot),item);
        Set("Storage");
        _storageNotice005=result.Accepted?item is {} given
            ?SourcePcUi005.StorageMessage005("MSG_ITEM_IS_HELD",Definition(given).Name)
            :SourcePcUi005.StorageMessage005("MSG_PLACED_IN_BAG")
            :result.Reason;
        if(result.Accepted&&item is null&&prior is {} bagged)
            BeginStorageItemMotion005(StorageItemMotionKind005.Bag,bagged,notice:_storageNotice005);
        _storageGiveTarget005=null;
    }
    private void ChangeBox005(int direction)
        =>BeginBoxScroll005((StorageOwner005.Storage.CurrentBox+SourceStorageRules067.BoxCount+direction)%SourceStorageRules067.BoxCount,direction);
    private void MoveStorageCursor005(CampaignMenuCommand001 command)
    {
        if(command==CampaignMenuCommand001.Start&&_storageArea005 is "Box" or "Buttons")
        {_storageArea005="Title";_storagePosition005=0;return;}
        if(_storageArea005=="Title")
        {
            if(command==CampaignMenuCommand001.Down){_storageArea005="Box";_storagePosition005=2;}
            else if(command==CampaignMenuCommand001.Up){_storageArea005="Buttons";_storagePosition005=0;}
            return;
        }
        if(_storageArea005=="Buttons")
        {
            if(command is CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)_storagePosition005=1-_storagePosition005;
            else if(command==CampaignMenuCommand001.Up){_storageArea005="Box";_storagePosition005=_storagePosition005==0?24:29;}
            else if(command==CampaignMenuCommand001.Down){_storageArea005="Title";_storagePosition005=0;}
            return;
        }
        if(_storageArea005=="Party")
        {
            if(command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
                _storagePosition005=(_storagePosition005+(command==CampaignMenuCommand001.Up?6:1))%7;
            else if(command==CampaignMenuCommand001.Left&&_storagePosition005!=0)
            {_storagePartyHorizontal005=_storagePosition005;_storagePosition005=0;}
            else if(command==CampaignMenuCommand001.Right)
            {
                if(_storagePosition005==0)_storagePosition005=_storagePartyHorizontal005;
                else HideStorageParty005();
            }
            return;
        }
        int row=_storagePosition005/6,col=_storagePosition005%6;
        if(command==CampaignMenuCommand001.Up)
        {if(row==0){_storageArea005="Title";_storagePosition005=0;}else _storagePosition005-=6;}
        else if(command==CampaignMenuCommand001.Down)
        {if(row==4){_storageArea005="Buttons";_storagePosition005=col<3?0:1;}else _storagePosition005+=6;}
        else if(command==CampaignMenuCommand001.Left)
        {_storagePosition005+=col==0?5:-1;}
        else if(command==CampaignMenuCommand001.Right)
        {_storagePosition005+=col==5?-5:1;}
    }

    private void HideStorageParty005()
    {
        if(_storageHeld005 is null&&_storageItemOwner005 is null)state.Party.CompactForPc005();
        _storageArea005="Box";_storagePosition005=0;_storageParty005=false;
    }
    private void BeginStorageHold005()
    {
        var point=StoragePoint;
        if(point.Party&&!state.Party.UsableSlots().Any(slot=>slot!=point.Slot))
        {
            _storageNotice005=SourcePcUi005.StorageMessage005("MSG_LAST_POKE");
            SourceSounds005?.Play(_eventOwner??"storage-move","SE_FAILURE");
            return;
        }
        _storageHeldFrom005=point;
        _storageHeld005=AtStoragePoint005(point);
    }

    private void PlaceStorageHeld005()=>PlaceStorageHeldAt005(StoragePoint);

    private void PlaceStorageHeldAt005(StoragePoint005 to)
    {
        var from=_storageHeldFrom005!;
        try
        {
            if(!ReferenceEquals(AtStoragePoint005(from),_storageHeld005))throw new InvalidOperationException("Held storage identity changed.");
            var destination=AtStoragePoint005(to);
            if(from==to)
            {
                _storageHeld005=null;_storageHeldFrom005=null;
                return;
            }
            if(from.Party&&to.Party)
            {
                if(destination is null)state.Party.MoveToEmptySlotForPc005(from.Slot,to.Slot);
                else
                {
                    // The reserved origin is logically absent while the hand
                    // is active. It cannot satisfy CanShiftMon on its own.
                    if(_storageHeld005!.IsFainted&&!state.Party.UsableSlots().Any(slot=>slot!=from.Slot&&slot!=to.Slot))
                        throw new InvalidOperationException(SourcePcUi005.StorageMessage005("MSG_LAST_POKE"));
                    state.Party.SwapSlots(from.Slot,to.Slot);
                }
            }
            else if(!from.Party&&!to.Party)
                StorageOwner005.Storage.SwapFromPc005(new(from.Box,from.Slot),new(to.Box,to.Slot));
            else if(from.Party)
            {
                if(_storageHeld005!.HeldItem is {} item&&SourceStorageReleaseRules005.IsMail(item))
                    throw new InvalidOperationException(SourcePcUi005.StorageMessage005("MSG_PLEASE_REMOVE_MAIL"));
                if(destination is null)StorageOwner005.Deposit(from.Slot,new(to.Box,to.Slot));
                else StorageOwner005.SwapPartyWithBox005(from.Slot,new(to.Box,to.Slot));
            }
            else if(destination is null)StorageOwner005.WithdrawToSlot005(new(from.Box,from.Slot),to.Slot);
            else
            {
                if(destination.HeldItem is {} mail&&SourceStorageReleaseRules005.IsMail(mail))
                    throw new InvalidOperationException(SourcePcUi005.StorageMessage005("MSG_PLEASE_REMOVE_MAIL"));
                StorageOwner005.SwapPartyWithBox005(to.Slot,new(from.Box,from.Slot));
            }
            if(destination is not null)
            {
                // Keep the displaced member in the reserved origin so even an
                // interrupted menu never loses or duplicates a Pokémon owner.
                _storageHeld005=destination;
                if(from.Party&&state.Party.ActiveSlot==from.Slot)
                    state.Party.SelectActive(state.Party.UsableSlots().First(slot=>slot!=from.Slot));
                return;
            }
            _storageHeld005=null;_storageHeldFrom005=null;
        }
        catch(InvalidOperationException ex){_storageNotice005=ex.Message;}
    }
}

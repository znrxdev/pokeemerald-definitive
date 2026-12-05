using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Application;

public enum CampaignMenuCommand001 { Up, Down, Left, Right, Confirm, Cancel, Select, Start, ConfirmReleased }
public sealed record CampaignMenuView001(string Page,string Title,IReadOnlyList<string> Entries,int Selection,
    IReadOnlyList<string> Details,string Hint,long Revision,int Pocket=0,int Quantity=1)
{
    public PlayerAvatar Avatar {get;init;}
    public IReadOnlyList<PartyPokemonSnapshot> Party {get;init;}=[];
    public IReadOnlyList<CampaignMenuItemView001> Items {get;init;}=[];
    public int BagSelection {get;init;}
    public int BagScroll {get;init;}
    public int PartySelection {get;init;}
    public string ParentPage {get;init;}="";
    public int? BagMoveFrom { get; init; }
    public CampaignPokemonSummary005? Summary { get; init; }
    public PokemonNicknameView005? Nickname { get; init; }
    public MoveRelearnerView005? Relearner { get; init; }
    public IReadOnlyList<CampaignMenuItemView001> PcItems { get; init; }=[];
    public string? SourcePcMessage { get; init; }
    public int? PcBackgroundSelection008 {get;init;}
    public StorageView005? Storage { get; init; }
    public CampaignCommerceView005? Commerce { get; init; }
    public PokedexView002? Pokedex { get; init; }
    public CampaignMailPreviewView002? MailPreview002 { get; init; }
    public int MailboxScroll002 { get; init; }
    public string? FullFieldNotice002 {get;init;}
    public PokedexFieldTransitionView002? PokedexFieldTransition002 { get; init; }
    public ItemId? RegisteredKeyItem002 {get;init;}
    public KeyItemFieldTransitionView002? KeyItemFieldTransition002 {get;init;}
}
public sealed record CampaignMenuItemView001(ItemId Id,string Name,ushort Quantity,string Description);

/// <summary>Transient menus borrow Application's actual party, bag, wallet and PC.
/// There is no simulation clock, random stream, copied party or save owner here.</summary>
public sealed partial class CampaignMenuSession001(ApplicationGameState state,Func<bool> adventureStarted,PlayerAvatar avatar=PlayerAvatar.Brendan,Func<string,bool>? hasFlag=null,Func<string>? playerName=null,Func<PlayerAvatar>? currentAvatar=null,Func<string>? currentMap=null,Func<string,int>? worldVar=null)
{
    private PlayerAvatar CurrentAvatar005 => currentAvatar?.Invoke() ?? avatar;
    private string _page="Closed",_return="Pause",_origin="Pause",_transaction="",_notice="";
    private string? _pauseReturnEntry001;
    private string? _eventOwner;
    private bool _eventDone;
    private int _selected,_pocket,_partySlot,_swapSlot=-1,_summaryPage,_quantity=1,_quantityMax=1;
    private ItemId _item;
    private bool _givingFromParty;
    private bool IsBagList => _page is "Bag" or "GiveBag" or "StorageGiveBag" or "Deposit" or "Sell" or "MoveBag" or "BerryPlantBag002";
    private bool IsPartyPicker => _page is "Party" or "Swap" or "ItemTarget" or "GiveTarget" or "MoveHeld" or "MailboxGive002";
    private int _pcSlot;
    private int _lastRightPartySlot;
    private readonly int[] _bagSelections=new int[5];
    private readonly int[] _bagScrolls=new int[5];
    private long _revision;
    private readonly CampaignItemServices001 _items=new(state);
    private TvPurchase002[] _tvPurchases002=[new(0,0),new(0,0),new(0,0)];
    internal SourceFieldItemUse002? FieldItems002 {get;init;}
    internal Func<int,SurfEligibility002>? SurfPermission002 {get;set;}
    internal Action<int>? SurfRequest002 {get;set;}
    internal Func<PartyPokemon, string?>? FollowerAction { get; set; }
    internal Action<PartyPokemon>? SelectFollower { get; set; }
    internal static readonly string[] Pockets=["POCKET_ITEMS","POCKET_POKE_BALLS","POCKET_TM_HM","POCKET_BERRIES","POCKET_KEY_ITEMS"];
    public bool IsOpen=>_page!="Closed";
    public bool SaveRequested {get;private set;}
    public bool ControlsRequested {get;private set;}
    public bool OptionsRequested008 {get;private set;}
    public bool DeveloperOptionsAvailable { get; private set; }
    public bool DeveloperOptionsRequested { get; private set; }
    public bool EventOwned=>_eventOwner is not null;
    public string Page=>_page;
    private int[] Slots=>Enumerable.Range(0,PartyState.MaxPartySize).Where(i=>state.Party.Slots[i] is not null).ToArray();
    private InventoryStack008[] BagStacks008=>state.Inventory.PocketStacks008(Pockets[_pocket]).ToArray();
    private ItemId[] Bag=>BagStacks008.Select(stack=>stack.Item).ToArray();
    private int _bagItemSlot008;
    private int SelectedBagQuantity008 => BagStacks008.ElementAtOrDefault(_bagItemSlot008) is {} stack &&
        stack.Item == _item ? stack.Quantity : 0;
    private void SelectBagItem008()
    {
        _bagItemSlot008 = _selected;
        _item = BagStacks008[_selected].Item;
    }
    private static CampaignItemDefinition001 Definition(ItemId item)=>CampaignItemServices001.Describe(item);
    private static string AbilityName(PartyPokemon mon)
    {
        if(CompleteSpeciesCatalog.TryGet((ushort)mon.Pokemon.Species,out var data))
        {
            int slot=Array.IndexOf(data.AbilityIds.ToArray(),mon.Pokemon.AbilityId);
            if(slot>=0)return data.Abilities[slot].Replace("ABILITY_","").Replace('_',' ');
        }
        return "ID "+mon.Pokemon.AbilityId;
    }
    private static string Name(PartyPokemon p)=>p.Nickname??SpeciesCatalog.Get(p.Pokemon.Species).Name;
    public void OpenField(bool developerOptionsAvailable = false)
    {
        if(IsOpen||_eventOwner is not null)throw new InvalidOperationException("A menu already owns the controls.");
        DeveloperOptionsAvailable = developerOptionsAvailable;
        DeveloperOptionsRequested = false;
        SaveRequested=ControlsRequested=OptionsRequested008=false;
        _origin="Pause";
        _pauseReturnEntry001=null;
        Set("Pause");
    }
    public void ReturnFromFieldOptions008(bool? developerOptionsAvailable = null)
    {
        if(IsOpen||!OptionsRequested008)throw new InvalidOperationException("No completed field-options handoff.");
        OpenField(developerOptionsAvailable ?? DeveloperOptionsAvailable);_selected=Array.IndexOf(Entries,"OPTION");_revision++;
    }
    public void ReturnFromDeveloperOptions()
    {
        if (IsOpen || !DeveloperOptionsRequested) throw new InvalidOperationException("No developer-options handoff.");
        OpenField(developerOptionsAvailable: true);
        _selected = Array.IndexOf(Entries, DeveloperText.DevOptions);
        _revision++;
    }
    public bool Execute(string owner,string service,IReadOnlyList<ItemId>? stock=null)
    {
        if(_eventOwner is null)
        {
            if(IsOpen)throw new InvalidOperationException("A field menu already owns controls.");
            if(service is "Mart" or "Sprays")
            {
                if(service=="Mart"&&state.Television002 is not null)
                {
                    if(currentMap is null||playerName is null||hasFlag is null||state.PlayerIdentity is null)
                        throw new InvalidOperationException("A native TV shop needs the real world/name/identity context.");
                    if(hasFlag("FLAG_SYS_GAME_CLEAR"))throw new NotSupportedException("Post-Champion shop news require their source contract.");
                    _=SourceTelevisionRules002.ShopSection(currentMap());
                }
                var items=stock?.ToArray() ?? (service=="Mart"?CampaignItemServices001.StockOldale(adventureStarted()).Select(row=>row.Item).ToArray():[]);
                if(items.Length==0 || items.Distinct().Count()!=items.Length)
                    throw new InvalidDataException("The source shop has empty or duplicate stock.");
                foreach(var item in items)_=Definition(item);
                _martStock002=items;
                _tvPurchases002=[new(0,0),new(0,0),new(0,0)];
            }
            SaveRequested=ControlsRequested=OptionsRequested008=false;
            DeveloperOptionsRequested = false;
            if(service=="BerryPlantBag002")
            {
                _pocket=Array.IndexOf(Pockets,"POCKET_BERRIES");
                _sourceMenuResult005=0;
            }
            _eventOwner=owner;_eventDone=false;_origin=service;Set(service);return false;
        }
        if(owner!=_eventOwner||service!=_origin)throw new InvalidOperationException("Source menu continuation changed owner.");
        if(service is "Mart" or "Sprays" && stock is not null && !_martStock002!.SequenceEqual(stock))
            throw new InvalidOperationException("The source shop stock changed during its continuation.");
        if(!_eventDone)return false;
        _eventOwner=null;_eventDone=false;_martStock002=null;return true;
    }
    private void Set(string page)
    {
        // The field menu and its child pages share this session, not their cursor.
        // Remember the action by identity so conditional entries cannot shift it.
        if (_page == "Pause" && page != "Pause") _pauseReturnEntry001 = Entries.ElementAtOrDefault(_selected);
        bool returnToCommerce = page == _return && _page is "Quantity" or "Confirm" or "Notice" &&
            page is "Buy" or "Withdraw" or "TossPc";
        if (IsBagList) _bagSelections[_pocket] = _selected;
        _page = page;
        if(page=="Buy" && !returnToCommerce)_martScroll002=0;
        if (page is not ("Withdraw" or "TossPc")) _pcItemMoveFrom005=null;
        _selected = page switch
        {
            "Pause" => Math.Max(0, Array.IndexOf(Entries, _pauseReturnEntry001)),
            _ when IsBagList => Math.Min(_bagSelections[_pocket], Bag.Length),
            _ => 0
        };
        if (returnToCommerce) _selected = Math.Min(_commerceListSelection005,Entries.Length-1);
        _revision++;
    }
    private void Notice(string text,string destination){_fieldNoticeText002=null;_notice=text;_return=destination;Set("Notice");}
    private void Close()
    {
        if(_page!="Closed"&&_origin=="Mart")
            state.QuitSourceShop002(_tvPurchases002,currentMap?.Invoke()??"",playerName?.Invoke()??"",hasFlag?.Invoke("FLAG_SYS_GAME_CLEAR")==true);
        _page="Closed";_revision++;if(_eventOwner is not null)_eventDone=true;
    }
    private string[] Entries=>_page switch
    {
        "Pause"=>FieldEntries002(),
        "Party" or "Swap" or "ItemTarget" or "GiveTarget" or "MoveHeld" or "MailboxGive002"=>Slots.Select(i=>$"{Name(state.Party.Slots[i]!)} Lv{state.Party.Slots[i]!.Pokemon.Level}  {state.Party.Slots[i]!.CurrentHp}/{state.Party.Slots[i]!.MaxHp}").Append("CANCEL").ToArray(),
        "PartyAction"=>PartyActions(),
        "PartyMail002"=>["READ","TAKE","CANCEL"],
        "HeldItem"=>state.Party.Slots[_partySlot]!.HeldItem is null?["GIVE","CANCEL"]:["GIVE","TAKE","MOVE","CANCEL"],
        "Bag" or "GiveBag" or "StorageGiveBag" or "Deposit" or "Sell" or "MoveBag" or "BerryPlantBag002"=>BagStacks008.Select(stack=>$"{Definition(stack.Item).Name} x{stack.Quantity}").Append("CANCEL").ToArray(),
        "BagAction" when _item == ItemId.OrangeMail => ["CHECK", "GIVE", "TOSS", "CANCEL"],
        "BagAction" when Pockets[_pocket]=="POCKET_KEY_ITEMS" =>
            ["USE",state.RegisteredKeyItem002==_item?"DESELECT":"REGISTER","","CANCEL"],
        "BagAction"=>Pockets[_pocket]=="POCKET_POKE_BALLS"
            ?["GIVE","","TOSS","CANCEL"]:["USE","GIVE","TOSS","CANCEL"],
        "SortBag" => SortOptions005(),
        "PpTarget"=>state.Party.Slots[_partySlot]!.Moves.Select(m=>$"{MoveCatalog.Get((MoveId)m.MoveId).Name} {m.CurrentPp}/{m.MaxPp}").Append("CANCEL").ToArray(),
        "BedroomPC"=>["ITEM STORAGE","MAILBOX","DECORATION","TURN OFF"],
        "PlayerPC"=>["ITEM STORAGE","MAILBOX","TURN OFF"],
        "Mailbox002"=>MailboxEntries002(),
        "MailboxAction002"=>["READ","MOVE TO BAG","GIVE","CANCEL"],
        "MailboxErase002"=>["YES","NO"],
        "Decoration"=>SourcePcUi005.DecorationEntries008.ToArray(),
        "ItemStorage"=>["WITHDRAW ITEM","DEPOSIT ITEM","TOSS ITEM","CANCEL"],
        "PCMain"=>[SourcePcUi005.Text("gText_SomeonesPC"),SourcePcUi005.Text("gText_PlayersPC").Replace("{PLAYER}",playerName?.Invoke()??throw new InvalidOperationException("PC needs the actual player name.")),SourcePcUi005.Text("gText_LogOff")],
        "StorageMenu"=>SourcePcUi005.StorageMenu.Select(option=>option.Label).ToArray(),
        "Withdraw" or "TossPc"=>state.PcItems001.Snapshot().Select(i=>$"{Definition(i.Item).Name} x{i.Quantity}").Append("CANCEL").ToArray(),
        "Mart"=>["BUY","SELL","QUIT"],
        "Sprays"=>_martStock002!.Select(item=>Definition(item).Name).Append("CANCEL").ToArray(),
        "Buy"=>CurrentStock002.Select(i=>$"{i.Name}  "+(i.SoldOut?"SOLD OUT":$"${i.Price}")).Append("CANCEL").ToArray(),
        "Confirm" or "ReplaceHeld" or "MailSend002" or "MailDiscard002"=>["YES","NO"],
        _=>[]
    };
    private string[] PartyActions()
    {
        var actions=new List<string>{"SUMMARY"};
        if(state.Party.Slots[_partySlot]!.Moves.Any(m=>m.MoveId==(int)MoveId.RockSmash))actions.Add("ROCK SMASH");
        if(state.Party.Slots[_partySlot]!.Moves.Any(m=>m.MoveId==Emerald.World.SourceSurfRules002.Move))actions.Add("SURF");
        if(state.Party.Count>1)actions.Add("SWITCH");
        var member = state.Party.Slots[_partySlot]!;
        if (member.Origin005?.IsEgg != true)
            actions.Add(member.HeldItem is { } item && SourceStorageReleaseRules005.IsMail(item) ? "MAIL" : "ITEM");
        if (_eventOwner is null && FollowerAction?.Invoke(member) is { } followerAction)
            actions.Add(followerAction);
        actions.Add("CANCEL");return actions.ToArray();
    }
    public CampaignMenuView001 Snapshot
    {
        get
        {
            string title=_page switch{"Pause"=>"MENU","Bag" or "GiveBag" or "Deposit" or "Sell" or "BerryPlantBag002"=>Pockets[_pocket].Replace("POCKET_","").Replace('_',' '),"Mart" or "Buy"=>"POKéMON MART",_=>_page.ToUpperInvariant()};
            var details=new List<string>();
            if(_page is "Notice" or "PartyNotice" or "ReplaceHeldIntro" or "ReplaceHeld" or "BagSortNotice" or "MailSend002" or "MailDiscard002")details.Add(VisibleNotice002());
            if(_page is "Mart" or "Buy" or "Sell" or "Quantity" or "Confirm")details.Add("MONEY $"+state.Wallet.Money);
            if(_page=="Quantity")details.Add($"How many? x{_quantity} / {_quantityMax}");
            if(_page=="Confirm")details.Add($"{_transaction.ToUpperInvariant()} x{_quantity} {Definition(_item).Name}?");
            if(_page is "Bag" or "GiveBag" or "BagAction" or "Deposit" or "Sell" or "BerryPlantBag002")
            {
                var item=_page=="BagAction"?_item:_selected<Bag.Length?Bag[_selected]:(ItemId)0;
                if(item!=0)details.Add(Definition(item).Description);
            }
            if(_page=="Summary")
            {
                var mon=state.Party.Slots[_partySlot]!;var p=mon.Pokemon;var data=SpeciesCatalog.Get(p.Species);var stats=p.CalculateStats();
                title=$"{Name(mon)} Lv{p.Level}";
                if(_summaryPage==0)
                {
                    details.AddRange([data.Name,$"OT ID {mon.OriginalTrainerId?.ToString()??"UNAVAILABLE"}","NATURE "+p.Nature,"ABILITY "+AbilityName(mon),"EXP "+p.Experience]);
                }
                else if(_summaryPage==1)details.AddRange([$"HP {mon.CurrentHp}/{stats.Hp}",$"ATTACK {stats.Attack}",$"DEFENSE {stats.Defense}",$"SP. ATK {stats.SpecialAttack}",$"SP. DEF {stats.SpecialDefense}",$"SPEED {stats.Speed}","STATUS "+mon.Status.Condition]);
                else details.AddRange(mon.Moves.Select(m=>$"{MoveCatalog.Get((MoveId)m.MoveId).Name} {m.CurrentPp}/{m.MaxPp}"));
                details.Add($"PAGE {_summaryPage+1}/4");
            }
            return new(_page,title,Entries,_selected,details,"A: Confirm  B: Back",_revision,_pocket,_quantity)
            {
                Avatar=CurrentAvatar005,Party=state.Party.Snapshot().Slots.OfType<PartyPokemonSnapshot>().ToArray(),
                Items=BagStacks008.Select(stack=>new CampaignMenuItemView001(stack.Item,Definition(stack.Item).Name,stack.Quantity,Definition(stack.Item).Description)).ToArray(),
                BagSelection=IsBagList?_selected:_bagSelections[_pocket],
                MailPreview002=MailPreviewSnapshot002(),
                MailboxScroll002=_mailboxScroll002,
                BagScroll=Math.Min(_bagScrolls[_pocket],Math.Max(0,Bag.Length+1-8)),
                PartySelection=IsPartyPicker?(_selected<Slots.Length?Slots[_selected]:6):_partySlot,
                ParentPage=_return,
                FullFieldNotice002=_page=="Notice"&&_fieldNoticeText002 is not null?_notice:null,
                BagMoveFrom = _page == "MoveBag" ? _bagMoveFrom005 : null,
                Summary = _page is "Summary" or "SummaryRelearnPick" ? SummaryView005() : null,
                Relearner = _page is "Relearn" or "SummaryRelearnPick" ? RelearnerView005() : null,
                PcItems = state.PcItems001.Snapshot().Select(item=>new CampaignMenuItemView001(item.Item,Definition(item.Item).Name,item.Quantity,Definition(item.Item).Description)).ToArray(),
                SourcePcMessage = SourcePcMessage005(),
                PcBackgroundSelection008=_page=="PcNotice"&&_return=="Decoration"?_decorationSelection008:null,
                Storage = _page is "Storage" or "StorageSummary" ? StorageView005() : null,
                Commerce = CommerceView005(),
                Pokedex = _page == "Pokedex" ? _pokedex002?.Snapshot : null,
                PokedexFieldTransition002 = PokedexFieldTransition002,
                KeyItemFieldTransition002 = KeyItemFieldTransition002,
                RegisteredKeyItem002 = state.RegisteredKeyItem002,
                Nickname = _page == "SummaryRename" ? NicknameEditor005?.Snapshot(state.Party.Slots[_partySlot]!) :
                    _page == "Storage" ? BoxNameEditor005?.BoxSnapshot005() : null
            };
        }
    }
    public void Abort(string owner)
    {
        if(_eventOwner!=owner)return;
        CompletePremierBonus();
        EndRelearner005();
        EndMailUi002();
        BoxNameEditor005=null;
        _page="Closed";_eventOwner=null;_eventDone=false;_martStock002=null;_revision++;
    }
    public bool Handle(long revision,CampaignMenuCommand001 command)
    {
        if(!IsOpen||revision!=_revision)return false;
        if (_pokedexFieldPhase002 is not null || _keyItemPhase002 is not null) return false;
        if (_mailDraft002 is not null) return false;
        if (_mailPreviewPhase002 != MailPreviewPhase002.Closed) return HandleMailPreview002(command);
        if (HandleMailbox002(command)) return true;
        if(_page=="BerryPlantBag002" && command is not (CampaignMenuCommand001.Up or CampaignMenuCommand001.Down or CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)) return false;
        if(FieldItems002?.Pending==true)return false;
        if (_page == "Pokedex") return HandlePokedex002(command);
        if (HandlePcMenus005(command)) return true;
        if (HandleCommerceList005(command)) return true;
        if (HandleRelearner005(command)) return true;
        if (HandleBagArrangement005(command)) return true;
        if (HandleSummary005(command)) return true;
        if (_page == "MoveBag" && command is not (CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)) return false;
        if (_page is "Notice" or "PartyNotice")
        {
            if (command is not (CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)) return false;
            if(_page=="Notice" && _fieldNoticeText002 is {Complete:false} text)
            {text.RevealToNextPause();_revision++;return true;}
            if (_page == "Notice" && _return == "Buy" && _pendingPremierBonus > 0)
            {
                ushort amount = CompletePremierBonus();
                SourceSounds005?.Play(_eventOwner ?? "mart", "SE_SELECT");
                if (amount > 0)
                {
                    Notice(amount == 1 ? "I'll throw in a PREMIER BALL, too." :
                        $"I'll throw in {amount} PREMIER BALLS, too.", "Buy");
                    return true;
                }
            }
            if (_page == "PartyNotice" && _return == "Party") ReturnToPartySlot(_partySlot);
            else if (_page == "PartyNotice" && _return == "Mailbox002") ReturnMailbox002();
            else Set(_return);
            return true;
        }
        if (_page == "ReplaceHeldIntro")
        {
            if (command is not (CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)) return false;
            _notice = "Would you like to switch the\ntwo items?";
            Set("ReplaceHeld");
            return true;
        }
        if (_page is "ReplaceHeld" or "MailSend002" or "MailDiscard002" && command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
        {
            _selected = command == CampaignMenuCommand001.Up ? 0 : 1;
            _revision++;
            return true;
        }
        if(_page=="Quantity")
        {
            if(command==CampaignMenuCommand001.Up)_quantity=_quantity==_quantityMax?1:_quantity+1;
            else if(command==CampaignMenuCommand001.Down)_quantity=_quantity==1?_quantityMax:_quantity-1;
            else if(command==CampaignMenuCommand001.Left)_quantity=Math.Max(1,_quantity-10);
            else if(command==CampaignMenuCommand001.Right)_quantity=Math.Min(_quantityMax,_quantity+10);
            else if(command==CampaignMenuCommand001.Cancel)Set(_return);
            else if(command==CampaignMenuCommand001.Confirm)ConfirmQuantity005();
            _revision++;return true;
        }
        if(IsBagList && command is CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)
        {_bagSelections[_pocket]=_selected;_pocket=(_pocket+(command==CampaignMenuCommand001.Left?4:1))%5;_selected=Math.Min(_bagSelections[_pocket],Bag.Length);_revision++;return true;}
        if((_page=="BagAction" || _page == "SortBag" && Entries.Length == 4)&&command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down or CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)
        {
            var entriesInGrid = Entries;
            int next = BattleMenuGrid001.Navigate(_selected, entriesInGrid.Length, command switch
            {
                CampaignMenuCommand001.Up => CampaignBattleCommand.Up,
                CampaignMenuCommand001.Down => CampaignBattleCommand.Down,
                CampaignMenuCommand001.Left => CampaignBattleCommand.Left,
                _ => CampaignBattleCommand.Right
            });
            if (entriesInGrid[next].Length > 0) _selected = next;
            _revision++;
            return true;
        }
        if(IsPartyPicker&&command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down or CampaignMenuCommand001.Left or CampaignMenuCommand001.Right)
        {
            if(command==CampaignMenuCommand001.Up)_selected=(_selected+Slots.Length)%(Slots.Length+1);
            else if(command==CampaignMenuCommand001.Down)_selected=(_selected+1)%(Slots.Length+1);
            else if(command==CampaignMenuCommand001.Right&&_selected==0&&Slots.Length>1)_selected=Math.Clamp(_lastRightPartySlot,1,Slots.Length-1);
            else if(command==CampaignMenuCommand001.Left&&_selected>0&&_selected<Slots.Length){_lastRightPartySlot=_selected;_selected=0;}
            _revision++;return true;
        }
        var entries=Entries;
        if(command==CampaignMenuCommand001.Cancel){Back();_revision++;return true;}
        if(entries.Length==0)return false;
        if(IsBagList&&command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
        {
            var position=CampaignSourceUi001.BagListStep(_selected,_bagScrolls[_pocket],entries.Length,command==CampaignMenuCommand001.Down);
            _selected=position.Selection;_bagScrolls[_pocket]=position.Scroll;
        }
        else if(command==CampaignMenuCommand001.Up)_selected=(_selected+entries.Length-1)%entries.Length;
        else if(command==CampaignMenuCommand001.Down)_selected=(_selected+1)%entries.Length;
        else if(command==CampaignMenuCommand001.Confirm && entries[_selected].Length > 0)Select(entries[_selected]);
        else return false;
        _revision++;return true;
    }
    private void Back()
    {
        switch(_page)
        {
            case "Sprays":_sourceMenuResult005=127;Close();break;
            case "BerryPlantBag002":_sourceMenuResult005=0;Close();break;
            case "Pause":case "BedroomPC":case "PlayerPC":case "Mart":Close();break;
            case "Party":case "Bag":Set("Pause");break;
            case "Decoration":Set("BedroomPC");_selected=2;break;
            case "SortBag":Set("Bag");break;
            case "PartyAction":case "Swap":Set("Party");break;
            case "HeldItem":Set("PartyAction");break;
            case "PartyMail002":Set("PartyAction");break;
            case "MailSend002":case "MailDiscard002":ResolveTakeMail002(false);break;
            case "MailboxGive002":ReturnMailbox002();break;
            case "GiveBag":Set("HeldItem");break;
            case "StorageGiveBag":Set("Storage");break;
            case "MoveHeld":Set("Party");break;
            case "ReplaceHeld":Set(_givingFromParty ? "Party" : "GiveTarget");break;
            case "BagAction":case "ItemTarget":case "GiveTarget":case "PpTarget":Set("Bag");break;
            case "ItemStorage":Set(_origin);break;
            case "Withdraw":case "Deposit":case "TossPc":
                int itemMenuOption=_page=="Withdraw"?0:_page=="Deposit"?1:2;
                Set("ItemStorage");_selected=itemMenuOption;break;
            case "Buy":case "Sell":Notice("Is there anything else I can help\nyou with?","Mart");break;
            case "Confirm":Set(_return);break;
        }
    }
    private void Select(string label)
    {
        if(label=="CANCEL"){Back();return;}
        switch(_page)
        {
            case "BerryPlantBag002":
                _sourceMenuResult005=(ushort)Bag[_selected]; Close(); break;
            case "Sprays":_sourceMenuResult005=_selected;Close();break;
            case "Pause":
                if(label==PokedexEntry002)OpenPokedex002();
                else if(label=="POKéMON")Set("Party");else if(label=="BAG")Set("Bag");
                else if(label=="SAVE"){SaveRequested=true;Close();}else if(label=="OPTION"){OptionsRequested008=true;Close();}
                else if(label==DeveloperText.DevOptions){DeveloperOptionsRequested=true;Close();}else Close();break;
            case "Party":_partySlot=Slots[_selected];Set("PartyAction");break;
            case "PartyAction":
                if(label=="SUMMARY"){_summaryPage=0;_summarySelectedMove005=_summarySwapFrom005=null;Set("Summary");}
                else if(label=="SURF")
                {
                    var surf=SurfPermission002?.Invoke(_partySlot);
                    if(hasFlag?.Invoke(Emerald.World.SourceSurfRules002.Badge)!=true)
                        Notice("This can't be used until a new\nBADGE is obtained.","Party");
                    else if(surf?.Allowed!=true)
                    {
                        string text=surf?.Reason=="AlreadySurfing"?
                            "You're already SURFING.":"You can't SURF here.";
                        Notice(text,"Party");
                    }
                    else
                    {
                        var start=SurfRequest002??throw new InvalidOperationException("Surf needs the field owner.");
                        Close();start(_partySlot);
                    }
                }
                else if(label=="ROCK SMASH")
                {
                    if(hasFlag?.Invoke("FLAG_BADGE03_GET")==true)throw new NotSupportedException("Unlocked Rock Smash field execution is outside the verified opening UI contract.");
                    Notice("This can't be used until a new\nBADGE is obtained.","Party");
                }
                else if(label=="SWITCH"){_swapSlot=_partySlot;Set("Swap");_selected=Array.IndexOf(Slots,_partySlot);}
                else if(label=="ITEM")Set("HeldItem");
                else if(label=="MAIL")OpenPartyMail002();
                else if(label is "FOLLOW" or "STOP FOLLOW")
                {
                    SelectFollower?.Invoke(state.Party.Slots[_partySlot]!);
                    ReturnToPartySlot(_partySlot);
                }
                break;
            case "PartyMail002":SelectPartyMail002(label);break;
            case "MailSend002":case "MailDiscard002":ResolveTakeMail002(label=="YES");break;
            case "MailboxGive002":GiveMailboxLetter002(Slots[_selected]);break;
            case "Swap":
                state.Party.SwapSlots(_swapSlot, Slots[_selected]);
                ReturnToPartySlot(Slots[_selected]);
                break;
            case "HeldItem":
                if (label == "GIVE")
                {
                    _givingFromParty = true;
                    Set("GiveBag");
                }
                else if (label == "TAKE") TakeHeld();
                else if (label == "MOVE")
                {
                    Set("MoveHeld");
                    _selected = Array.IndexOf(Slots, _partySlot);
                }
                break;
            case "MoveHeld":MoveHeld(Slots[_selected]);break;
            case "GiveBag":SelectBagItem008();RequestGiveHeld();break;
            case "StorageGiveBag":ChangeStorageHeld005(Bag[_selected]);break;
            case "Bag":_givingFromParty=false;SelectBagItem008();Set("BagAction");break;
            case "SortBag":ApplyBagSort005(label);break;
            case "BagAction":
                if(label is "REGISTER" or "DESELECT")
                {
                    state.ToggleRegisteredKeyItem002(_item);
                    Set("Bag");
                }
                else if(label=="USE" && _item==ItemId.WailmerPail) UseBagKeyItem002();
                else if (label == "CHECK" && _item == ItemId.OrangeMail) BeginMailPreview002();
                else if(label=="USE" && _item==ItemId.Repel)
                {
                    string? message=(FieldItems002??throw new NotSupportedException("Field items require the World owner.")).BeginRepel();
                    Set("Bag");
                    if(message is not null)Notice(message,"Bag");
                }
                else if(label=="USE" && (_item==ItemId.EscapeRope || SourceFieldItemText002.IsBattleOnly(_item)))
                    FieldItemNotice002((FieldItems002??throw new NotSupportedException("Field items require the World owner.")).RejectUnavailableFieldUse(_item));
                else if(label=="USE" && Pockets[_pocket]=="POCKET_KEY_ITEMS") UseBagKeyItem002();
                else if(label is "USE" or "GIVE"&&state.Party.Count==0)Notice("There is no\nPOKéMON.","Bag");
                else if(label=="USE")Set("ItemTarget");else if(label=="GIVE")Set("GiveTarget");else if(label=="TOSS")Quantity("TossBag",SelectedBagQuantity008,"Bag");break;
            case "ItemTarget":
                _partySlot=Slots[_selected];if(BattleItemEffects.NeedsMoveTarget(_item))Set("PpTarget");else UseMedicine();break;
            case "PpTarget":UseMedicine(_selected);break;
            case "GiveTarget":_partySlot=Slots[_selected];RequestGiveHeld();break;
            case "ReplaceHeld":
                if (label == "YES") GiveHeld();
                else Back();
                break;
            case "BedroomPC":case "PlayerPC":
                if(label=="ITEM STORAGE")Set("ItemStorage");else if(label=="TURN OFF")Close();
                else if(label=="MAILBOX")OpenMailbox002();
                else Set("Decoration");break;
            case "Decoration":
                // The represented opening campaign has the source's empty
                // decoration inventory and no legal acquisition in this span.
                // Nonempty decoration placement is not enabled by this menu.
                _decorationSelection008=_selected;
                SourceSounds005?.Play(_eventOwner??"PC","SE_SELECT");
                PcNotice005(SourcePcUi005.Text(_selected==1?"gText_NoDecorationsInUse":"gText_NoDecorations"),"Decoration");break;
            case "ItemStorage":
                if (_selected is 0 or 2 && state.PcItems001.SlotCount==0)
                    PcNotice005("There are no items.","ItemStorage");
                else if(_selected==0)Set("Withdraw");else if(_selected==1)Set("Deposit");else if(_selected==2)Set("TossPc");break;
            case "Withdraw":case "TossPc":
                StartPcItemAction005(_page);break;
            case "Deposit":case "Sell":
                SelectBagItem008();Quantity(_page,SelectedBagQuantity008,_page);
                if(_page=="Quantity"&&_transaction=="Deposit"&&_quantityMax==1)CommitQuantity();
                else if(_transaction=="Sell"&&_quantityMax==1)Set("Confirm");
                break;
            case "Mart":if(label=="BUY")Set("Buy");else if(label=="SELL")Set("Sell");else Close();break;
            case "Buy":
                _item=CurrentStock002[_selected].Item;
                if(_items.SoldOut(_item)){_commerceListSelection005=_selected;Notice("I'm sorry, but that item is sold out.","Buy");break;}
                var definition=Definition(_item);
                uint price=definition.Price;int max=(int)Math.Min(999,price==0?999:state.Wallet.Money/price);
                if(max==0){_commerceListSelection005=_selected;Notice("You don't have enough money.","Buy");}
                else
                {
                    Quantity("Buy",definition.Important?1:max,"Buy");
                    if(definition.Important)Set("Confirm");
                }
                break;
            case "Confirm":
                if(label=="NO"){Set(_return);break;}CommitQuantity();break;
        }
    }
    private void Quantity(string transaction,int maximum,string destination)
    {_transaction=transaction;_return=destination;_commerceListSelection005=_selected;_quantity=1;_quantityMax=maximum;Set(transaction=="TossBag"&&maximum==1?"Confirm":"Quantity");}
    private void CommitQuantity()
    {
        CampaignItemResult001 result=_transaction switch
        {
            "Withdraw"=>_items.Withdraw(_pcSlot,(ushort)_quantity),"Deposit"=>_items.Deposit(_item,(ushort)_quantity,_bagItemSlot008),
            "TossPc"=>_items.Toss(_pcSlot,(ushort)_quantity,true),"Buy"=>_items.Buy(_martStock002!,_item,(ushort)_quantity),
            "Sell"=>_items.Sell(_item,(ushort)_quantity,_bagItemSlot008),"TossBag"=>CampaignItemServices001.CanTransferLooseItem002(_item)&&state.Inventory.TryRemovePocketStack008(Pockets[_pocket],_bagItemSlot008,(ushort)_quantity)?new(true,"Items discarded."):new(false,"This item cannot be discarded."),
            _=>new(false,"Unreviewed transaction.")
        };
        if(result.Accepted&&_transaction=="Buy")
            _tvPurchases002=SourceTelevisionRules002.RecordPurchase(_tvPurchases002,(ushort)_item,(ushort)_quantity);
        if (result.Accepted && _transaction is "Buy" or "Sell")
            SourceSounds005?.Play(_eventOwner ?? "mart", "SE_SHOP");
        _pendingPremierBonus = result.PendingPremierBonus;
        Notice(CommerceResult005(result),_return);
    }
    private void UseMedicine(int move=-1)
    {
        if(state.Inventory.Count(_item)==0){Notice("The item is no longer in the BAG.","Bag");return;}
        var effect=BattleItemEffects.Apply(_item,state.Party.Slots[_partySlot]!,move);
        if(effect.Applied)
        {
            if (!state.Inventory.TryRemove(_item,1))
                throw new InvalidOperationException("Medicine changed before commit.");
            state.Party.UpdateSlot(_partySlot,_=>effect.Pokemon);
        }
        Notice(effect.Reason,"Bag");
    }
    private void ReturnToPartySlot(int slot)
    {
        Set("Party");
        _selected = Array.IndexOf(Slots, slot);
    }

    private void PartyNotice(string text, string destination)
    {
        _notice = text;
        _return = destination;
        Set("PartyNotice");
    }

    private void RequestGiveHeld()
    {
        if ((_item != ItemId.OrangeMail && !Definition(_item).OrdinaryTransferReviewed) ||
            state.Inventory.Count(_item) == 0)
        {
            PartyNotice("That item can't be held.", _givingFromParty ? "GiveBag" : "Bag");
            return;
        }

        var member = state.Party.Slots[_partySlot]!;
        if (member.HeldItem is { } held)
        {
            if (SourceStorageReleaseRules005.IsMail(held))
            {
                PartyNotice(RemoveMailFirst002, _givingFromParty ? "Party" : "Bag");
                return;
            }
            _notice = $"{Name(member)} is already holding\none {Definition(held).Name}.";
            Set("ReplaceHeldIntro");
            return;
        }
        GiveHeld();
    }

    private void GiveHeld()
    {
        if (_item == ItemId.OrangeMail)
        {
            BeginMailEditor002();
            return;
        }
        string destination = _givingFromParty ? "Party" : "Bag";
        var result=_items.ChangeHeld005(_partySlot,null,_item);
        PartyNotice(result.Reason,destination);
    }

    private void MoveHeld(int destination)
    {
        if (destination == _partySlot) return;
        var source = state.Party.Slots[_partySlot]!;
        var target = state.Party.Slots[destination]!;
        if (source.HeldItem is not { } item) return;
        if (SourceStorageReleaseRules005.IsMail(item) ||
            target.HeldItem is { } other && SourceStorageReleaseRules005.IsMail(other))
        {
            PartyNotice(RemoveMailFirst002, "Party");
            return;
        }
        state.Party.UpdateSlot(_partySlot, member => member with { HeldItem = target.HeldItem });
        state.Party.UpdateSlot(destination, member => member with { HeldItem = item });
        string message = target.HeldItem is null
            ? $"{Name(target)} was given the\n{Definition(item).Name} to hold."
            : $"{Name(source)}'s {Definition(item).Name} and\n{Name(target)}'s {Definition(target.HeldItem.Value).Name} were swapped!";
        PartyNotice(message, "Party");
    }
    private void TakeHeld()
    {
        var mon=state.Party.Slots[_partySlot]!;
        if(mon.HeldItem is null){Set("PartyAction");return;}
        var result=_items.ChangeHeld005(_partySlot,null,null);
        PartyNotice(result.Reason,"Party");
    }
}

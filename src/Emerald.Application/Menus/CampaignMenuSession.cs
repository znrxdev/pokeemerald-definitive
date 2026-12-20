using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Application;

public enum CampaignMenuCommand { Up, Down, Left, Right, Confirm, Cancel, Select, Start, ConfirmReleased }
public sealed record CampaignMenuView(string Page,string Title,IReadOnlyList<string> Entries,int Selection,
    IReadOnlyList<string> Details,string Hint,long Revision,int Pocket=0,int Quantity=1)
{
    public PlayerAvatar Avatar {get;init;}
    public IReadOnlyList<PartyPokemonSnapshot> Party {get;init;}=[];
    public IReadOnlyList<CampaignMenuItemView> Items {get;init;}=[];
    public int BagSelection {get;init;}
    public int BagScroll {get;init;}
    public int PartySelection {get;init;}
    public string ParentPage {get;init;}="";
    public int? BagMoveFrom { get; init; }
    public CampaignPokemonSummary? Summary { get; init; }
    public PokemonNicknameView? Nickname { get; init; }
    public MoveRelearnerView? Relearner { get; init; }
    public IReadOnlyList<CampaignMenuItemView> PcItems { get; init; }=[];
    public string? SourcePcMessage { get; init; }
    public int? PcBackgroundSelection {get;init;}
    public StorageView? Storage { get; init; }
    public CampaignCommerceView? Commerce { get; init; }
    public PokedexView? Pokedex { get; init; }
    public CampaignMailPreviewView? MailPreview { get; init; }
    public int MailboxScroll { get; init; }
    public string? FullFieldNotice {get;init;}
    public PokedexFieldTransitionView? PokedexFieldTransition { get; init; }
    public ItemId? RegisteredKeyItem {get;init;}
    public KeyItemFieldTransitionView? KeyItemFieldTransition {get;init;}
}
public sealed record CampaignMenuItemView(ItemId Id,string Name,ushort Quantity,string Description);

/// <summary>Transient menus borrow Application's actual party, bag, wallet and PC.
/// There is no simulation clock, random stream, copied party or save owner here.</summary>
public sealed partial class CampaignMenuSession(ApplicationGameState state,Func<bool> adventureStarted,PlayerAvatar avatar=PlayerAvatar.Brendan,Func<string,bool>? hasFlag=null,Func<string>? playerName=null,Func<PlayerAvatar>? currentAvatar=null,Func<string>? currentMap=null,Func<string,int>? worldVar=null)
{
    private PlayerAvatar CurrentAvatar => currentAvatar?.Invoke() ?? avatar;
    private string _page="Closed",_return="Pause",_origin="Pause",_notice="";
    private string? _pauseReturnEntry;
    private string? _eventOwner;
    private bool _eventDone;
    private int _selected,_pocket,_partySlot,_swapSlot=-1,_summaryPage;
    private ItemId _item;
    private bool _givingFromParty;
    private bool IsBagList => _page is "Bag" or "GiveBag" or "StorageGiveBag" or "Deposit" or "Sell" or "MoveBag" or "BerryPlantBag002";
    private bool IsPartyPicker => _page is "Party" or "Swap" or "ItemTarget" or "GiveTarget" or "MoveHeld" or "MailboxGive002";
    private int _lastRightPartySlot;
    private readonly int[] _bagSelections=new int[5];
    private readonly int[] _bagScrolls=new int[5];
    private long _revision;
    private readonly CampaignItemServices _items=new(state);
    private TvPurchase[] _tvPurchases=[new(0,0),new(0,0),new(0,0)];
    internal SourceFieldItemUse? FieldItems {get;init;}
    internal Func<int,SurfEligibility>? SurfPermission {get;set;}
    internal Func<PartyPokemon, bool>? FlashRequest { get; set; }
    internal Func<PartyPokemon, bool>? CutRequest { get; set; }
    internal Func<PartyPokemon, bool>? RockSmashRequest { get; set; }
    internal Action<int>? SurfRequest {get;set;}
    internal Func<PartyPokemon, string?>? FollowerAction { get; set; }
    internal Action<PartyPokemon>? SelectFollower { get; set; }
    internal static readonly string[] Pockets=["POCKET_ITEMS","POCKET_POKE_BALLS","POCKET_TM_HM","POCKET_BERRIES","POCKET_KEY_ITEMS"];
    public bool IsOpen=>_page!="Closed";
    public bool SaveRequested {get;private set;}
    public bool ControlsRequested {get;private set;}
    public bool OptionsRequested {get;private set;}
    public bool DeveloperOptionsAvailable { get; private set; }
    private bool _developerOptionsRequested;
    public bool TakeDeveloperOptionsRequest()
    {
        bool requested = _developerOptionsRequested;
        _developerOptionsRequested = false;
        return requested;
    }
    public bool EventOwned=>_eventOwner is not null;
    public string Page=>_page;
    private int[] Slots=>Enumerable.Range(0,PartyState.MaxPartySize).Where(i=>state.Party.Slots[i] is not null).ToArray();
    private InventoryStack[] BagStacks=>state.Inventory.PocketStacks(Pockets[_pocket]).ToArray();
    private ItemId[] Bag=>BagStacks.Select(stack=>stack.Item).ToArray();
    private int _bagItemSlot;
    private int SelectedBagQuantity => BagStacks.ElementAtOrDefault(_bagItemSlot) is {} stack &&
        stack.Item == _item ? stack.Quantity : 0;
    private void SelectBagItem()
    {
        _bagItemSlot = _selected;
        _item = BagStacks[_selected].Item;
    }
    private static CampaignItemDefinition Definition(ItemId item)=>CampaignItemServices.Describe(item);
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
        _developerOptionsRequested = false;
        SaveRequested=ControlsRequested=OptionsRequested=false;
        _origin="Pause";
        _pauseReturnEntry=null;
        Set("Pause");
    }
    public void ReturnFromFieldOptions(bool? developerOptionsAvailable = null)
    {
        if(IsOpen||!OptionsRequested)throw new InvalidOperationException("No completed field-options handoff.");
        OpenField(developerOptionsAvailable ?? DeveloperOptionsAvailable);_selected=Array.IndexOf(Entries,"OPTION");_revision++;
    }
    public bool Execute(string owner,string service,IReadOnlyList<ItemId>? stock=null)
    {
        if(_eventOwner is null)
        {
            if(IsOpen)throw new InvalidOperationException("A field menu already owns controls.");
            if(service is "Mart" or "Sprays")
            {
                if(service=="Mart"&&state.Television is not null)
                {
                    if(currentMap is null||playerName is null||hasFlag is null||state.PlayerIdentity is null)
                        throw new InvalidOperationException("A native TV shop needs the real world/name/identity context.");
                    if(hasFlag("FLAG_SYS_GAME_CLEAR"))throw new NotSupportedException("Post-Champion shop news require their source contract.");
                    _=TelevisionRules.ShopSection(currentMap());
                }
                var items=stock?.ToArray() ?? (service=="Mart"?CampaignItemServices.StockOldale(adventureStarted()).Select(row=>row.Item).ToArray():[]);
                if(items.Length==0 || items.Distinct().Count()!=items.Length)
                    throw new InvalidDataException("The source shop has empty or duplicate stock.");
                foreach(var item in items)_=Definition(item);
                _martStock=items;
                _tvPurchases=[new(0,0),new(0,0),new(0,0)];
            }
            SaveRequested=ControlsRequested=OptionsRequested=false;
            _developerOptionsRequested = false;
            if(service=="BerryPlantBag002")
            {
                _pocket=Array.IndexOf(Pockets,"POCKET_BERRIES");
                _sourceMenuResult=0;
            }
            _eventOwner=owner;_eventDone=false;_origin=service;Set(service);return false;
        }
        if(owner!=_eventOwner||service!=_origin)throw new InvalidOperationException("Source menu continuation changed owner.");
        if(service is "Mart" or "Sprays" && stock is not null && !_martStock!.SequenceEqual(stock))
            throw new InvalidOperationException("The source shop stock changed during its continuation.");
        if(!_eventDone)return false;
        _eventOwner=null;_eventDone=false;_martStock=null;return true;
    }
    private void Set(string page)
    {
        // The field menu and its child pages share this session, not their cursor.
        // Remember the action by identity so conditional entries cannot shift it.
        if (_page == "Pause" && page != "Pause") _pauseReturnEntry = Entries.ElementAtOrDefault(_selected);
        bool returnToCommerce = page == _return && _page is "Quantity" or "Confirm" or "Notice" &&
            page is "Buy" or "Withdraw" or "TossPc";
        if (IsBagList) _bagSelections[_pocket] = _selected;
        if (page is not ("Quantity" or "Confirm" or "Notice")) _transaction = null;
        _page = page;
        if(page=="Buy" && !returnToCommerce)_martScroll=0;
        if (page is not ("Withdraw" or "TossPc")) _pcItemMoveFrom=null;
        _selected = page switch
        {
            "Pause" => Math.Max(0, Array.IndexOf(Entries, _pauseReturnEntry)),
            _ when IsBagList => Math.Min(_bagSelections[_pocket], Bag.Length),
            _ => 0
        };
        if (returnToCommerce) _selected = Math.Min(_commerceListSelection,Entries.Length-1);
        _revision++;
    }
    private void Notice(string text,string destination){_fieldNoticeText=null;_notice=text;_return=destination;Set("Notice");}
    private void Close()
    {
        if(_page!="Closed"&&_origin=="Mart")
            state.QuitSourceShop(_tvPurchases,currentMap?.Invoke()??"",playerName?.Invoke()??"",hasFlag?.Invoke("FLAG_SYS_GAME_CLEAR")==true);
        _page="Closed";_revision++;if(_eventOwner is not null)_eventDone=true;
    }
    private string[] FieldEntries()
    {
        var entries = new List<string>(7);
        if (PokedexHistory?.Obtained == true || hasFlag?.Invoke("FLAG_SYS_POKEDEX_GET") == true)
            entries.Add(PokedexEntry);
        if (state.Party.Count != 0) entries.Add("POKéMON");
        if (PokenavAvailable) entries.Add(PokenavEntry);
        entries.AddRange(["BAG", "SAVE", "OPTION"]);
        if (DeveloperOptionsAvailable) entries.Add(DeveloperText.DevOptions);
        entries.Add("EXIT");
        return entries.ToArray();
    }

    private string[] Entries=>_page switch
    {
        "Pause"=>FieldEntries(),
        "Pokenav" or "MatchCall" or "MatchCallAction" or "PokenavStartTutorial" => PokenavEntries(),
        "Party" or "Swap" or "ItemTarget" or "GiveTarget" or "MoveHeld" or "MailboxGive002"=>Slots.Select(i=>$"{Name(state.Party.Slots[i]!)} Lv{state.Party.Slots[i]!.Pokemon.Level}  {state.Party.Slots[i]!.CurrentHp}/{state.Party.Slots[i]!.MaxHp}").Append("CANCEL").ToArray(),
        "PartyAction"=>PartyActions(),
        "PartyMail002"=>["READ","TAKE","CANCEL"],
        "HeldItem"=>state.Party.Slots[_partySlot]!.HeldItem is null?["GIVE","CANCEL"]:["GIVE","TAKE","MOVE","CANCEL"],
        "Bag" or "GiveBag" or "StorageGiveBag" or "Deposit" or "Sell" or "MoveBag" or "BerryPlantBag002"=>BagStacks.Select(stack=>$"{Definition(stack.Item).Name} x{stack.Quantity}").Append("CANCEL").ToArray(),
        "BagAction" when MachineCatalog.Find(_item) is not null => ["USE", "", "CANCEL", ""],
        "BagAction" when _item == ItemId.OrangeMail => ["CHECK", "GIVE", "TOSS", "CANCEL"],
        "BagAction" when Pockets[_pocket]=="POCKET_KEY_ITEMS" =>
            ["USE",state.RegisteredKeyItem==_item?"DESELECT":"REGISTER","","CANCEL"],
        "BagAction"=>Pockets[_pocket]=="POCKET_POKE_BALLS"
            ?["GIVE","","TOSS","CANCEL"]:["USE","GIVE","TOSS","CANCEL"],
        "SortBag" => SortOptions(),
        "PpTarget"=>state.Party.Slots[_partySlot]!.Moves.Select(m=>$"{MoveCatalog.Get((MoveId)m.MoveId).Name} {m.CurrentPp}/{m.MaxPp}").Append("CANCEL").ToArray(),
        "BedroomPC"=>["ITEM STORAGE","MAILBOX","DECORATION","TURN OFF"],
        "PlayerPC"=>["ITEM STORAGE","MAILBOX","TURN OFF"],
        "Mailbox002"=>MailboxEntries(),
        "MailboxAction002"=>["READ","MOVE TO BAG","GIVE","CANCEL"],
        "MailboxErase002"=>["YES","NO"],
        "Decoration"=>SourcePcUi.DecorationEntries.ToArray(),
        "ItemStorage"=>["WITHDRAW ITEM","DEPOSIT ITEM","TOSS ITEM","CANCEL"],
        "PCMain"=>[SourcePcUi.Text("gText_SomeonesPC"),SourcePcUi.Text("gText_PlayersPC").Replace("{PLAYER}",playerName?.Invoke()??throw new InvalidOperationException("PC needs the actual player name.")),SourcePcUi.Text("gText_LogOff")],
        "StorageMenu"=>SourcePcUi.StorageMenu.Select(option=>option.Label).ToArray(),
        "Withdraw" or "TossPc"=>state.PcItems.Snapshot().Select(i=>$"{Definition(i.Item).Name} x{i.Quantity}").Append("CANCEL").ToArray(),
        "Mart"=>["BUY","SELL","QUIT"],
        "Sprays"=>_martStock!.Select(item=>Definition(item).Name).Append("CANCEL").ToArray(),
        "Buy"=>CurrentStock.Select(i=>$"{i.Name}  "+(i.SoldOut?"SOLD OUT":$"${i.Price}")).Append("CANCEL").ToArray(),
        "Confirm" or "ReplaceHeld" or "MailSend002" or "MailDiscard002"=>["YES","NO"],
        _=>[]
    };
    private string[] PartyActions()
    {
        var actions=new List<string>{"SUMMARY"};
        if (_eventOwner is null && CutRequest is not null &&
            state.Party.Slots[_partySlot] is { } user && user.Origin005?.IsEgg != true &&
            user.Moves.Any(move => move.MoveId == (int)MoveId.Cut))
            actions.Add("CUT");
        if (_eventOwner is null && FlashRequest is not null &&
            state.Party.Slots[_partySlot] is { } lightUser && lightUser.Origin005?.IsEgg != true &&
            lightUser.Moves.Any(move => move.MoveId == (int)MoveId.Flash))
            actions.Add("FLASH");
        if(state.Party.Slots[_partySlot]!.Moves.Any(m=>m.MoveId==(int)MoveId.RockSmash))actions.Add("ROCK SMASH");
        if(state.Party.Slots[_partySlot]!.Moves.Any(m=>m.MoveId==Emerald.World.SourceSurfRules.Move))actions.Add("SURF");
        if(state.Party.Count>1)actions.Add("SWITCH");
        var member = state.Party.Slots[_partySlot]!;
        if (member.Origin005?.IsEgg != true)
            actions.Add(member.HeldItem is { } item && SourceStorageReleaseRules.IsMail(item) ? "MAIL" : "ITEM");
        if (_eventOwner is null && FollowerAction?.Invoke(member) is { } followerAction)
            actions.Add(followerAction);
        actions.Add("CANCEL");return actions.ToArray();
    }
    public CampaignMenuView Snapshot
    {
        get
        {
            string title=_page switch{"Pause"=>"MENU","Bag" or "GiveBag" or "Deposit" or "Sell" or "BerryPlantBag002"=>Pockets[_pocket].Replace("POCKET_","").Replace('_',' '),"Mart" or "Buy"=>"POKéMON MART",_=>_page.ToUpperInvariant()};
            var details=new List<string>();
            if (_page is "Pokenav" or "PokenavTutorial" or "MatchCall" or "MatchCallAction" or "MatchCallMessage")
            {
                title = PokenavTitle();
                details.AddRange(PokenavDetails());
            }
            if(_page is "Notice" or "PartyNotice" or "ReplaceHeldIntro" or "ReplaceHeld" or "BagSortNotice" or "MailSend002" or "MailDiscard002")details.Add(VisibleNotice());
            if(_page is "Mart" or "Buy" or "Sell" or "Quantity" or "Confirm")details.Add("MONEY $"+state.Wallet.Money);
            if(_page=="Quantity")details.Add($"How many? x{SelectedQuantity} / {Transaction.Maximum}");
            if(_page=="Confirm")details.Add($"{Transaction.Action.ToString().ToUpperInvariant()} x{SelectedQuantity} {Definition(_item).Name}?");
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
            return new(_page,title,Entries,_selected,details,"A: Confirm  B: Back",_revision,_pocket,SelectedQuantity)
            {
                Avatar=CurrentAvatar,Party=state.Party.Snapshot().Slots.OfType<PartyPokemonSnapshot>().ToArray(),
                Items=BagStacks.Select(stack=>new CampaignMenuItemView(stack.Item,Definition(stack.Item).Name,stack.Quantity,Definition(stack.Item).Description)).ToArray(),
                BagSelection=IsBagList?_selected:_bagSelections[_pocket],
                MailPreview=MailPreviewSnapshot(),
                MailboxScroll=_mailboxScroll,
                BagScroll=Math.Min(_bagScrolls[_pocket],Math.Max(0,Bag.Length+1-8)),
                PartySelection=IsPartyPicker?(_selected<Slots.Length?Slots[_selected]:6):_partySlot,
                ParentPage=_return,
                FullFieldNotice=_page=="Notice"&&_fieldNoticeText is not null?_notice:null,
                BagMoveFrom = _page == "MoveBag" ? _bagMoveFrom : null,
                Summary = _page is "Summary" or "SummaryRelearnPick" ? SummaryView() : null,
                Relearner = _page is "Relearn" or "SummaryRelearnPick" ? RelearnerView() : null,
                PcItems = state.PcItems.Snapshot().Select(item=>new CampaignMenuItemView(item.Item,Definition(item.Item).Name,item.Quantity,Definition(item.Item).Description)).ToArray(),
                SourcePcMessage = ResolvePcMessage(),
                PcBackgroundSelection=_page=="PcNotice"&&_return=="Decoration"?_decorationSelection:null,
                Storage = _page is "Storage" or "StorageSummary" ? StorageView() : null,
                Commerce = CommerceView(),
                Pokedex = _page == "Pokedex" ? _pokedex?.Snapshot : null,
                PokedexFieldTransition = PokedexFieldTransition,
                KeyItemFieldTransition = KeyItemFieldTransition,
                RegisteredKeyItem = state.RegisteredKeyItem,
                Nickname = _page == "SummaryRename" ? NicknameEditor?.Snapshot(state.Party.Slots[_partySlot]!) :
                    _page == "Storage" ? BoxNameEditor?.BoxSnapshot() : null
            };
        }
    }
    public void Abort(string owner)
    {
        if(_eventOwner!=owner)return;
        CompletePremierBonus();
        _transaction = null;
        EndRelearner();
        EndMailUi();
        BoxNameEditor=null;
        _page="Closed";_eventOwner=null;_eventDone=false;_martStock=null;_revision++;
    }
    public bool Handle(long revision,CampaignMenuCommand command)
    {
        if(!IsOpen||revision!=_revision)return false;
        if (_pokedexFieldPhase is not null || _keyItemPhase is not null) return false;
        if (_mailDraft is not null) return false;
        if (_mailPreviewPhase != MailPreviewPhase.Closed) return HandleMailPreview(command);
        if (HandleMailbox(command)) return true;
        if(_page=="BerryPlantBag002" && command is not (CampaignMenuCommand.Up or CampaignMenuCommand.Down or CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)) return false;
        if(FieldItems?.Pending==true)return false;
        if (_page == "Pokedex") return HandlePokedex(command);
        if (HandlePokenav(command)) return true;
        if (HandlePcMenus(command)) return true;
        if (HandleCommerceList(command)) return true;
        if (HandleRelearner(command)) return true;
        if (HandleBagArrangement(command)) return true;
        if (HandleSummary(command)) return true;
        if (_page == "MoveBag" && command is not (CampaignMenuCommand.Up or CampaignMenuCommand.Down)) return false;
        if (_page is "Notice" or "PartyNotice")
        {
            if (command is not (CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)) return false;
            if(_page=="Notice" && _fieldNoticeText is {Complete:false} text)
            {text.RevealToNextPause();_revision++;return true;}
            if (_page == "Notice" && _return == "Buy" && _pendingPremierBonus > 0)
            {
                ushort amount = CompletePremierBonus();
                SourceSounds?.Play(_eventOwner ?? "mart", "SE_SELECT");
                if (amount > 0)
                {
                    Notice(amount == 1 ? "I'll throw in a PREMIER BALL, too." :
                        $"I'll throw in {amount} PREMIER BALLS, too.", "Buy");
                    return true;
                }
            }
            if (_page == "PartyNotice" && _return == "Party") ReturnToPartySlot(_partySlot);
            else if (_page == "PartyNotice" && _return == "Mailbox002") ReturnMailbox();
            else Set(_return);
            return true;
        }
        if (_page == "ReplaceHeldIntro")
        {
            if (command is not (CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)) return false;
            _notice = "Would you like to switch the\ntwo items?";
            Set("ReplaceHeld");
            return true;
        }
        if (_page is "ReplaceHeld" or "MailSend002" or "MailDiscard002" && command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
        {
            _selected = command == CampaignMenuCommand.Up ? 0 : 1;
            _revision++;
            return true;
        }
        if (_page == "Quantity")
        {
            if (command == CampaignMenuCommand.Cancel) Set(_return);
            else if (command == CampaignMenuCommand.Confirm) ConfirmQuantity();
            else Transaction.Adjust(command);
            _revision++;
            return true;
        }
        if(IsBagList && command is CampaignMenuCommand.Left or CampaignMenuCommand.Right)
        {_bagSelections[_pocket]=_selected;_pocket=(_pocket+(command==CampaignMenuCommand.Left?4:1))%5;_selected=Math.Min(_bagSelections[_pocket],Bag.Length);_revision++;return true;}
        if((_page=="BagAction" || _page == "SortBag" && Entries.Length == 4)&&command is CampaignMenuCommand.Up or CampaignMenuCommand.Down or CampaignMenuCommand.Left or CampaignMenuCommand.Right)
        {
            var entriesInGrid = Entries;
            int next = BattleMenuGrid.Navigate(_selected, entriesInGrid.Length, command switch
            {
                CampaignMenuCommand.Up => CampaignBattleCommand.Up,
                CampaignMenuCommand.Down => CampaignBattleCommand.Down,
                CampaignMenuCommand.Left => CampaignBattleCommand.Left,
                _ => CampaignBattleCommand.Right
            });
            if (entriesInGrid[next].Length > 0) _selected = next;
            _revision++;
            return true;
        }
        if(IsPartyPicker&&command is CampaignMenuCommand.Up or CampaignMenuCommand.Down or CampaignMenuCommand.Left or CampaignMenuCommand.Right)
        {
            if(command==CampaignMenuCommand.Up)_selected=(_selected+Slots.Length)%(Slots.Length+1);
            else if(command==CampaignMenuCommand.Down)_selected=(_selected+1)%(Slots.Length+1);
            else if(command==CampaignMenuCommand.Right&&_selected==0&&Slots.Length>1)_selected=Math.Clamp(_lastRightPartySlot,1,Slots.Length-1);
            else if(command==CampaignMenuCommand.Left&&_selected>0&&_selected<Slots.Length){_lastRightPartySlot=_selected;_selected=0;}
            _revision++;return true;
        }
        var entries=Entries;
        if(command==CampaignMenuCommand.Cancel){Back();_revision++;return true;}
        if(entries.Length==0)return false;
        if(IsBagList&&command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
        {
            var position=CampaignSourceUi.BagListStep(_selected,_bagScrolls[_pocket],entries.Length,command==CampaignMenuCommand.Down);
            _selected=position.Selection;_bagScrolls[_pocket]=position.Scroll;
        }
        else if(command==CampaignMenuCommand.Up)_selected=(_selected+entries.Length-1)%entries.Length;
        else if(command==CampaignMenuCommand.Down)_selected=(_selected+1)%entries.Length;
        else if(command==CampaignMenuCommand.Confirm && entries[_selected].Length > 0)Select(entries[_selected]);
        else return false;
        _revision++;return true;
    }
    private void Back()
    {
        switch(_page)
        {
            case "Sprays":_sourceMenuResult=127;Close();break;
            case "BerryPlantBag002":_sourceMenuResult=0;Close();break;
            case "Pause":case "BedroomPC":case "PlayerPC":case "Mart":Close();break;
            case "Party":case "Bag":Set("Pause");break;
            case "PokenavStartTutorial": _sourceMenuResult = 127; Close(); break;
            case "Pokenav": Set("Pause"); break;
            case "MatchCall" when EventOwned: Set("PokenavTutorial"); break;
            case "MatchCall": Set("Pokenav"); _selected = 1; break;
            case "MatchCallAction": ReturnToContacts(); break;
            case "Decoration":Set("BedroomPC");_selected=2;break;
            case "SortBag":Set("Bag");break;
            case "PartyAction":case "Swap":Set("Party");break;
            case "HeldItem":Set("PartyAction");break;
            case "PartyMail002":Set("PartyAction");break;
            case "MailSend002":case "MailDiscard002":ResolveTakeMail(false);break;
            case "MailboxGive002":ReturnMailbox();break;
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
                _sourceMenuResult=(ushort)Bag[_selected]; Close(); break;
            case "Sprays":_sourceMenuResult=_selected;Close();break;
            case "Pause":
                if(label==PokedexEntry)OpenPokedex();
                else if(label==PokenavEntry)Set("Pokenav");
                else if(label=="POKéMON")Set("Party");else if(label=="BAG")Set("Bag");
                else if(label=="SAVE"){SaveRequested=true;Close();}else if(label=="OPTION"){OptionsRequested=true;Close();}
                else if(label==DeveloperText.DevOptions){_developerOptionsRequested=true;Close();}else Close();break;
            case "PokenavStartTutorial": _sourceMenuResult = _selected; Close(); break;
            case "Pokenav": case "MatchCall": case "MatchCallAction":
                SelectPokenav(label); break;
            case "Party":_partySlot=Slots[_selected];Set("PartyAction");break;
            case "PartyAction":
                if(label=="SUMMARY"){_summaryPage=0;_summarySelectedMove=_summarySwapFrom=null;Set("Summary");}
                else if (label == "FLASH")
                {
                    var user = state.Party.Slots[_partySlot]!;
                    Close();
                    if (FlashRequest?.Invoke(user) != true)
                        Notice("You can't use FLASH here.", "Party");
                }
                else if (label == "CUT")
                {
                    var user = state.Party.Slots[_partySlot]!;
                    Close();
                    if (CutRequest?.Invoke(user) != true)
                        Notice("You can't use CUT here.", "Party");
                }
                else if(label=="SURF")
                {
                    var surf=SurfPermission?.Invoke(_partySlot);
                    if(hasFlag?.Invoke(Emerald.World.SourceSurfRules.Badge)!=true)
                        Notice("This can't be used until a new\nBADGE is obtained.","Party");
                    else if(surf?.Allowed!=true)
                    {
                        string text=surf?.Reason=="AlreadySurfing"?
                            "You're already SURFING.":"You can't SURF here.";
                        Notice(text,"Party");
                    }
                    else
                    {
                        var start=SurfRequest??throw new InvalidOperationException("Surf needs the field owner.");
                        Close();start(_partySlot);
                    }
                }
                else if(label=="ROCK SMASH")
                {
                    if (hasFlag?.Invoke("FLAG_BADGE03_GET") != true)
                        Notice("This can't be used until a new\nBADGE is obtained.", "Party");
                    else
                    {
                        var user = state.Party.Slots[_partySlot]!;
                        Close();
                        if (RockSmashRequest?.Invoke(user) != true)
                            Notice("You can't use ROCK SMASH here.", "Party");
                    }
                }
                else if(label=="SWITCH"){_swapSlot=_partySlot;Set("Swap");_selected=Array.IndexOf(Slots,_partySlot);}
                else if(label=="ITEM")Set("HeldItem");
                else if(label=="MAIL")OpenPartyMail();
                else if(label is "FOLLOW" or "STOP FOLLOW")
                {
                    SelectFollower?.Invoke(state.Party.Slots[_partySlot]!);
                    ReturnToPartySlot(_partySlot);
                }
                break;
            case "PartyMail002":SelectPartyMail(label);break;
            case "MailSend002":case "MailDiscard002":ResolveTakeMail(label=="YES");break;
            case "MailboxGive002":GiveMailboxLetter(Slots[_selected]);break;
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
            case "GiveBag":SelectBagItem();RequestGiveHeld();break;
            case "StorageGiveBag":ChangeStorageHeld(Bag[_selected]);break;
            case "Bag":_givingFromParty=false;SelectBagItem();Set("BagAction");break;
            case "SortBag":ApplyBagSort(label);break;
            case "BagAction":
                if(label is "REGISTER" or "DESELECT")
                {
                    state.ToggleRegisteredKeyItem(_item);
                    Set("Bag");
                }
                else if(label=="USE" && _item==ItemId.WailmerPail) UseBagKeyItem();
                else if (label == "CHECK" && _item == ItemId.OrangeMail) BeginMailPreview();
                else if(label=="USE" && _item==ItemId.Repel)
                {
                    string? message=(FieldItems??throw new NotSupportedException("Field items require the World owner.")).BeginRepel();
                    Set("Bag");
                    if(message is not null)Notice(message,"Bag");
                }
                else if(label=="USE" && (_item==ItemId.EscapeRope || SourceFieldItemText.IsBattleOnly(_item)))
                    FieldItemNotice((FieldItems??throw new NotSupportedException("Field items require the World owner.")).RejectUnavailableFieldUse(_item));
                else if(label=="USE" && Pockets[_pocket]=="POCKET_KEY_ITEMS") UseBagKeyItem();
                else if(label is "USE" or "GIVE"&&state.Party.Count==0)Notice("There is no\nPOKéMON.","Bag");
                else if(label=="USE")Set("ItemTarget");else if(label=="GIVE")Set("GiveTarget");else if(label=="TOSS")BeginTransaction(ItemAction.TossBag, SelectedBagQuantity);break;
            case "ItemTarget":
                _partySlot = Slots[_selected];
                if (MachineCatalog.Find(_item) is { } machine) StartMachineLesson(machine);
                else if (BattleItemEffects.NeedsMoveTarget(_item)) Set("PpTarget");
                else UseMedicine();
                break;
            case "PpTarget":UseMedicine(_selected);break;
            case "GiveTarget":_partySlot=Slots[_selected];RequestGiveHeld();break;
            case "ReplaceHeld":
                if (label == "YES") GiveHeld();
                else Back();
                break;
            case "BedroomPC":case "PlayerPC":
                if(label=="ITEM STORAGE")Set("ItemStorage");else if(label=="TURN OFF")Close();
                else if(label=="MAILBOX")OpenMailbox();
                else Set("Decoration");break;
            case "Decoration":
                // The represented opening campaign has the source's empty
                // decoration inventory and no legal acquisition in this span.
                // Nonempty decoration placement is not enabled by this menu.
                _decorationSelection=_selected;
                SourceSounds?.Play(_eventOwner??"PC","SE_SELECT");
                PcNotice(SourcePcUi.Text(_selected==1?"gText_NoDecorationsInUse":"gText_NoDecorations"),"Decoration");break;
            case "ItemStorage":
                if (_selected is 0 or 2 && state.PcItems.SlotCount==0)
                    PcNotice("There are no items.","ItemStorage");
                else if(_selected==0)Set("Withdraw");else if(_selected==1)Set("Deposit");else if(_selected==2)Set("TossPc");break;
            case "Withdraw":case "TossPc":
                StartPcItemAction();
                break;
            case "Deposit":case "Sell":
                SelectBagItem();
                BeginTransaction(_page == "Deposit" ? ItemAction.Deposit : ItemAction.Sell, SelectedBagQuantity);
                break;
            case "Mart":if(label=="BUY")Set("Buy");else if(label=="SELL")Set("Sell");else Close();break;
            case "Buy":
                BeginPurchase();
                break;
            case "Confirm":
                if (label == "NO") Set(_return);
                else CommitQuantity();
                break;
        }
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
            if (SourceStorageReleaseRules.IsMail(held))
            {
                PartyNotice(RemoveMailFirst, _givingFromParty ? "Party" : "Bag");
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
            BeginMailEditor();
            return;
        }
        string destination = _givingFromParty ? "Party" : "Bag";
        var result=_items.ChangeHeld(_partySlot,null,_item);
        PartyNotice(result.Reason,destination);
    }

    private void MoveHeld(int destination)
    {
        if (destination == _partySlot) return;
        var source = state.Party.Slots[_partySlot]!;
        var target = state.Party.Slots[destination]!;
        if (source.HeldItem is not { } item) return;
        if (SourceStorageReleaseRules.IsMail(item) ||
            target.HeldItem is { } other && SourceStorageReleaseRules.IsMail(other))
        {
            PartyNotice(RemoveMailFirst, "Party");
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
        var result=_items.ChangeHeld(_partySlot,null,null);
        PartyNotice(result.Reason,"Party");
    }
}

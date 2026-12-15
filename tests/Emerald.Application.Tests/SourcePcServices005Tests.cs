using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourcePcServices005Tests
{
    private static PartyPokemon Mon(uint identity)=>PartyPokemon.Create(identity,
        new(SpeciesId.Mudkip,5,135,NatureId.Hardy,default,default,67),[new((int)MoveId.Tackle,3,56),new((int)MoveId.Growl,0,40)]);
    [Fact]
    public void NativeCaptureAndPcPlacementHaveDifferentPpContracts()
    {
        var member=Mon(1) with {CurrentHp=1,Status=new(PrimaryStatusCondition.Paralysis)};
        var captured=new PokemonStorageState();captured.Deposit(new(0,0),member);
        Assert.Equal(new byte[]{56,40},captured.Get(new(0,0))!.Moves.Select(move=>move.CurrentPp));
        Assert.Equal(1,captured.Get(new(0,0))!.CurrentHp);
        var placed=new PokemonStorageState();placed.PlaceFromPc(new(0,0),member);
        Assert.Same(member,placed.Get(new(0,0)));
        Assert.Equal(new byte[]{3,0},placed.Get(new(0,0))!.Moves.Select(move=>move.CurrentPp));
        Assert.Equal(PrimaryStatusCondition.Paralysis,placed.Get(new(0,0))!.Status.Condition);
        Assert.Throws<InvalidOperationException>(()=>placed.PlaceFromPc(new(0,1),member));
        Assert.Null(placed.Get(new(0,1)));
    }
    [Fact]
    public void PartyBoxExchangePreservesIdentityPpAndRejectsLastUsableLossAtomically()
    {
        var session=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(session);var owner=session.GameState.CampaignServices!;
        var party=Mon(1);var reserve=Mon(2);session.Party.Add(party);session.Party.SelectActive(0);
        owner.Storage.PlaceFromPc(new(0,0),reserve with{CurrentHp=0});
        Assert.Throws<InvalidOperationException>(()=>owner.SwapPartyWithBox(0,new(0,0)));
        Assert.Same(party,session.Party.Active);Assert.Equal(2u,owner.Storage.Get(new(0,0))!.Personality);
        owner.Storage.PlaceFromPc(new(0,1),reserve with{Personality=3});
        var random=session.GameState.RandomState;owner.SwapPartyWithBox(0,new(0,1));
        Assert.Equal(3u,session.Party.Active!.Personality);Assert.Same(party,owner.Storage.Get(new(0,1)));
        Assert.Equal(new byte[]{3,0},session.Party.Active.Moves.Select(move=>move.CurrentPp));
        Assert.Equal(random,session.GameState.RandomState);
    }
    [Theory]
    [InlineData(0)][InlineData(1)][InlineData(2)][InlineData(127)]
    public void SpecialResultReachesScriptScratchAfterSuspensionAndIsConsumedOnce(int result)
    {
        var source=new CompletedMenu(result);var services=new NativeEventServices(new RecordingDialogueService(),new NoopEventHostService(),specials:source);
        var executor=new EventScriptExecutor([new(EventOpCode.Special,"ScriptMenu_CreatePCMultichoice"),
            new(EventOpCode.CopyVar,"VAR_0x8000",Target:"VAR_RESULT"),new(EventOpCode.End)],"pc-result-test");
        executor.Context.Vars["VAR_RESULT"]=999;
        executor.RunUntilSuspendedOrComplete(()=>null,services:services);
        Assert.Equal(WorldEventPhase.SuspendedForSpecial,executor.Context.Phase);
        Assert.Equal(999,executor.Context.Vars["VAR_RESULT"]);
        source.Answered=true;executor.RunUntilSuspendedOrComplete(()=>null,services:services);
        Assert.Equal(WorldEventPhase.Completed,executor.Context.Phase);
        Assert.Equal(result,executor.Context.Vars["VAR_RESULT"]);Assert.Equal(result,executor.Context.Vars["VAR_0x8000"]);
        Assert.Null(source.TakeCompletedResult("pc-result-test","ScriptMenu_CreatePCMultichoice"));
    }
    [Fact]
    public void MenuProjectionUsesEffectiveModernOrderAndNativeCancellation()
    {
        Assert.Equal(0x83,SourcePcUi.PcBehavior);Assert.Equal(127,SourcePcUi.CancelResult);
        Assert.Equal(new[]{"MOVE POKéMON","DEPOSIT POKéMON","WITHDRAW POKéMON","MOVE ITEMS","SEE YA!"},SourcePcUi.StorageMenu.Select(option=>option.Label));
        var state=LegalNewGameTests.New().GameState;
        var menu=new CampaignMenuSession(state,()=>false,playerName:()=>"MAY");
        Assert.False(menu.Execute("source-pc","PCMain"));
        Assert.Equal(new[]{"SOMEONE'S PC","MAY's PC","LOG OFF"},menu.Snapshot.Entries);
        Assert.True(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand.Up));Assert.Equal(0,menu.Snapshot.Selection);
        Assert.True(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand.Cancel));
        Assert.Equal(127,menu.SourceMenuResult);Assert.True(menu.Execute("source-pc","PCMain"));
    }
    private sealed class CompletedMenu(int result):ISourceSpecialService
    {
        public bool Answered;
        private bool _consumed;
        public bool Execute(string execution,string special)=>Answered;
        public int? TakeCompletedResult(string execution,string special)
        {if(!Answered||_consumed)return null;_consumed=true;return result;}
        public void Cancel(string execution){}
    }
    [Fact]
    public void PcPlacementUsesTheChosenEmptyPartySlotThenCompactsAtTheMenuBoundary()
    {
        var session=LegalNewGameTests.New();var owner=session.GameState.CampaignServices!;
        var first=Mon(10);var boxed=Mon(11);session.Party.Add(first);session.Party.SelectActive(0);
        owner.Storage.PlaceFromPc(new(0,0),boxed);owner.WithdrawToSlot(new(0,0),5);
        Assert.Same(boxed,session.Party.Slots[5]);Assert.Null(session.Party.Slots[1]);Assert.Same(first,session.Party.Active);
        session.Party.CompactForPc();Assert.Same(boxed,session.Party.Slots[1]);Assert.Null(session.Party.Slots[5]);
        Assert.Equal(new byte[]{3,0},boxed.Moves.Select(move=>move.CurrentPp));Assert.Same(first,session.Party.Active);
    }
    [Fact]
    public void SharedHeldItemServiceSupportsTheBoxWithoutChangingPokemonOrRandom()
    {
        var session=LegalNewGameTests.New();var state=session.GameState;var owner=state.CampaignServices!;
        var member=Mon(7);owner.Storage.PlaceFromPc(new(0,0),member);var random=state.RandomState;
        var service=new CampaignItemServices(state);
        Assert.False(service.ChangeHeld(null,new(0,0),ItemId.Potion).Accepted);
        Assert.Same(member,owner.Storage.Get(new(0,0)));Assert.Equal(0,state.Inventory.Count(ItemId.Potion));
        Assert.True(state.Inventory.TryAdd(ItemId.Potion,2));
        Assert.True(service.ChangeHeld(null,new(0,0),ItemId.Potion).Accepted);
        var held=owner.Storage.Get(new(0,0))!;
        Assert.Equal(ItemId.Potion,held.HeldItem);Assert.Equal(1,state.Inventory.Count(ItemId.Potion));
        Assert.Equal(member,held with{HeldItem=null});
        Assert.True(service.ChangeHeld(null,new(0,0),null).Accepted);
        Assert.Equal(member,owner.Storage.Get(new(0,0)));Assert.Equal(2,state.Inventory.Count(ItemId.Potion));
        Assert.Equal(random,state.RandomState);
        Assert.Throws<ArgumentException>(()=>service.ChangeHeld(0,new(0,0),ItemId.Potion));
        Assert.Equal(2,state.Inventory.Count(ItemId.Potion));
    }
    [Fact]
    public void StorageMoveItemsReusesTheNormalBagAndCancelsWithoutConsumingItems()
    {
        var session=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(session);
        var member=Mon(9);session.Party.Add(member);session.Party.SelectActive(0);
        Assert.True(session.GameState.Inventory.TryAdd(ItemId.Potion,1));var random=session.GameState.RandomState;
        var menus=session.Events!.Menus!;Assert.False(menus.Execute("storage-test","StorageMenu"));
        void Press(CampaignMenuCommand command=CampaignMenuCommand.Confirm)=>Assert.True(menus.Handle(menus.Snapshot.Revision,command));
        for(int i=0;i<3;i++)Press(CampaignMenuCommand.Down);Press();
        Assert.Equal("Storage",menus.Page);
        for(int i=0;i<5;i++)Press(CampaignMenuCommand.Down);Press(); // native party button
        Assert.Equal("Party",menus.Snapshot.Storage!.Area);Press();Press();
        Assert.Equal("StorageGiveBag",menus.Page);
        Press(CampaignMenuCommand.Down);Press(); // Cancel row uses the normal BAG back boundary
        Assert.Equal("Storage",menus.Page);Assert.Null(session.Party.Active!.HeldItem);
        Press();Press(); // Give -> Bag, which retains its previous Cancel cursor
        Assert.Equal(1,menus.Snapshot.Selection);Press(CampaignMenuCommand.Up);Press();
        Assert.Equal("Storage",menus.Page);Assert.Equal(ItemId.Potion,session.Party.Active!.HeldItem);
        Assert.Equal(0,session.GameState.Inventory.Count(ItemId.Potion));Press(); // message
        Press();Press(CampaignMenuCommand.Down);Press(); // BAG sends it straight back
        Assert.Null(session.Party.Active.HeldItem);Assert.Equal(1,session.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(member,session.Party.Active);Assert.Equal(random,session.GameState.RandomState);
    }
    [Fact]
    public void NativeMessageReplacesThePcPromptKeptOpenAcrossASpecial()
    {
        var dialogue=new StrictPrinter();dialogue.Show("gText_WhichPCShouldBeAccessed");
        var services=new NativeEventServices(dialogue,new NoopEventHostService());
        var executor=new EventScriptExecutor([new(EventOpCode.Message,"gText_AccessedPlayersPC"),new(EventOpCode.End)]);
        executor.RunUntilSuspendedOrComplete(()=>null,services:services,confirmationProvider:()=>false);
        Assert.Equal(1,dialogue.CloseCount);Assert.Equal("gText_AccessedPlayersPC",dialogue.CurrentMessage);
        Assert.Equal(WorldEventPhase.SuspendedForChoice,executor.Context.Phase);
        Assert.Equal(new[]{"gText_WhichPCShouldBeAccessed","gText_AccessedPlayersPC"},dialogue.History);
    }
    private sealed class StrictPrinter:IDialogueService
    {
        private readonly List<string> _history=[];
        public bool IsOpen {get;private set;}
        public string? CurrentMessage {get;private set;}
        public IReadOnlyList<string> History=>_history;
        public int CloseCount;
        public void Show(string message)
        {if(IsOpen)throw new InvalidOperationException("Printer already open.");IsOpen=true;CurrentMessage=message;_history.Add(message);}
        public void Close(){CloseCount++;IsOpen=false;CurrentMessage=null;}
    }
    [Fact]
    public void BoxSummaryInspectorDoesNotAdvertiseUnacceptedEditsAndShowsRealMoveDetails()
    {
        var session=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(session);
        var member=Mon(30);session.GameState.CampaignServices!.Storage.PlaceFromPc(new(0,0),member);
        var random=session.GameState.RandomState;var menus=session.Events!.Menus!;
        Assert.False(menus.Execute("pc-inspector","StorageMenu"));
        void Press(CampaignMenuCommand command=CampaignMenuCommand.Confirm)=>Assert.True(menus.Handle(menus.Snapshot.Revision,command));
        Press();Press();Press(CampaignMenuCommand.Down);Press();
        Assert.Equal("StorageSummary",menus.Page);Assert.True(menus.Snapshot.Storage!.Summary!.LockedMoves);
        Assert.False(menus.Snapshot.Storage.Summary.CanRename);
        Press(CampaignMenuCommand.Right);Press(CampaignMenuCommand.Right);Press();
        Assert.Equal(0,menus.Snapshot.Storage!.Summary!.SelectedMove);
        Assert.Equal(3,menus.Snapshot.Storage.Summary.Moves[0].Pp);
        Press(CampaignMenuCommand.Down);Assert.Equal(1,menus.Snapshot.Storage.Summary.SelectedMove);
        Press(CampaignMenuCommand.Cancel);Press(CampaignMenuCommand.Cancel);
        Assert.Equal("Storage",menus.Page);Assert.Same(member,session.GameState.CampaignServices.Storage.Get(new(0,0)));
        Assert.Equal(random,session.GameState.RandomState);
        Assert.Equal("Potion is now held.",SourcePcUi.FormatStorageMessage("MSG_ITEM_IS_HELD","Potion"));
        Assert.Equal("Placed item in the BAG.",SourcePcUi.FormatStorageMessage("MSG_PLACED_IN_BAG"));
    }
}

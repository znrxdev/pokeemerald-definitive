using Emerald.Core;
using Xunit;
using static Emerald.Application.CampaignMenuCommand001;

namespace Emerald.Application.Tests;

public sealed class PcHeldTransfers005Tests
{
    private static PartyPokemon Mon(uint id,ItemId? item=null,int move=33) => PartyPokemon.Create(id,
        new(SpeciesId.Mudkip,5,135,NatureId.Hardy,default,default,67),[new(move,3,move==57?(byte)15:(byte)56)],heldItem:item);

    [Fact]
    public void HandWithdrawUsesReservedPokemonAndStoreReusesItsLogicalBoxHole()
    {
        var s=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(s);
        s.Party.Add(Mon(1));
        var afterHole=Mon(3);
        s.Party.SetSlot(3,afterHole);
        var storage=s.GameState.CampaignServices005!.Storage;
        var held=Mon(2,ItemId.Potion);
        storage.PlaceFromPc005(new(0,0),held);
        for(int slot=1;slot<SourceStorageRules067.BoxSize;slot++)
            storage.PlaceFromPc005(new(0,slot),Mon((uint)(10+slot)));
        for(int slot=0;slot<SourceStorageRules067.BoxSize;slot++)
            storage.PlaceFromPc005(new(1,slot),Mon((uint)(100+slot)));
        var before=s.GameState.RandomState;
        var menu=s.Events!.Menus001!;
        Assert.False(menu.Execute("hand-transfer","StorageMenu"));
        void Press(CampaignMenuCommand001 command=Confirm)=>Assert.True(menu.Handle(menu.Snapshot.Revision,command));
        void Tick(int n){for(int i=0;i<n;i++)menu.TickSourceUi005();}
        void ChooseTransfer(){Press();Press(Down);Press(Down);Press();}
        Press();Press();Press();Press(Right);
        var other=storage.Get(new(0,1));
        ChooseTransfer();
        Assert.NotNull(menu.Snapshot.Storage!.Withdrawal);
        Tick(27);
        Assert.Same(held,storage.Get(new(0,0)));
        Tick(29);
        Assert.Same(held,s.Party.Slots[1]);
        Assert.Same(afterHole,s.Party.Slots[2]);
        Assert.Same(other,storage.Get(new(0,1)));
        Assert.Null(storage.Get(new(0,0)));
        Assert.Null(menu.Snapshot.Storage!.Held);
        Assert.Equal(1,menu.Snapshot.Storage.Position);

        // Take the same member from the box again after a normal deposit,
        // then store it while the cursor is in the party. Its origin is
        // counted as free even when every physical slot is occupied.
        s.GameState.CampaignServices005.Deposit(1,new(0,0));
        Press(Left);Press();Press();
        for(int i=0;i<5;i++)Press(Down);
        Press();
        ChooseTransfer();
        Assert.NotNull(menu.Snapshot.Storage!.BoxOptions);
        Press(Right);Press();
        Assert.Equal("The BOX is full.",menu.Snapshot.Storage!.Notice);
        Assert.Same(held,menu.Snapshot.Storage.Held);
        Assert.Same(held,storage.Get(new(0,0)));
        Press();Press(Left);Press(Cancel);
        Assert.Same(held,menu.Snapshot.Storage!.Held);
        ChooseTransfer();
        Press();
        Assert.Same(held,storage.Get(new(0,0)));
        Assert.Null(menu.Snapshot.Storage!.Held);
        Assert.Equal(new uint[]{1,3},s.Party.Slots.OfType<PartyPokemon>().Select(mon=>mon.Personality));
        Assert.Equal(before,s.GameState.RandomState);
    }

    [Fact]
    public void FullPartyRejectsHeldWithdrawalAndHeldReleaseNeverReturnsAnItem()
    {
        var s=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(s);
        for(uint i=1;i<=6;i++)s.Party.Add(Mon(i));
        var storage=s.GameState.CampaignServices005!.Storage;
        var held=Mon(7,ItemId.Potion);
        storage.PlaceFromPc005(new(0,0),held);
        var protectedMember=Mon(8,move:57);
        storage.PlaceFromPc005(new(0,1),protectedMember);
        Assert.True(s.GameState.Inventory.TryAdd(ItemId.Potion,999));
        var rng=s.GameState.RandomState;
        var menu=s.Events!.Menus001!;
        Assert.False(menu.Execute("hand-release","StorageMenu"));
        void Press(CampaignMenuCommand001 command=Confirm)=>Assert.True(menu.Handle(menu.Snapshot.Revision,command));
        void Release(){Press();for(int i=0;i<4;i++)Press(Down);Press();}
        Press();Press();Press();Press(Right);Press();Press(Down);Press(Down);Press();
        Assert.Equal(SourcePcUi005.StorageMessage005("MSG_PARTY_FULL"),menu.Snapshot.Storage!.Notice);
        Assert.Same(held,menu.Snapshot.Storage.Held);
        Assert.Null(menu.Snapshot.Storage.Withdrawal);
        Press();Release();
        Assert.True(menu.Snapshot.Storage!.Release!.FromHand);
        Assert.False(menu.Snapshot.Storage.Release.Yes);
        Press();Assert.Same(held,menu.Snapshot.Storage!.Held);
        Release();Press(Up);Press();
        for(int i=0;i<=SourceStorageReleaseRules005.ShrinkFrames;i++)menu.TickSourceUi005();
        Assert.Null(storage.Get(new(0,0)));
        Assert.Null(menu.Snapshot.Storage!.Held);
        Assert.Same(protectedMember,storage.Get(new(0,1)));
        Press();Press();Press();Press(); // Bye, close, MOVE menu, pick up the Surf user.
        Release();Press(Up);Press();
        for(int i=0;i<=SourceStorageReleaseRules005.ShrinkFrames;i++)menu.TickSourceUi005();
        Assert.Equal("ComeReleased",menu.Snapshot.Storage!.Release!.Phase);
        Assert.Same(protectedMember,menu.Snapshot.Storage.Held);
        Assert.Same(protectedMember,storage.Get(new(0,1)));
        Assert.Equal(999,s.GameState.Inventory.Count(ItemId.Potion));
        Assert.Equal(rng,s.GameState.RandomState);
    }
}

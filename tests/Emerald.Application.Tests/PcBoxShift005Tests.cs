using Emerald.Core;
using Xunit;
using static Emerald.Application.CampaignMenuCommand001;

namespace Emerald.Application.Tests;

public sealed class PcBoxShift005Tests
{
    [Fact]
    public void OccupiedBoxShiftsKeepDisplacedPokemonInHandUntilBPlacesItInAnEmptySlot()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        PartyPokemon Mon(uint id) => PartyPokemon.Create(id,
            new(SpeciesId.Mudkip,5,135,NatureId.Hardy,default,default,67), [new(33,3,56)]);
        var storage = session.GameState.CampaignServices005!.Storage;
        var a = Mon(1); var b = Mon(2); var c = Mon(3);
        storage.PlaceFromPc005(new(0, 0), a);
        storage.PlaceFromPc005(new(0, 1), b);
        storage.PlaceFromPc005(new(0, 2), c);
        var random = session.GameState.RandomState;
        var menu = session.Events!.Menus001!;
        Assert.False(menu.Execute("box-shift-test", "StorageMenu"));
        void Press(CampaignMenuCommand001 key = Confirm) => Assert.True(menu.Handle(menu.Snapshot.Revision, key));
        Press(); Press(); Press();
        Assert.Same(a, menu.Snapshot.Storage!.Held);
        Press(Right); Press(Cancel);
        Assert.Same(a, menu.Snapshot.Storage!.Held);
        Assert.Same(b, storage.Get(new(0, 1)));
        Press();
        Assert.Equal(new[]{"SHIFT","SUMMARY","WITHDRAW","MARK","RELEASE","CANCEL"},menu.Snapshot.Storage!.Actions);
        Press(Down); Press();
        Assert.Equal("StorageSummary",menu.Page);
        var viewed=menu.Snapshot.Storage!.Summary!.Member;
        Assert.Equal(a.Personality,viewed.Personality);
        Assert.Equal(a.Moves.ToArray(),viewed.Moves.ToArray());
        Assert.True(menu.Snapshot.Storage.Summary.LockedMoves);
        Press(Cancel);
        Assert.Same(a,menu.Snapshot.Storage!.Held);
        Assert.Same(b,storage.Get(new(0,1)));
        Press();
        Press();
        Assert.Same(b, menu.Snapshot.Storage!.Held);
        Assert.Same(a, storage.Get(new(0, 1)));
        Press(Right); Press(); Press();
        Assert.Same(c, menu.Snapshot.Storage!.Held);
        Assert.Same(b, storage.Get(new(0, 2)));
        Press(Right); Press(Cancel);
        Assert.Null(menu.Snapshot.Storage!.Held);
        Assert.Null(storage.Get(new(0, 0)));
        Assert.Same(c, storage.Get(new(0, 3)));
        Assert.Equal(3, storage.Count);
        Assert.Equal(random, session.GameState.RandomState);
    }

    [Fact]
    public void NativePcShiftIntoPartyCanDisplaceAHmUserAndHoldItUntilPlacement()
    {
        var session=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        PartyPokemon Mon(uint id,int move)=>PartyPokemon.Create(id,
            new(SpeciesId.Mudkip,5,135,NatureId.Hardy,default,default,67),[new(move,3,15)]);
        var partyMember=Mon(11,57); // Surf is protected by release and catch replacement, not PC SHIFT.
        var boxed=Mon(12,33);
        session.Party.Add(partyMember);
        session.Party.SelectActive(0);
        var storage=session.GameState.CampaignServices005!.Storage;
        storage.PlaceFromPc005(new(0,0),boxed);
        var menu=session.Events!.Menus001!;
        Assert.False(menu.Execute("cross-shift-test","StorageMenu"));
        void Press(CampaignMenuCommand001 key=Confirm)=>Assert.True(menu.Handle(menu.Snapshot.Revision,key));
        Press(); Press(); Press();
        for(int i=0;i<5;i++)Press(Down);
        Press(); Press(Left); Press(); Press();
        Assert.Same(boxed,session.Party.Active);
        Assert.Same(partyMember,menu.Snapshot.Storage!.Held);
        Assert.Equal("A campaign menu owns the controls.",session.SaveBlockedReason);
        // The native party grid first visits its remembered right column.
        Press(Right); Press(Right); Press(Right); Press();
        Assert.Equal(new[]{"PLACE","SUMMARY","WITHDRAW","MARK","RELEASE","CANCEL"},menu.Snapshot.Storage!.Actions);
        Press();
        Assert.Null(menu.Snapshot.Storage!.Held);
        Assert.Null(storage.Get(new(0,0)));
        Assert.Same(partyMember,storage.Get(new(0,1)));
        Assert.Equal(3,storage.Get(new(0,1))!.Moves[0].CurrentPp);
    }
}

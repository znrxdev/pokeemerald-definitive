using Emerald.Core;
using Xunit;
using static Emerald.Application.CampaignMenuCommand001;

namespace Emerald.Application.Tests;

public sealed class PcStorageGroup005Tests
{
    [Fact]
    public void RectangularGroupKeepsHolesAndRejectsCollisionBeforeMovingAcrossBoxes()
    {
        var session=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var storage=session.GameState.CampaignServices005!.Storage;
        PartyPokemon Mon(uint identity) => PartyPokemon.Create(identity,
            new(SpeciesId.Mudkip,5,135,NatureId.Hardy,default,default,67),[new(33,3,56)]);
        var first=Mon(1);var last=Mon(2);var hole=Mon(3);var blocker=Mon(4);
        storage.PlaceFromPc005(new(0,0),first);storage.PlaceFromPc005(new(0,2),last);
        storage.PlaceFromPc005(new(1,3),hole);storage.PlaceFromPc005(new(1,5),blocker);
        var before=storage.Snapshot().Members.ToArray();
        var rng=session.GameState.RandomState;
        var menu=session.Events!.Menus001!;
        Assert.False(menu.Execute("pc-group","StorageMenu"));
        void Press(CampaignMenuCommand001 command)=>Assert.True(menu.Handle(menu.Snapshot.Revision,command));
        void Tick(int count){for(int i=0;i<count;i++)menu.TickSourceUi005();}
        Press(Confirm);Press(Select);Press(Confirm);
        Assert.True(menu.StorageGroupSelecting005);
        Press(Right);Press(Right);
        Assert.Equal(new[]{0,1,2},menu.Snapshot.Storage!.Group!.Highlighted);
        Press(ConfirmReleased);Tick(8);
        Assert.Equal(new[]{0,2},menu.Snapshot.Storage!.Group!.Icons.Select(icon=>icon.Position));
        Assert.Empty(menu.Snapshot.Storage.BoxMembers);
        Assert.Equal(before,storage.Snapshot().Members.ToArray());
        for(int i=0;i<3;i++){Press(Right);Tick(6);}
        Press(Right);Tick(32);
        Assert.Equal(1,storage.CurrentBox);
        Press(Cancel);Press(Confirm);
        Assert.Equal(before,storage.Snapshot().Members.ToArray());
        Assert.Equal(new[]{3,5},menu.Snapshot.Storage!.Group!.Icons.Select(icon=>icon.Position));
        Assert.Equal("A campaign menu owns the controls.",session.SaveBlockedReason);
        Press(Left);Tick(6);Press(Confirm);Tick(8);
        Assert.False(menu.StorageGroupActive005);
        Assert.Same(first,storage.Get(new(1,2)));
        Assert.Same(last,storage.Get(new(1,4)));
        Assert.Same(hole,storage.Get(new(1,3)));
        Assert.Same(blocker,storage.Get(new(1,5)));
        Assert.Null(storage.Get(new(0,0)));Assert.Null(storage.Get(new(0,2)));
        Assert.Equal(rng,session.GameState.RandomState);
        Assert.Equal(4,storage.Count);
    }

    [Fact]
    public void TapSelectsOnePokemonAndGroupCanOverlapItsOwnOldSlots()
    {
        var session=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var storage=session.GameState.CampaignServices005!.Storage;
        PartyPokemon Mon(uint identity) => PartyPokemon.Create(identity,
            new(SpeciesId.Mudkip,5,135,NatureId.Hardy,default,default,67),[new(33,3,56)]);
        var a=Mon(11);var b=Mon(12);
        storage.PlaceFromPc005(new(0,0),a);storage.PlaceFromPc005(new(0,1),b);
        var menu=session.Events!.Menus001!;
        Assert.False(menu.Execute("pc-group-overlap","StorageMenu"));
        void Press(CampaignMenuCommand001 command)=>Assert.True(menu.Handle(menu.Snapshot.Revision,command));
        void Tick(int count){for(int i=0;i<count;i++)menu.TickSourceUi005();}
        Press(Confirm);Press(Select);Press(Confirm);Press(ConfirmReleased);
        Assert.False(menu.StorageGroupActive005);
        Assert.Same(a,menu.Snapshot.Storage!.Held);
        Press(Confirm);
        Assert.Null(menu.Snapshot.Storage!.Held);
        Press(Confirm);Press(Right);Press(ConfirmReleased);Tick(8);
        Press(Right);Tick(6);Press(Confirm);Tick(8);
        Assert.Same(a,storage.Get(new(0,1)));
        Assert.Same(b,storage.Get(new(0,2)));
        Assert.Null(storage.Get(new(0,0)));
    }
}

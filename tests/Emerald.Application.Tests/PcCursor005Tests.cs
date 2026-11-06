using Xunit;
using static Emerald.Application.CampaignMenuCommand001;

namespace Emerald.Application.Tests;

public sealed class PcCursor005Tests
{
    [Fact]
    public void BoxEdgesWrapWithinTheSameRowAndTitleScrollKeepsItsExistingOwner()
    {
        var session=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var menu=session.Events!.Menus001!;
        var rng=session.GameState.RandomState;
        var storage=session.GameState.CampaignServices005!.Storage;
        Assert.False(menu.Execute("native-cursor","StorageMenu"));
        void Press(CampaignMenuCommand001 command=Confirm)=>Assert.True(menu.Handle(menu.Snapshot.Revision,command));
        void At(string area,int slot){Assert.Equal(area,menu.Snapshot.Storage!.Area);Assert.Equal(slot,menu.Snapshot.Storage.Position);}
        Press();Press(Left);At("Box",5);
        Assert.Equal(0,storage.CurrentBox);
        Press(Right);At("Box",0);
        for(int i=0;i<5;i++)Press(Down);
        At("Buttons",0);Press(Up);At("Box",24);
        Press(Down);Press(Right);Press(Up);At("Box",29);
        Press(Down);Press(Down);At("Title",0);
        Press(Down);At("Box",2);
        Press(Up);At("Title",0);Press(Down);At("Box",2);
        Press(Start);At("Title",0);Press(Left);
        Assert.NotNull(menu.Snapshot.Storage!.BoxScroll);
        Assert.Equal(0,storage.CurrentBox);
        for(int tick=0;tick<32;tick++)menu.TickSourceUi005();
        Assert.Equal(13,storage.CurrentBox);
        Assert.Equal(rng,session.GameState.RandomState);
    }

    [Fact]
    public void PartyUsesSevenLocationsAndRemembersItsRightColumn()
    {
        var session=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(session);
        var menu=session.Events!.Menus001!;
        Assert.False(menu.Execute("native-party-cursor","StorageMenu"));
        void Press(CampaignMenuCommand001 command=Confirm)=>Assert.True(menu.Handle(menu.Snapshot.Revision,command));
        Press();for(int i=0;i<5;i++)Press(Down);Press();
        Press(Right);Assert.Equal("Party",menu.Snapshot.Storage!.Area);Assert.Equal(1,menu.Snapshot.Storage.Position);
        Press(Down);Press(Down);Press(Left);Assert.Equal(0,menu.Snapshot.Storage.Position);
        Press(Right);Assert.Equal(3,menu.Snapshot.Storage.Position);
        Press(Up);Press(Up);Press(Up);Press(Up);
        Assert.Equal(6,menu.Snapshot.Storage.Position);
        Assert.Null(menu.Snapshot.Storage.Selected);
        Press();Assert.Equal("Box",menu.Snapshot.Storage.Area);Assert.False(menu.Snapshot.Storage.PartyVisible);
        for(int i=0;i<5;i++)Press(Down);Press();Press(Up);Press(Down);
        Assert.Equal(0,menu.Snapshot.Storage.Position);
        Press(Right);Press(Right);Assert.Equal("Box",menu.Snapshot.Storage.Area);
    }

    [Theory]
    [InlineData("Box",0,"Box",1,false,3,112,32,false)]
    [InlineData("Box",0,"Box",5,false,6,64,32,false)]
    [InlineData("Box",0,"Box",5,false,7,250,32,false)]
    [InlineData("Box",5,"Box",0,false,6,256,32,false)]
    [InlineData("Box",5,"Box",0,false,7,70,32,false)]
    [InlineData("Box",24,"Buttons",0,false,6,109,167,true)]
    [InlineData("Box",24,"Buttons",0,false,8,113,-12,true)]
    [InlineData("Buttons",0,"Box",24,false,6,110,167,false)]
    [InlineData("Title",0,"Buttons",0,false,3,141,12,true)]
    [InlineData("Box",24,"Buttons",0,true,12,120,8,true)]
    public void Q8CursorVectorsUseSourceTruncationWrappingAndMidpointFlip(
        string fromArea,int from,string toArea,int to,bool holding,int tick,int x,int y,bool flipped)
    {
        Assert.Equal(new PcCursorPoint005(x,y,flipped),SourcePcVisualRules005.CursorFrame(fromArea,from,toArea,to,holding,tick));
    }

    [Fact]
    public void ShowingPartyWithAHeldBoxMemberUsesTheFirstEmptyNativePartyPosition()
    {
        var session=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(session);
        Emerald.Core.PartyPokemon Mon(uint id)=>Emerald.Core.PartyPokemon.Create(id,
            new(Emerald.Core.SpeciesId.Mudkip,5,135,Emerald.Core.NatureId.Hardy,default,default,67),[new(33,3,56)]);
        session.Party.Add(Mon(1));session.Party.SetSlot(3,Mon(2));
        var held=Mon(3);var storage=session.GameState.CampaignServices005!.Storage;
        storage.PlaceFromPc005(new(0,0),held);
        var random=session.GameState.RandomState;
        var menu=session.Events!.Menus001!;
        Assert.False(menu.Execute("native-held-party-cursor","StorageMenu"));
        void Press(CampaignMenuCommand001 command=Confirm)=>Assert.True(menu.Handle(menu.Snapshot.Revision,command));
        Press();Press();Press();for(int i=0;i<5;i++)Press(Down);Press();
        Assert.Equal("Party",menu.Snapshot.Storage!.Area);Assert.Equal(1,menu.Snapshot.Storage.Position);
        Assert.Same(held,menu.Snapshot.Storage.Held);Assert.Same(held,storage.Get(new(0,0)));
        Assert.Null(session.Party.Slots[1]);Assert.NotNull(session.Party.Slots[3]);
        Assert.Equal(random,session.GameState.RandomState);
    }
}

using Emerald.Core;
using Xunit;
using static Emerald.Application.CampaignMenuCommand001;

namespace Emerald.Application.Tests;

public sealed class PcPresentation005Tests
{
    [Fact]
    public void ComputerWindowRegistersFollowTheSourceHorizontalAndVerticalPhases()
    {
        Assert.Equal(new(120,80,120,81,false),SourcePcVisualRules005.ScreenWindow(true,0));
        Assert.Equal(new(100,80,140,81,true),SourcePcVisualRules005.ScreenWindow(true,2));
        Assert.Equal(new(0,80,240,81,false),SourcePcVisualRules005.ScreenWindow(true,7));
        Assert.Equal(new(0,60,240,101,false),SourcePcVisualRules005.ScreenWindow(true,8));
        Assert.Equal(new(0,0,240,160,false),SourcePcVisualRules005.ScreenWindow(true,12));
        Assert.Equal(new(0,0,240,160,false),SourcePcVisualRules005.ScreenWindow(false,0));
        Assert.Equal(new(0,80,240,81,true),SourcePcVisualRules005.ScreenWindow(false,5));
        Assert.Equal(new(20,80,220,81,true),SourcePcVisualRules005.ScreenWindow(false,6));
        Assert.Equal(new(120,80,120,81,false),SourcePcVisualRules005.ScreenWindow(false,12));
        Assert.Equal(Enumerable.Range(1,11).Reverse(),Enumerable.Range(0,11).Select(SourcePcVisualRules005.PortraitMosaicSize));
    }

    [Fact]
    public void BAndCloseButtonUseTheirDifferentSourceQuestionsAndPreserveTheParty()
    {
        var session=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var member=PartyPokemon.Create(7,new(SpeciesId.Mudkip,5,135,NatureId.Hardy,default,default,67),[new(33,3,56)]);
        session.Party.Add(member);
        var owner=session.GameState.CampaignServices005!;
        var menu=session.Events!.Menus001!;
        var random=session.GameState.RandomState;
        Assert.False(menu.Execute("pc-visual-test","StorageMenu"));
        void Press(CampaignMenuCommand001 command=Confirm)=>Assert.True(menu.Handle(menu.Snapshot.Revision,command));
        Press(); Press(Cancel);
        Assert.Equal(new(true,true),menu.Snapshot.Storage!.ExitPrompt);
        Press(); Assert.Null(menu.Snapshot.Storage!.ExitPrompt);
        Assert.Equal("Storage",menu.Page);
        Press(Cancel); Press(Down); Press();
        Assert.Equal("StorageMenu",menu.Page);
        Press();
        for(int i=0;i<5;i++)Press(Down);
        Press(Right); Press();
        Assert.Equal(new(false,true),menu.Snapshot.Storage!.ExitPrompt);
        Press(Cancel); Assert.Null(menu.Snapshot.Storage!.ExitPrompt);
        Press(); Press(Down); Press();
        Assert.Equal("Storage",menu.Page);
        Press(); Press();
        Assert.Equal("StorageMenu",menu.Page);
        Assert.Same(owner,session.GameState.CampaignServices005);
        Assert.Same(member,session.Party.Active);
        Assert.Equal(random,session.GameState.RandomState);
    }

    [Fact]
    public void CloseButtonWhileHoldingAPokemonReturnsTheOriginalNoticeWithoutDroppingIt()
    {
        var session=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var member=PartyPokemon.Create(8,new(SpeciesId.Mudkip,5,135,NatureId.Hardy,default,default,67),[new(33,3,56)]);
        var storage=session.GameState.CampaignServices005!.Storage;
        storage.PlaceFromPc005(new(0,0),member);
        var menu=session.Events!.Menus001!;
        Assert.False(menu.Execute("pc-holding-close","StorageMenu"));
        void Press(CampaignMenuCommand001 command=Confirm)=>Assert.True(menu.Handle(menu.Snapshot.Revision,command));
        Press();Press();Press();
        Assert.Same(member,menu.Snapshot.Storage!.Held);
        for(int i=0;i<5;i++)Press(Down);
        Press(Right);Press();
        Assert.Equal(SourcePcUi005.StorageMessage005("MSG_HOLDING_POKE"),menu.Snapshot.Storage!.Notice);
        Assert.Null(menu.Snapshot.Storage.ExitPrompt);
        Assert.Same(member,menu.Snapshot.Storage.Held);
        Assert.Same(member,storage.Get(new(0,0)));
    }
}

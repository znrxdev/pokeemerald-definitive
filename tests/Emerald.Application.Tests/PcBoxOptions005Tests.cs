using Emerald.Core;
using Xunit;
using static Emerald.Application.CampaignMenuCommand001;

namespace Emerald.Application.Tests;

public sealed class PcBoxOptions005Tests
{
    [Fact]
    public void BoxOptionsCommitOnlyTheirChosenChangesAndPersistV3()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var menu = session.Events!.Menus001!;
        var owner = session.GameState.CampaignServices005!;
        var random = session.GameState.RandomState;
        Assert.False(menu.Execute("box-options-test", "StorageMenu"));
        void Press(CampaignMenuCommand001 key = Confirm) => Assert.True(menu.Handle(menu.Snapshot.Revision, key));
        StorageBoxOptions005 Dialog() => menu.Snapshot.Storage!.BoxOptions!;

        Press(); Press(Up); Press();
        Assert.Equal(new[] { "JUMP", "WALLPAPER", "NAME", "CANCEL" }, Dialog().Entries);
        Press(); Press(Left);
        Assert.Equal(new StorageBoxChooser005(13, "BOX14", 0), Dialog().Chooser);
        Assert.Equal(0, owner.Storage.CurrentBox);
        Press(Cancel); Press(); Press(); Press(Right); Press();
        Assert.Equal(0, owner.Storage.CurrentBox);
        Press(Cancel); // The source task owns input until the box scroll is finished.
        for (int frame = 1; frame < 32; frame++)
        {
            menu.TickSourceUi005();
            Assert.Equal(-6*frame, menu.Snapshot.Storage!.BoxScroll!.Offset);
            Assert.Equal(0, owner.Storage.CurrentBox);
        }
        menu.TickSourceUi005();
        Assert.Equal(1, owner.Storage.CurrentBox);

        Press(); Press(Down); Press();
        Assert.Equal(new[] { "SCENERY 1", "SCENERY 2", "SCENERY 3", "ETCETERA" }, Dialog().Entries);
        Press(Down); Press();
        Assert.Equal(new[] { "CRAG", "VOLCANO", "SNOW", "CAVE" }, Dialog().Entries);
        Press(Cancel); Assert.Equal(1, owner.Wallpapers[1]);
        Press(Down); Press(); Press();
        Assert.Equal(4, owner.Wallpapers[1]);
        for (int frame = 0; frame < 66; frame++) menu.TickSourceUi005();

        Press(); Press(Down); Press(Down); Press();
        Assert.True(menu.Snapshot.Nickname!.BoxName);
        var abandoned = menu.BoxNameEditor005!;
        Assert.True(abandoned.Type('X')); abandoned.Abandon();
        Assert.True(menu.SubmitBoxName005(menu.Snapshot.Revision));
        Assert.Equal("BOX2", owner.BoxNames[1]);
        Press(); Press(Down); Press(Down); Press();
        var editor = menu.BoxNameEditor005!;
        foreach (char key in "HOENN123") Assert.True(editor.Type(key));
        Assert.False(editor.Type('4')); editor.Submit();
        Assert.True(menu.SubmitBoxName005(menu.Snapshot.Revision));
        Assert.Equal("HOENN123", owner.BoxNames[1]);
        Assert.Equal("BOX1", owner.BoxNames[0]);
        Assert.Equal(0, owner.Wallpapers[0]);
        Assert.Equal(random, session.GameState.RandomState);
        Press(Cancel); Press(Cancel); Press(Cancel);
        Assert.True(menu.Execute("box-options-test", "StorageMenu"));

        var store = new GameSaveStore(Path.Combine(Path.GetTempPath(), "BoxOptions005", Guid.NewGuid().ToString("N")));
        var save = store.Save("test.json", session);
        Assert.True(save.Success, save.Reason);
        var load = store.Load("test.json", session);
        Assert.True(load.Success, load.Reason);
        var restored = load.Candidate!.GameState.CampaignServices005!;
        Assert.Equal(1, restored.Storage.CurrentBox);
        Assert.Equal("HOENN123", restored.BoxNames[1]);
        Assert.Equal(4, restored.Wallpapers[1]);
        Assert.Equal(random, load.Candidate.GameState.RandomState);
    }

    [Fact]
    public void DepositChooserCommitsTheSelectedBoxAndLeavesDisplayedBoxAndPpAlone()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        PartyPokemon Mon(uint id) => PartyPokemon.Create(id,
            new(SpeciesId.Mudkip,5,135,NatureId.Hardy,default,default,67), [new(33,3,56)]);
        var target = Mon(1);
        var reserve = Mon(2);
        session.Party.Add(target); session.Party.Add(reserve); session.Party.SelectActive(0);
        var owner = session.GameState.CampaignServices005!;
        owner.Storage.SelectBox(4);
        var menu = session.Events!.Menus001!;
        Assert.False(menu.Execute("deposit-box-test", "StorageMenu"));
        void Press(CampaignMenuCommand001 key = Confirm) => Assert.True(menu.Handle(menu.Snapshot.Revision, key));
        Press(Down); Press(); Press(); Press();
        Assert.Equal("Deposit in which BOX?", menu.Snapshot.Storage!.BoxOptions!.Message);
        Press(Right); Press(Cancel);
        Assert.Same(target, session.Party.Active);
        Press(); Press(); Press(Left);
        Assert.Equal(13, menu.Snapshot.Storage!.BoxOptions!.Chooser!.Index);
        Press();
        Assert.Same(target, owner.Storage.Get(new(13, 0)));
        Assert.Same(reserve, session.Party.Active);
        Assert.Equal(4, owner.Storage.CurrentBox);
        Assert.Equal(3, target.Moves[0].CurrentPp);
    }
}

using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OpeningOwnerReview008Tests
{
    [Fact]
    public void Route101LedgeCommitsOneTwoTileStepAndOnlyInSourceDirection()
    {
        var content = LegalNewGameTests.Content();
        const string map = "MAP_ROUTE101";
        var session = new TraversalSession(content.Maps,map,10,12,Facing.Down,eventContent:content.Events);
        Assert.Equal(0x3B,session.EffectiveCell(10,13)!.Behavior);
        Assert.True(session.TryCommand(Facing.Down));
        Assert.Equal("LedgeJump",session.Snapshot.Phase);
        Assert.Equal((10,12),(session.Snapshot.From.X,session.Snapshot.From.Y));
        Assert.Equal((10,14),(session.Snapshot.To.X,session.Snapshot.To.Y));
        Assert.Equal(32,session.Snapshot.DurationTicks);
        for (int i=0;i<31;i++) session.Tick(null);
        Assert.Equal(0,session.Snapshot.CompletedSteps);
        session.Tick(null);
        Assert.Equal(1,session.Snapshot.CompletedSteps);
        Assert.Equal("Idle",session.Snapshot.Phase);
        Assert.Single(session.Events!.Sounds!.Requests,cue=>cue.Identity=="SE_LEDGE");
        for (int i=0;i<8;i++) session.Tick(Facing.Up);
        Assert.Equal(14,session.Snapshot.Y);
        Assert.Equal(1,session.Snapshot.CompletedSteps);
    }

    [Fact]
    public void SaveReviewRejectsAChangedSlotAndRetainsBothAdventures()
    {
        var a=LegalNewGameTests.New(seed:1);
        var b=LegalNewGameTests.New(seed:2);
        LegalNewGameTests.SettleTruck(a);
        LegalNewGameTests.SettleTruck(b);
        string folder=Path.Combine(Path.GetTempPath(),"OpeningSaveMenu008",Guid.NewGuid().ToString("N"));
        var store=new GameSaveStore(folder);
        const string slot="campaign.json";
        var empty=store.ReviewSlot008(slot,a);
        Assert.Null(empty.Sha256);
        Assert.True(store.Save(slot,a,empty).Success);
        var before=store.ReviewSlot008(slot,a);
        Assert.False(before.DifferentAdventure);
        Assert.True(store.ReviewSlot008(slot,b).DifferentAdventure);
        byte[] first=File.ReadAllBytes(Path.Combine(folder,slot));
        var other=store.Save(slot,b);
        Assert.True(other.Success);
        Assert.Equal(first,File.ReadAllBytes(other.PreviousFile!));
        byte[] current=File.ReadAllBytes(Path.Combine(folder,slot));
        Assert.False(store.Save(slot,a,before).Success);
        Assert.Equal(current,File.ReadAllBytes(Path.Combine(folder,slot)));
        Assert.Single(Directory.GetFiles(folder,slot+".previous-*"));
        Assert.Equal(b.GameState.PlayerIdentity,store.Load(slot,a).Candidate!.GameState.PlayerIdentity);
    }
}

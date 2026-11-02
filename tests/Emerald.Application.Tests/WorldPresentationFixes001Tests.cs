using Emerald.Application;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class WorldPresentationFixes001Tests
{
    [Theory]
    [InlineData(Facing.Down,3,0,4,false)]
    [InlineData(Facing.Up,5,1,6,false)]
    [InlineData(Facing.Left,7,2,8,false)]
    [InlineData(Facing.Right,7,2,8,true)]
    public void TwoUninterruptedStepsUseBothSourceStrides(Facing facing,int left,int idle,int right,bool flip)
    {
        string direction=facing switch{Facing.Down=>"SOUTH",Facing.Up=>"NORTH",Facing.Left=>"WEST",_=>"EAST"};
        var frames=new[]{new SourceActorFrame(left,8,flip),new(idle,8,flip),new(right,8,flip),new(idle,8,flip)};
        var actor=new SourceActorDefinition("SOURCE_VECTOR",16,32,9,"",new(){{"ANIM_STD_GO_"+direction,frames}},false,new('a',64));
        var clock=new SourceActorAnimationClock();var actual=new List<int>();
        for(int t=0;t<32;t++)
        {
            bool boundary=t==15||t==31;
            int elapsed=clock.Sample(t,facing,!boundary,boundary);
            var pose=SourceActorCatalog.Pose(actor,facing,true,elapsed);actual.Add(pose.Frame);Assert.Equal(flip,pose.FlipH);
            // Rendering several times inside the tick must not advance frames.
            Assert.Equal(elapsed,clock.Sample(t,facing,!boundary,boundary));
        }
        Assert.Equal(Enumerable.Repeat(left,8).Concat(Enumerable.Repeat(idle,8)).Concat(Enumerable.Repeat(right,8)).Concat(Enumerable.Repeat(idle,8)),actual);
    }
    [Fact]
    public void ReleaseAndDirectionChangeResetWalkingButRenderRateDoesNot()
    {
        var clock=new SourceActorAnimationClock();clock.Sample(1,Facing.Down,true);
        Assert.Equal(17,clock.Sample(18,Facing.Down,true));
        Assert.Equal(0,clock.Sample(19,Facing.Down,false));Assert.Equal(0,clock.Sample(20,Facing.Down,true));
        Assert.Equal(0,clock.Sample(21,Facing.Up,true));Assert.Equal(8,clock.Sample(29,Facing.Up,true));
        Assert.Equal(0,clock.Sample(0,Facing.Up,true));
    }
    [Fact]
    public void GrayscaleClockIndicesFollowIndependentGbagfxInversionVector()
    {
        // Independent8x8gray4 PNG: luminance0..15 repeated. Source gbagfx
        // inversion produces native palette indices15..0. Defaults stay strict.
        var png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAgAAAAIBAAAAAAklAxWAAAAFUlEQVR4nGNgVHZNZ+hcffY9A14WABGnDwHzrXs/AAAAAElFTkSuQmCC");
        Assert.Throws<InvalidDataException>(()=>PngCodec.ReadIndexed(png));
        var image=PngCodec.ReadIndexed(png,allowInvertedGrayscale4Bpp:true);
        Assert.Equal(8,image.Width);Assert.Equal(8,image.Height);
        Assert.Equal(new byte[]{15,14,13,12,11,10,9,8,7,6,5,4,3,2,1,0},image.Indices.Take(16));
        png[^5]^=1;Assert.Throws<InvalidDataException>(()=>PngCodec.ReadIndexed(png,allowInvertedGrayscale4Bpp:true));
    }
    private static TraversalSession Session(string map,ushort x,ushort y,Facing facing)
    {
        var c=LegalNewGameTests.Content();
        return new(c.Maps,map,x,y,facing,diagnosticVariables:new Dictionary<string,int>{{"VAR_LITTLEROOT_INTRO_STATE",6},{"VAR_BIRCH_LAB_STATE",3},{"VAR_ROUTE101_STATE",3}},eventContent:c.Events,
            warpResources:_=>WarpResourceStatus.Available,gameState:ApplicationGameState.Empty(1),mapScripts:c.Scripts,doors:c.Doors);
    }
    [Fact]
    public void HeldDirectionContinuesAcrossAuthenticEdgeCallbacksWithoutRelease()
    {
        var s=Session("MAP_LITTLEROOT_TOWN",11,0,Facing.Up);
        for(int i=0;i<12;i++)s.Tick(null);
        var before=s.GameState.RandomState;
        for(int i=0;i<48;i++)s.Tick(Facing.Up);
        Assert.Equal("MAP_ROUTE101",s.Snapshot.Map);
        Assert.True(s.Snapshot.Y<19,"Held-direction state: "+System.Text.Json.JsonSerializer.Serialize(new{s.Snapshot,Events=s.Events!.Snapshot,s.Events.RequiresNeutralInput,s.Lifecycle}));
        Assert.True(s.Signals.Count(e=>e.Kind=="StepStarted")>=2);
        Assert.False(s.Events!.RequiresNeutralInput);Assert.Equal(before,s.GameState.RandomState);
    }
    [Fact]
    public void AuthenticPreStarterRescueStillTakesControlAfterTheConnection()
    {
        var c=LegalNewGameTests.Content();
        var s=new TraversalSession(c.Maps,"MAP_LITTLEROOT_TOWN",11,0,Facing.Up,
            diagnosticVariables:new Dictionary<string,int>{{"VAR_LITTLEROOT_INTRO_STATE",6}},eventContent:c.Events,
            warpResources:_=>WarpResourceStatus.Available,gameState:ApplicationGameState.Empty(1),mapScripts:c.Scripts,doors:c.Doors);
        for(int i=0;i<12;i++)s.Tick(null);
        for(int i=0;i<48;i++)s.Tick(Facing.Up);
        Assert.Equal("Route101_EventScript_StartBirchRescue",s.Events!.Snapshot.EventId);
        Assert.True(s.Events.IsActive);Assert.True(s.Events.RequiresNeutralInput);
        Assert.Equal(19,s.Snapshot.Y);Assert.False(s.TryCommand(Facing.Up));
    }

    [Fact]
    public void RoutineEntranceUsesAllExistingSourceDoorFramesBeforeMapCommit()
    {
        var s=Session("MAP_LITTLEROOT_TOWN",7,17,Facing.Up);
        for(int i=0;i<12;i++)s.Tick(null);
        var before=s.GameState.RandomState;var frames=new HashSet<int>();bool opening=false;
        for(int i=0;i<90;i++)
        {
            s.Tick(Facing.Up);
            if(s.WarpSnapshot.Phase=="OpeningDoor")
            {
                opening=true;Assert.Equal("MAP_LITTLEROOT_TOWN",s.Snapshot.Map);Assert.NotNull(s.SaveBlockedReason);
            }
            foreach(var pose in s.Events!.Doors!.Poses)frames.Add(pose.FrameOffset);
            if(s.Snapshot.Map!="MAP_LITTLEROOT_TOWN"&&s.WarpSnapshot.Phase=="Idle")break;
        }
        Assert.True(opening);Assert.Equal(new[]{-1,0,256,512},frames.Order());
        Assert.Equal("MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB",s.Snapshot.Map);
        Assert.Empty(s.Events!.Doors!.Poses);Assert.Equal(before,s.GameState.RandomState);
    }
    [Fact]
    public void RoutineExitClosesDoorAndRetainsWarpNeutralProtection()
    {
        var s=Session("MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB",6,11,Facing.Down);
        for(int i=0;i<12;i++)s.Tick(null);
        var frames=new HashSet<int>();bool closing=false;
        for(int i=0;i<100;i++)
        {
            s.Tick(Facing.Down);closing|=s.WarpSnapshot.Phase=="ClosingDoor";
            foreach(var pose in s.Events!.Doors!.Poses)frames.Add(pose.FrameOffset);
            if(s.Snapshot.Map=="MAP_LITTLEROOT_TOWN"&&s.WarpSnapshot.Phase=="Idle")break;
        }
        Assert.True(closing);Assert.Contains(512,frames);Assert.Contains(256,frames);Assert.Contains(0,frames);
        Assert.True(s.WarpSnapshot.RequiresNeutralInput);Assert.Empty(s.Events!.Doors!.Poses);
        Assert.False(s.TryCommand(Facing.Up));s.Tick(null);Assert.False(s.WarpSnapshot.RequiresNeutralInput);
    }
}

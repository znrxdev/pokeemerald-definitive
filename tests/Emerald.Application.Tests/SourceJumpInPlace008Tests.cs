using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceJumpInPlace008Tests
{
    [Theory]
    [InlineData("down",Facing.Down)][InlineData("up",Facing.Up)]
    [InlineData("left",Facing.Left)][InlineData("right",Facing.Right)]
    public void SourceHighArcUsesSixteenTicksWithoutDisplacingTheActor(string suffix,Facing direction)
    {
        var world=new WorldState("MAP_OLDALE_TOWN",10,10,Facing.Down,LegalNewGameTests.Content().Maps);
        var scheduler=new NativeMovementScheduler(world);
        var jump=NativeSourceMovementCompiler.DecodeTimed("jump_in_place_"+suffix);
        Assert.Equal(SourceMovementKind.JumpInPlace,jump.Kind);Assert.Equal(16,jump.DurationTicks);
        var request=scheduler.ApplyScriptedProgram("source","PLAYER",new("SOURCE_HIGH_ARC","static-source",new('0',64),[jump]));
        int[] expected=[-4,-6,-8,-10,-11,-12,-12,-12,-11,-10,-9,-8,-6,-4,0,0];
        var start=world.Position;
        for(int tick=1;tick<=16;tick++)
        {
            scheduler.AdvanceClock("source",tick);
            var pose=Assert.Single(scheduler.Poses);
            Assert.Equal(start,pose.From);Assert.Equal(start,pose.To);Assert.Equal(start,world.Position);
            Assert.Equal(expected[tick-1],pose.OffsetY);Assert.Equal(direction,pose.Facing);
            Assert.Equal(tick==16,scheduler.IsComplete("source",request.Token));
            // A second observer/render cannot spend another movement tick.
            scheduler.AdvanceClock("source",tick);Assert.Equal(pose,Assert.Single(scheduler.Poses));
        }
        Assert.Equal(0,world.WarpCount);
    }

    [Fact]
    public void LandingSuppressionPersistsAcrossHeldProgramsAndCanBeEnabledAgain()
    {
        var world=new WorldState("MAP_OLDALE_TOWN",10,10,Facing.Down,LegalNewGameTests.Content().Maps);
        var scheduler=new NativeMovementScheduler(world);
        void Apply(string execution,params string[] commands)
        {
            var instructions=commands.Select(NativeSourceMovementCompiler.DecodeTimed).ToArray();
            scheduler.ApplyScriptedProgram(execution,"PLAYER",new("SOURCE_LANDING","static-source",new('0',64),instructions));
        }
        Apply("first","disable_jump_landing_ground_effect","jump_in_place_right");
        for(int tick=1;tick<=17;tick++)scheduler.AdvanceClock("first",tick);
        Assert.True(Assert.Single(scheduler.Poses).LandingEffectDisabled008);
        scheduler.FinishExecution("first");
        Apply("second","jump_in_place_up");
        for(int tick=18;tick<=33;tick++)scheduler.AdvanceClock("second",tick);
        Assert.True(Assert.Single(scheduler.Poses).LandingEffectDisabled008);
        scheduler.FinishExecution("second");
        Apply("third","enable_jump_landing_ground_effect","jump_in_place_left");
        for(int tick=34;tick<=50;tick++)scheduler.AdvanceClock("third",tick);
        Assert.False(Assert.Single(scheduler.Poses).LandingEffectDisabled008);
    }
}

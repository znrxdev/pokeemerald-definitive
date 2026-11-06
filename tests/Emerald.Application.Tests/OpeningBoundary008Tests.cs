using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OpeningBoundary008Tests
{
    [Theory]
    [InlineData(PlayerAvatar.Brendan,10)][InlineData(PlayerAvatar.Brendan,11)]
    [InlineData(PlayerAvatar.May,10)][InlineData(PlayerAvatar.May,11)]
    public void LegalOpeningWithoutAPokemonRunsTheOriginalGuardAndReturnsPlayerOneTile(PlayerAvatar avatar,int x)
    {
        var s=OpeningAcceptance001Tests.New(avatar);var opening=new StoryReplay066(avatar);
        for(int tick=0;tick<24000;tick++)
        {
            if(s.Snapshot.Map=="MAP_LITTLEROOT_TOWN"&&s.WorldSnapshot.Vars.GetValueOrDefault("VAR_LITTLEROOT_INTRO_STATE")==7&&s.SaveBlockedReason is null)break;
            Apply(s,opening.Decide(s));
        }
        Assert.Equal("MAP_LITTLEROOT_TOWN",s.Snapshot.Map);
        Assert.Equal(7,s.WorldSnapshot.Vars["VAR_LITTLEROOT_INTRO_STATE"]);
        Assert.Equal(0,s.WorldSnapshot.Vars.GetValueOrDefault("VAR_LITTLEROOT_TOWN_STATE"));
        Assert.Empty(s.Party.Slots.OfType<Emerald.Core.PartyPokemon>());
        var random=s.GameState.RandomState;var identity=s.GameState.PlayerIdentity;
        bool seen=false,jumped=false,approached=false;string expected=x==10?"LittlerootTown_EventScript_NeedPokemonTriggerLeft":"LittlerootTown_EventScript_NeedPokemonTriggerRight";
        for(int tick=0;tick<5000;tick++)
        {
            if(s.Events!.Snapshot.EventId==expected&&s.Events.IsActive)seen=true;
            jumped|=s.Events.MovementPoses.Any(pose=>pose.Command=="jump_in_place_right"&&pose.OffsetY<0&&pose.From==pose.To&&pose.LandingEffectDisabled008);
            if(seen&&!s.Events.IsActive&&!s.Events.RequiresNeutralInput&&s.SaveBlockedReason is null)break;
            if(s.Events.Snapshot.Dialogue is not null)Apply(s,new(Confirm:true));
            else if(s.Events.IsActive||s.Events.RequiresNeutralInput||s.Snapshot.Phase!="Idle"||s.WarpSnapshot.InputLocked||s.Lifecycle?.InputLocked==true)s.Tick(null);
            else
            {
                if(s.Snapshot.X==x&&s.Snapshot.Y==3)approached=true;
                s.Tick(approached?Facing.Up:StoryReplay066.Toward(s,x,3));
            }
            Assert.False(s.Events.Snapshot.LastResult.StartsWith("EventFailed"),s.Events.Snapshot.LastResult);
        }
        Assert.True(seen,expected+" not observed; "+s.Events!.Snapshot.EventId);Assert.True(jumped);Assert.False(s.Events!.IsActive);
        Assert.Equal((x,2),((int)s.Snapshot.X,(int)s.Snapshot.Y));
        Assert.Equal(Facing.Up,s.Snapshot.Facing); // source lock_facing_direction while pushed down
        Assert.Equal(random,s.GameState.RandomState);Assert.Equal(identity,s.GameState.PlayerIdentity);
        Assert.Empty(s.Party.Slots.OfType<Emerald.Core.PartyPokemon>());
        Assert.Equal("MAP_LITTLEROOT_TOWN",s.Snapshot.Map);
        Assert.DoesNotContain("FLAG_RESCUED_BIRCH",s.WorldSnapshot.Flags);
    }

    private static void Apply(TraversalSession s,StoryReplayDecision decision)
    {
        var e=s.Events!;
        if(decision.Confirm&&e.Clock.Snapshot is not null)e.Clock.Confirm();
        else if(decision.Confirm||decision.Interact)Assert.True(EventProductCommands.Activate(s).Accepted);
        s.Tick(decision.Direction);
        Assert.False(e.Snapshot.LastResult.StartsWith("EventFailed"),e.Snapshot.LastResult);
    }
}

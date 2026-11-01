using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class CancelerOrder067Tests
{
    private static BattleState Duel(PrimaryStatusCondition status,byte sleep=0)
    {
        PersistentPokemon Mon(byte level)=>new(SpeciesId.Mudkip,level,ExperienceTables.MediumSlow(level),NatureId.Hardy,IndividualValues.Max,new(),0);
        var b=new BattleState(Mon(50),Mon(10),[MoveId.Tackle],[MoveId.Growl],deferVictoryRewards:true);
        b.PlayerStatus.Restore(new(status,0,sleep));b.PlayerVolatile.TryApplyFlinch(false);return b;
    }
    [Theory]
    [InlineData(3,false,2)] [InlineData(1,true,0)]
    public void SleepAdvancesOrRecoversBeforeFlinch(byte sleep,bool flinched,int remaining)
    {
        var b=Duel(PrimaryStatusCondition.Sleep,sleep);var rng=new Sfc32Random(67);
        var result=b.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Growl);
        Assert.False(result.Player.Executed);Assert.Equal(flinched,result.Player.PreventedByFlinch);
        Assert.Equal(remaining,b.PlayerStatus.SleepTurns);Assert.Equal(35,b.PlayerPp[MoveId.Tackle]);
        Assert.Equal(flinched?PrimaryStatusCondition.None:PrimaryStatusCondition.Sleep,b.PlayerPersistentStatus.Condition);
    }
    [Fact]
    public void FreezeRollOccursBeforeFlinchForBothThawAndNoThaw()
    {
        bool sawThaw=false,sawFrozen=false;
        for(uint seed=0;seed<30;seed++)
        {
            var b=Duel(PrimaryStatusCondition.Freeze);var rng=new Sfc32Random(seed);var expected=rng;
            expected.Next16();expected.Next16();expected.Next16();bool thaw=((100u*expected.Next16())>>16)>=80;expected.Next16();
            var result=b.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Growl);
            Assert.False(result.Player.Executed);Assert.Equal(thaw,result.Player.PreventedByFlinch);
            Assert.Equal(expected.Capture(),rng.Capture());Assert.Equal(1,b.PlayerStatus.FreezeChecks);
            Assert.Equal(thaw?PrimaryStatusCondition.None:PrimaryStatusCondition.Freeze,b.PlayerPersistentStatus.Condition);
            Assert.Equal(35,b.PlayerPp[MoveId.Tackle]);sawThaw|=thaw;sawFrozen|=!thaw;
        }
        Assert.True(sawThaw&&sawFrozen);
    }
    [Fact]
    public void FlinchPreventsParalysisDrawAndPpDeduction()
    {
        var b=Duel(PrimaryStatusCondition.Paralysis);var rng=new Sfc32Random(67);var expected=rng;for(int i=0;i<4;i++)expected.Next16();
        var result=b.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Growl);
        Assert.True(result.Player.PreventedByFlinch);Assert.Equal(expected.Capture(),rng.Capture());Assert.Equal(35,b.PlayerPp[MoveId.Tackle]);
    }
}

using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class Pressure067Tests
{
    private static PersistentPokemon Mon(byte ability=0)=>new(SpeciesId.Mudkip,50,ExperienceTables.For(GrowthRate.MediumSlow,50),NatureId.Hardy,IndividualValues.Max,new(),ability);
    [Theory]
    [InlineData(MoveId.Tackle,2)] [InlineData(MoveId.Growl,2)] [InlineData(MoveId.SonicBoom,2)]
    [InlineData(MoveId.Harden,1)] [InlineData(MoveId.Howl,1)] [InlineData(MoveId.Struggle,0)]
    public void SourceTargetsDeterminePressureCost(MoveId move,int expected)
        =>Assert.Equal(expected,SourcePpRules067.Cost(move,46));
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public void LastPpCanBeSpentWithoutUnderflowAndFallbackIsImmediate(byte pp)
    {
        var battle=new BattleState(Mon(),Mon(46),[MoveId.Tackle],deferVictoryRewards:true);
        battle.PlayerPp[MoveId.Tackle]=pp;battle.UseMove(MoveId.Tackle,new Sfc32Random(67));
        Assert.Equal(Math.Max(0,pp-2),battle.PlayerPp[MoveId.Tackle]);
        Assert.Equal(pp<=2,battle.RequiresStruggle(true));
    }
    [Fact]
    public void OpponentAlsoPaysPressureCost()
    {
        var battle=new BattleState(Mon(46),Mon(),[MoveId.Growl],[MoveId.Tackle],deferVictoryRewards:true);
        var rng=new Sfc32Random(67);battle.ResolveTurn(MoveId.Growl,ref rng,MoveId.Tackle);
        Assert.Equal(33,battle.OpponentPp[MoveId.Tackle]);Assert.Equal(39,battle.PlayerPp[MoveId.Growl]);
    }
}

using Emerald.Core;
using Emerald.Battle;
namespace Emerald.Battle.Tests;
public sealed class StatusSourceContractTests
{
 [Fact] public void SourceSleepCounterIsTwoToFourAndConsumesSessionStream(){var rng=new Sfc32Random(42);var before=rng.State;var expected=rng;byte count=(byte)(2+((3u*expected.Next16())>>16));var s=new BattleStatusState();var r=s.TryApply(PrimaryStatusCondition.Sleep,PokemonType.Normal,ref rng);Assert.Equal(count,r.SleepTurns);Assert.InRange(r.SleepTurns,(byte)2,(byte)4);Assert.NotEqual(before,rng.State);Assert.Equal(expected.State,rng.State);}
 [Fact] public void SourceParalysisUsesWeightedThreeOne(){for(uint seed=0;seed<64;seed++){var rng=new Sfc32Random(seed);var expected=rng;bool canAct=((4u*expected.Next16())>>16)!=3;var s=new BattleStatusState();s.Restore(new(PrimaryStatusCondition.Paralysis));Assert.Equal(canAct,s.ResolveTurnStart(ref rng).CanAct);Assert.Equal(expected.State,rng.State);}}
 [Fact] public void SourceFreezeUsesTwentyPercentGen9(){for(uint seed=0;seed<64;seed++){var rng=new Sfc32Random(seed);var expected=rng;bool thaw=((100u*expected.Next16())>>16)>=80;var s=new BattleStatusState();s.Restore(new(PrimaryStatusCondition.Freeze));Assert.Equal(thaw,s.ResolveTurnStart(ref rng).Recovered);Assert.Equal(expected.State,rng.State);}}
 [Fact] public void SecondaryTypeImmunityPrecedesSleepRng(){var rng=new Sfc32Random(4);var before=rng.State;var s=new BattleStatusState();var result=s.TryApply(PrimaryStatusCondition.Paralysis,PokemonType.Water,ref rng,PokemonType.Electric);Assert.False(result.Applied);Assert.Equal(StatusApplicationFailure.TypeImmune,result.Failure);Assert.Equal(before,rng.State);}
}

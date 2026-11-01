using Xunit;
namespace Emerald.Battle.Tests;
public sealed class TrainerRewards098Tests
{
    [Theory]
    [InlineData("TRAINER_RICK",615,1895,64)]
    [InlineData("TRAINER_TIANA",603,1883,64)]
    [InlineData("TRAINER_ALLEN",333,1613,48)]
    public void NativeIdsFlagsAndPayoutsAreProjectedFromSourceInsteadOfADisplayClassFallback(string symbol,int id,int flag,int money)
    {
        var context=SourceTrainerRewards098.GetNormalSingle(symbol);Assert.Equal(id,context.TrainerId);Assert.Equal(flag,context.DefeatFlagIndex);Assert.Equal((uint)money,context.NormalSinglePayout);
    }
    [Fact]public void MissingSourceContextIsExplicitlyUnsupported()
        =>Assert.Throws<NotSupportedException>(()=>SourceTrainerRewards098.GetNormalSingle("TRAINER_NOT_IMPORTED"));
    [Theory][InlineData("TRAINER_ANGELO",1020)][InlineData("TRAINER_BRENDAN_ROUTE_103_MUDKIP",300)]
    public void SharedCalculatorUsesActualBugManiacAndRivalMultipliersRatherThanUnknownDisplayNameFive(string symbol,int expected)
        =>Assert.Equal((uint)expected,TrainerRewardCalculator.ForNormalTrainer(TrainerCatalog.Get(symbol)));
}

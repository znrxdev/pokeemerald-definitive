using Xunit;

namespace Emerald.Core.Tests;

public sealed class BreedingRulesTests
{
    [Fact]
    public void AncestryUsesBothEvolutionBranchesAndRejectsMissingOffspring()
    {
        Assert.Equal(SpeciesId.Treecko, BreedingRules.Find(SpeciesId.Grovyle)!.Offspring);
        Assert.Equal(SpeciesId.Wurmple, BreedingRules.Find((SpeciesId)267)!.Offspring);
        Assert.Equal(SpeciesId.Wurmple, BreedingRules.Find((SpeciesId)269)!.Offspring);
        Assert.Null(BreedingRules.Find((SpeciesId)183)!.Offspring);
        Assert.Contains((ushort)242, BreedingRules.Find(SpeciesId.Treecko)!.EggMoves);
        Assert.DoesNotContain((ushort)242, BreedingRules.Find(SpeciesId.Magikarp)!.EggMoves);
    }

    [Fact]
    public void InheritanceTakesThreeDistinctIndicesFromTheParents()
    {
        var random = new Sfc32Random(77);
        var first = new IndividualValues(1, 2, 3, 4, 5, 6);
        var second = new IndividualValues(11, 12, 13, 14, 15, 16);
        for (int attempt = 0; attempt < 64; attempt++)
        {
            var child = BreedingRules.InheritValues(default, first, second, ref random);
            byte[] stats = [child.Hp, child.Attack, child.Defense, child.Speed, child.SpecialAttack, child.SpecialDefense];
            Assert.Equal(3, stats.Count(value => value > 0));
            for (int index = 0; index < stats.Length; index++)
                Assert.True(stats[index] == 0 || stats[index] % 10 == index + 1);
        }
    }
}

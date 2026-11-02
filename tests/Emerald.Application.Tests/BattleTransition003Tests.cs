using Xunit;

namespace Emerald.Application.Tests;

/// <summary>
/// Independent selection literals from battle_setup.c106-119,885-946:
/// an enemy strictly below the first healthy player's level selects column0;
/// equality and above select column1. These are ordinary exterior singles,
/// not assertions about cave/water/mugshot or palette/scanline fidelity.
/// </summary>
public sealed class BattleTransition003Tests
{
    [Theory]
    [InlineData(false,(byte)5,(byte)4,"Slice")]
    [InlineData(false,(byte)5,(byte)5,"WhiteBars")]
    [InlineData(false,(byte)5,(byte)6,"WhiteBars")]
    [InlineData(true,(byte)5,(byte)4,"PokeballsTrail")]
    [InlineData(true,(byte)5,(byte)5,"AngledWipes")]
    [InlineData(true,(byte)5,(byte)6,"AngledWipes")]
    public void OrdinaryExteriorSelectionUsesEncounterKindAndStrictLevelComparison(
        bool trainer,byte playerLevel,byte enemyLevel,string expected)
    {
        Assert.Equal(expected,BattleTransitionRules003.Select(trainer,playerLevel,enemyLevel).ToString());
    }

    [Theory]
    [InlineData(false,(byte)1,(byte)1,"WhiteBars")]
    [InlineData(false,(byte)1,(byte)100,"WhiteBars")]
    [InlineData(false,(byte)100,(byte)1,"Slice")]
    [InlineData(false,(byte)100,(byte)100,"WhiteBars")]
    [InlineData(true,(byte)1,(byte)1,"AngledWipes")]
    [InlineData(true,(byte)1,(byte)100,"AngledWipes")]
    [InlineData(true,(byte)100,(byte)1,"PokeballsTrail")]
    [InlineData(true,(byte)100,(byte)100,"AngledWipes")]
    public void LegalLevelBoundariesDoNotReverseTheComparisonOrTreatEqualityAsLower(
        bool trainer,byte playerLevel,byte enemyLevel,string expected)
    {
        Assert.Equal(expected,BattleTransitionRules003.Select(trainer,playerLevel,enemyLevel).ToString());
    }

    [Theory]
    [InlineData(false,(byte)254,(byte)255,"WhiteBars")]
    [InlineData(false,(byte)255,(byte)254,"Slice")]
    [InlineData(false,(byte)255,(byte)255,"WhiteBars")]
    [InlineData(true,(byte)254,(byte)255,"AngledWipes")]
    [InlineData(true,(byte)255,(byte)254,"PokeballsTrail")]
    [InlineData(true,(byte)255,(byte)255,"AngledWipes")]
    public void ByteComparisonDoesNotOverflowOrBecomeSigned(
        bool trainer,byte playerLevel,byte enemyLevel,string expected)
    {
        Assert.Equal(expected,BattleTransitionRules003.Select(trainer,playerLevel,enemyLevel).ToString());
    }
}

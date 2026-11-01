using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class SourceProgression067Tests
{
    private static PersistentPokemon Mon(SpeciesId species,byte level,uint? experience=null)
        =>new(species,level,experience??ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),0);

    [Fact]
    public void ActiveGen9LearnsetsAndYieldAreNotTheHistoricalGen3Defaults()
    {
        Assert.Contains(new LevelUpMove(3,MoveId.Leafage),SourceProgressionRules067.Learnset(SpeciesId.Treecko));
        Assert.Contains(new LevelUpMove(6,(MoveId)249),SourceProgressionRules067.Learnset(SpeciesId.Mudkip));
        Assert.Equal(new EffortValues(0,0,0,1,0,0),SourceProgressionRules067.Yield(SpeciesId.Zigzagoon));
        foreach(var species in Enum.GetValues<SpeciesId>())Assert.NotEmpty(SourceProgressionRules067.Learnset(species));
    }

    [Theory]
    [InlineData(2,5,14)] [InlineData(10,10,113)]
    public void OrdinaryScaledExperienceMatchesReviewedSourceCases(byte opponentLevel,byte playerLevel,uint expected)
        =>Assert.Equal(expected,SourceProgressionRules067.Experience(Mon(SpeciesId.Zigzagoon,opponentLevel),Mon(SpeciesId.Mudkip,playerLevel)));

    [Fact]
    public void SourceExperienceCapsAtLevel100AndDoesNotOverflowSavedExperience()
    {
        uint maximum=ExperienceTables.For(GrowthRate.MediumSlow,100);
        Assert.Equal(0u,SourceProgressionRules067.Experience(Mon(SpeciesId.Zigzagoon,100),Mon(SpeciesId.Mudkip,100)));
        Assert.Equal(2u,SourceProgressionRules067.Experience(Mon(SpeciesId.Zigzagoon,100),Mon(SpeciesId.Mudkip,99,maximum-2)));
    }

    [Fact]
    public void EffortRespectsBothThe252StatAnd510TotalCaps()
    {
        Assert.Equal(new EffortValues(252,252,1,5,0,0),SourceProgressionRules067.AddEffort(new(252,252,0,5,0,0),new(3,3,3,3,3,3)));
        Assert.Equal(new EffortValues(252,0,0,0,0,0),SourceProgressionRules067.AddEffort(new(251,0,0,0,0,0),new(3,0,0,0,0,0)));
    }

    [Fact]
    public void GrowthPreviewPreservesIdentityDamageAndExistingPpWhileLearningSourceMove()
    {
        uint beforeLevel=ExperienceTables.For(GrowthRate.MediumSlow,6)-1;
        var member=PartyPokemon.Create(123,Mon(SpeciesId.Treecko,5,beforeLevel),[new MoveState((int)MoveId.Leafage,7,64)],currentHp:10);
        var preview=SourceProgressionRules067.Preview(member,Mon(SpeciesId.Zigzagoon,2));
        Assert.Equal((byte)6,preview.Member.Pokemon.Level);Assert.Equal(member.Personality,preview.Member.Personality);
        Assert.Equal(7,preview.Member.Moves[0].CurrentPp);Assert.Equal(64,preview.Member.Moves[0].MaxPp);
        Assert.Contains(preview.Member.Moves,move=>move.MoveId==(int)MoveId.QuickAttack);
        Assert.Equal(10+preview.Member.MaxHp-member.MaxHp,preview.Member.CurrentHp);
        Assert.Equal(1,preview.Member.Pokemon.EVs.Speed);
    }
}

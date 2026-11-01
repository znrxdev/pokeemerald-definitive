using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class BattleCardData001Tests
{
    [Theory]
    [InlineData(0u,0,BattleDisplayGender001.Male)]
    [InlineData(255u,0,BattleDisplayGender001.Male)]
    [InlineData(0u,254,BattleDisplayGender001.Female)]
    [InlineData(255u,255,BattleDisplayGender001.Genderless)]
    [InlineData(30u,31,BattleDisplayGender001.Female)]
    [InlineData(31u,31,BattleDisplayGender001.Male)]
    [InlineData(100u,31,BattleDisplayGender001.Male)]
    [InlineData(256u,31,BattleDisplayGender001.Female)]
    public void GenderDisplayUsesExistingIdentityAndExactSourceBoundary(uint personality,int ratio,BattleDisplayGender001 expected)
        =>Assert.Equal(expected,BattleCardData001.Gender(personality,(byte)ratio));

    [Theory]
    [InlineData(21760u,0)]
    [InlineData(21761u,1)]
    [InlineData(21766u,1)]
    [InlineData(21772u,1)]
    [InlineData(23027u,39)]
    [InlineData(24293u,77)]
    [InlineData(24294u,78)]
    public void ExpPixelsUseLiteralIndependentMediumSlowLevel30Range(uint total,int expected)
        =>Assert.Equal(expected,BattleLayout001.ExperienceFill(new(total,21760,24294,false),78));

    [Fact]
    public void LevelCapAndLevelTransitionsCannotDisplayStaleFullOrNegativeExp()
    {
        Assert.Equal(0,BattleLayout001.ExperienceFill(new(1059860,1059860,1059860,true),78));
        Assert.Equal(0,BattleLayout001.ExperienceFill(new(24294,24294,27021,false),78));
        Assert.Equal(0,BattleLayout001.ExperienceFill(new(21759,21760,24294,false),78));
        Assert.Equal(0,BattleLayout001.ExperienceFill(null,78));
        Assert.Throws<ArgumentException>(()=>BattleLayout001.ExperienceFill(new(10,10,10,false),78));
        Assert.Throws<ArgumentOutOfRangeException>(()=>BattleLayout001.ExperienceFill(null,-1));
    }

    [Fact]
    public void ProjectionReusesTheExistingSpeciesGrowthCurveWithoutChangingThePokemon()
    {
        var p=new PersistentPokemon(SpeciesId.Treecko,30,23027,NatureId.Hardy,IndividualValues.Max,new(),0);
        Assert.Equal(new BattleExperienceView001(23027,21760,24294,false),BattleExperienceView001.From(p));
        Assert.Equal(23027u,p.Experience);Assert.Equal(30,p.Level);
        var capped=p with {Level=100,Experience=1059860};
        Assert.Equal(new BattleExperienceView001(1059860,1059860,1059860,true),BattleExperienceView001.From(capped));
    }

    [Fact]
    public void ExistingNpcMenuProjectsActualExperienceAfterARealKoAndPreservesTheRewardContract()
    {
        string Corpus(string name)=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus",name));
        var start=TrainerDevelopmentStart.Read(Corpus("win.json"));
        var map=JsonSerializer.Deserialize<ImportedMap>(Corpus("route102.json"))!;
        var content=new EventContentCatalog(JsonSerializer.Deserialize<SourceEventBundle>(Corpus("trainer-events.json"),EventContentCatalog.JsonOptions)!,trainerBattlesEnabled:true);
        var s=new TraversalSession(new([ImportedWorldAdapter.Adapt(map)]),start.Map,start.X,start.Y,start.Facing,eventContent:content,gameState:start.CreateState(),trainers:start.Configuration());
        Assert.True(s.Interact().Accepted);var d=s.Events!.Snapshot.Dialogue!;Assert.True(s.Events.Confirm(d.ExecutionId,d.Revision).Accepted);
        var menu=new TrainerBattleMenu098(s.Events);var before=menu.Snapshot!;
        Assert.Equal(new BattleExperienceView001(21760,21760,24294,false),before.PlayerExperience);
        Assert.Equal(BattleDisplayGender001.Male,before.PlayerGender);var rng=s.GameState.RandomState;
        for(int n=0;n<5;n++)Assert.Equal(before.PlayerExperience,menu.Snapshot!.PlayerExperience);
        Assert.Equal(rng,s.GameState.RandomState);
        Assert.True(menu.Handle(before.ExecutionId,before.Revision,CampaignBattleCommand.Confirm));var moves=menu.Snapshot!;
        Assert.True(menu.Handle(moves.ExecutionId,moves.Revision,CampaignBattleCommand.Confirm));var after=menu.Snapshot!;
        Assert.Equal(21766u,after.PlayerExperience!.Total);Assert.Equal(1,BattleLayout001.ExperienceFill(after.PlayerExperience,78));
        Assert.Equal(21766u,s.Party.Active!.Pokemon.Experience);Assert.Equal(29,s.Party.Active.Moves[0].CurrentPp);
        Assert.Equal(0u,s.GameState.Wallet.Money); // payout waits for confirmed victory, not card rendering
        Assert.Equal(100u,s.Party.Active.Personality);
    }
}

using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class Population067Tests
{
    private static BattleState Create(ushort ability=0,ItemId? item=null,MoveId foeMove=MoveId.Withdraw,SpeciesId foeSpecies=SpeciesId.Mudkip,ushort foeAbility=0)
    {
        PersistentPokemon Mon(SpeciesId species,ushort a)=>new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),a);
        var p=Mon(SpeciesId.Treecko,ability);var foe=Mon(foeSpecies,foeAbility);var s=new BattleState(p,foe,[MoveId.PopulationBomb],[foeMove]);s.SwitchPlayer(PartyPokemon.Create(1,p,[new((int)MoveId.PopulationBomb,10,10)],heldItem:item));return s;
    }
    [Fact] public void SkillLinkHasTenHitsNotFiveAndWinsDiceWithoutCountDraw()
    {
        var s=Create(92,ItemId.LoadedDice,foeAbility:46);var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.PopulationBomb,ref r,MoveId.Withdraw);var count=t.Player.StrikeCount!;
        Assert.Equal(10,count.Count);Assert.Equal("SkillLink",count.Reason);Assert.Null(count.Sample);Assert.Equal(count.Before,count.After);Assert.Equal(10,t.Player.FixedStrikes!.Planned);Assert.Equal(8,s.PlayerPp[MoveId.PopulationBomb]);Assert.Equal(ItemId.LoadedDice,s.PlayerHeldItem);
    }
    [Fact] public void NoGuardRetainsDiceCountSampleBeforeItsNoDrawAccuracy()
    {
        var s=Create(99,ItemId.LoadedDice);var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.PopulationBomb,ref r,MoveId.Withdraw);var count=t.Player.StrikeCount!;
        Assert.Equal("LoadedDice",count.Reason);Assert.InRange(count.Count,4,10);Assert.NotNull(count.Sample);Assert.Equal(count.Before.Counter+1,count.After.Counter);Assert.Equal(count.After.Counter,t.Player.Accuracy!.Value.RandomState.Counter);Assert.Equal(count.Count,t.Player.FixedStrikes!.Planned);Assert.Equal((ushort)20,MoveCatalog.Get(MoveId.PopulationBomb).Power);
    }
    [Theory][InlineData(MoveId.Protect,SpeciesId.Mudkip)][InlineData(MoveId.Withdraw,SpeciesId.Duskull)]
    public void TargetFailurePrecedesCountSampling(MoveId foeMove,SpeciesId species)
    {
        var s=Create(item:ItemId.LoadedDice,foeMove:foeMove,foeSpecies:species);var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.PopulationBomb,ref r,foeMove);
        Assert.Null(t.Player.StrikeCount);Assert.Null(t.Player.FixedStrikes);Assert.Null(t.Player.Accuracy);Assert.Equal(21u,r.Capture().Counter);Assert.Equal(9,s.PlayerPp[MoveId.PopulationBomb]);
    }
}

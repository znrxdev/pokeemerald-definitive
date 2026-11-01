using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class GuardDogEntry067Tests
{
    private static PartyPokemon Mon(uint id,ushort ability=0,ItemId? item=null)=>PartyPokemon.Create(id,new(SpeciesId.Mudkip,30,ExperienceTables.MediumSlow(30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)MoveId.Withdraw,40,40)],heldItem:item);
    [Theory]
    [InlineData(0,0,false)] [InlineData(1,2,true)] [InlineData(6,7,true)] [InlineData(11,12,true)] [InlineData(12,12,true)]
    public void ReplacesIntimidateLossWithSourceSecondQueueAtActualBounds(byte before,byte after,bool queued)
    {
        var b=new BattleState(Mon(1).Pokemon,Mon(2,275).Pokemon,[MoveId.Withdraw],[MoveId.Withdraw]);
        b.SwitchOpponent(Mon(2,275));b.OpponentStages[Stat.Attack]=before;b.SwitchPlayer(Mon(1,22));var rng=new Sfc32Random(40);var saved=rng.Capture();
        var target=Assert.Single(Assert.Single(b.ResolveEntryEvents067(ref rng)!.Events).Targets);
        Assert.Equal(after,b.OpponentStages[Stat.Attack]);Assert.Equal(saved,rng.Capture());
        if(queued){Assert.Equal(SecondaryEffectFailure.AbilityBlocked,target.Change.Failure);var reaction=Assert.Single(target.Reactions!);Assert.Equal((ushort)275,reaction.Ability);Assert.Equal(before,reaction.Change.Before);Assert.Equal(after,reaction.Change.After);}
        else {Assert.Null(target.Reactions);Assert.Equal(SecondaryEffectFailure.StageAtLimit,target.Change.Failure);}
    }
    [Theory]
    [InlineData(ItemId.ClearAmulet)] [InlineData(ItemId.WhiteHerb)] [InlineData(ItemId.AdrenalineOrb)]
    public void GuardDogPrecedesLossItemAndOrbRunsOnlyAfterActualSecondQueueIncrease(ItemId item)
    {
        var b=new BattleState(new[]{Mon(1,22),Mon(2,275,item),Mon(3),Mon(4)});var rng=new Sfc32Random(40);var saved=rng.Capture();var entry=b.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(7,b.ParticipantSnapshots()[1].Stages[Stat.Attack]);Assert.Equal(saved,rng.Capture());
        if(item==ItemId.AdrenalineOrb){var activation=Assert.Single(entry.Items!);Assert.Equal((ushort)275,activation.AfterAbility);Assert.Null(b.ParticipantSnapshots()[1].Member.HeldItem);Assert.Equal(7,b.ParticipantSnapshots()[1].Stages[Stat.Speed]);}
        else {Assert.Null(entry.Items);Assert.Equal(item,b.ParticipantSnapshots()[1].Member.HeldItem);}
    }
    [Fact] public void GuardDogDoesNotProtectUnrelatedAttackDrops()
    {
        var result=SourceStatRules067.Resolve(new(Stat.Attack,-1),6,275,null,false);
        Assert.Equal(5,result.After);Assert.Equal(SecondaryEffectFailure.None,result.Failure);
    }
    [Fact] public void MaximumAttackDoesNotConsumeOrbThroughAMaximumStatMessage()
    {
        var b=new BattleState(Mon(1).Pokemon,Mon(2,275).Pokemon,[MoveId.Withdraw],[MoveId.Withdraw]);b.SwitchOpponent(Mon(2,275,ItemId.AdrenalineOrb));b.OpponentStages[Stat.Attack]=12;b.SwitchPlayer(Mon(1,22));var rng=new Sfc32Random(40);
        var entry=b.ResolveEntryEvents067(ref rng)!;Assert.Null(entry.Items);Assert.Equal(ItemId.AdrenalineOrb,b.ParticipantSnapshots()[1].Member.HeldItem);Assert.Equal(SecondaryEffectFailure.StageAtLimit,Assert.Single(entry.Events.Single().Targets.Single().Reactions!).Change.Failure);
    }
}

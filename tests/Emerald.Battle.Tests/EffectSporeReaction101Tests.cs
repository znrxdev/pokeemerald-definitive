using Emerald.Core;
using Xunit;
namespace Emerald.Battle.Tests;

public sealed class EffectSporeReaction101Tests
{
    private static PartyPokemon Member(uint id,SpeciesId species,byte level,MoveId move,ushort ability=0,ItemId? held=null)
        =>PartyPokemon.Create(id,new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:held);
    private static BattleState Single(ushort ability=0,SpeciesId species=SpeciesId.Mudkip,ItemId? held=null)
    {
        var user=Member(1,species,30,MoveId.Tackle,ability,held);var target=Member(2,SpeciesId.Shroomish,4,MoveId.Withdraw,27);
        var battle=new BattleState(user.Pokemon,target.Pokemon,[MoveId.Tackle],[MoveId.Withdraw],deferVictoryRewards:true);battle.SwitchPlayer(user);battle.SwitchOpponent(target);return battle;
    }
    [Theory]
    [InlineData(0,PrimaryStatusCondition.Poison)][InlineData(5898,PrimaryStatusCondition.Poison)]
    [InlineData(5899,PrimaryStatusCondition.Paralysis)][InlineData(12451,PrimaryStatusCondition.Paralysis)]
    [InlineData(12452,PrimaryStatusCondition.Sleep)][InlineData(19660,PrimaryStatusCondition.Sleep)]
    [InlineData(19661,PrimaryStatusCondition.None)][InlineData(65535,PrimaryStatusCondition.None)]
    public void IndependentUnsigned16BoundariesUseOneExclusiveNativeLottery(ushort draw,PrimaryStatusCondition expected)
        =>Assert.Equal(expected,SourceContactRules067.SporeCondition(draw));

    [Theory][InlineData(1,PrimaryStatusCondition.Poison,24,0)][InlineData(4,PrimaryStatusCondition.Paralysis,24,0)][InlineData(0,PrimaryStatusCondition.Sleep,25,3)][InlineData(2,PrimaryStatusCondition.None,24,0)]
    public void IndependentSfcVectorsResolveAllBranchesEvenWhenDefenderFaints(uint seed,PrimaryStatusCondition condition,uint counter,int sleep)
    {
        var battle=Single();var random=new Sfc32Random(seed);var turn=battle.ResolveTurn(MoveId.Tackle,ref random,MoveId.Withdraw);var reaction=Assert.Single(turn.Player.ContactReactions!);
        Assert.Equal(condition,battle.PlayerPersistentStatus.Condition);Assert.Equal(condition,reaction.Condition);Assert.Equal(counter,random.Capture().Counter);Assert.Equal(sleep,battle.PlayerPersistentStatus.SleepTurns);Assert.Equal(0,battle.OpponentHp);Assert.Equal(23u,reaction.Before!.Value.Counter);Assert.Equal(counter,reaction.After!.Value.Counter);Assert.Equal(34,battle.PlayerPp[MoveId.Tackle]);
    }
    [Theory][InlineData(17,1,PrimaryStatusCondition.None)][InlineData(7,4,PrimaryStatusCondition.None)][InlineData(15,0,PrimaryStatusCondition.None)][InlineData(213,0,PrimaryStatusCondition.None)][InlineData(272,1,PrimaryStatusCondition.None)]
    public void StatusImmunitiesRejectAfterLotteryWithoutExtraSleepDraw(ushort ability,uint seed,PrimaryStatusCondition expected)
    {
        var battle=Single(ability);var random=new Sfc32Random(seed);var reaction=Assert.Single(battle.ResolveTurn(MoveId.Tackle,ref random,MoveId.Withdraw).Player.ContactReactions!);
        Assert.Equal("AbilityImmune",reaction.Reason);Assert.Equal(expected,battle.PlayerPersistentStatus.Condition);Assert.Equal(24u,random.Capture().Counter);
    }
    [Fact]public void ExistingStatusDoesNotSkipLotteryAndDoesNotReplaceTheStatus()
    {
        var battle=Single();battle.PlayerStatus.Restore(new(PrimaryStatusCondition.Burn));var random=new Sfc32Random(0);var reaction=Assert.Single(battle.ResolveTurn(MoveId.Tackle,ref random,MoveId.Withdraw).Player.ContactReactions!);
        Assert.Equal("AlreadyAffected",reaction.Reason);Assert.Equal(PrimaryStatusCondition.Burn,battle.PlayerPersistentStatus.Condition);Assert.Equal(24u,random.Capture().Counter);
    }
    [Theory][InlineData(102)][InlineData(175)]
    public void UnmodeledStatusContextsStillRejectAtomically(ushort ability)
    {
        var battle=Single(ability);var random=new Sfc32Random(1);var before=random.Capture();var hp=battle.PlayerHp;var pp=battle.PlayerPp[MoveId.Tackle];
        Assert.Throws<NotSupportedException>(()=>battle.ResolveTurn(MoveId.Tackle,ref random,MoveId.Withdraw));Assert.Equal(before,random.Capture());Assert.Equal(hp,battle.PlayerHp);Assert.Equal(pp,battle.PlayerPp[MoveId.Tackle]);
    }
    [Theory][InlineData(197)][InlineData(256)]
    public void SourceEntryStatusContextAlreadyRejectsUnmodeledFormeOrSuppression(ushort ability)
        =>Assert.Throws<NotSupportedException>(()=>Single(ability));
    [Fact]public void SleepBetweenStrikesStopsTheExistingSequenceBeforeSecondDamageAndPersists()
    {
        var user=Member(1,SpeciesId.Mudkip,30,MoveId.DoubleKick);var target=Member(2,SpeciesId.Shroomish,30,MoveId.Withdraw,27);
        var battle=new BattleState(user.Pokemon,target.Pokemon,[MoveId.DoubleKick],[MoveId.Withdraw],deferVictoryRewards:true);battle.SwitchPlayer(user);battle.SwitchOpponent(target);var random=new Sfc32Random(0);
        var turn=battle.ResolveTurn(MoveId.DoubleKick,ref random,MoveId.Withdraw);var strikes=turn.Player.FixedStrikes!;
        // Nonlethal first hit has no survival draw: seed0 draw6=15524 selects
        // sleep;draw7=14369 gives2turns;the residual tie consumes draw8.
        Assert.Equal(1,strikes.Applied);Assert.Equal("ActorStatus",strikes.StopReason);Assert.Equal(PrimaryStatusCondition.Sleep,battle.PlayerPersistentStatus.Condition);Assert.Equal(2,battle.PlayerPersistentStatus.SleepTurns);Assert.Equal(25u,random.Capture().Counter);Assert.Equal(29,battle.PlayerPp[MoveId.DoubleKick]);Assert.Single(turn.Player.ContactReactions!);
        var exported=battle.ParticipantSnapshots()[0].Member;Assert.Equal(battle.PlayerPersistentStatus,exported.Status);Assert.Equal(battle.PlayerHp,exported.CurrentHp);Assert.Equal(29,exported.Moves[0].CurrentPp);Assert.Equal(user.Personality,exported.Personality);
    }
    [Fact]public void SynchronizeUsesTheExistingOneHopStatusOwnerAfterSporeLottery()
    {
        var battle=Single(28);var random=new Sfc32Random(1);var turn=battle.ResolveTurn(MoveId.Tackle,ref random,MoveId.Withdraw);
        Assert.Equal(PrimaryStatusCondition.Poison,battle.PlayerPersistentStatus.Condition);var reaction=Assert.Single(turn.Player.SynchronizeReactions!);Assert.True(reaction.Result.Applied);Assert.Equal(PrimaryStatusCondition.Poison,reaction.Condition);Assert.Equal(reaction.Before,reaction.After);Assert.Equal(24u,random.Capture().Counter);
    }
    [Fact]public void DoublesEnemyContactUsesTheSameReactionAndKeepsOtherOwnersUnchanged()
    {
        var battle=new BattleState(new[]{Member(1,SpeciesId.Mudkip,30,MoveId.Tackle),Member(2,SpeciesId.Shroomish,4,MoveId.Withdraw,27),Member(3,SpeciesId.Treecko,30,MoveId.Withdraw),Member(4,SpeciesId.Treecko,30,MoveId.Withdraw)});var random=new Sfc32Random(1);
        var turn=battle.ResolveDoublesTurn([new(0,MoveId.Tackle,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref random);var action=turn.Actions.Single(a=>a.Actor==0);var reaction=Assert.Single(action.Result.ContactReactions!);
        // Four ordinary preparations instead of two: seed1 draw9=10623 ->16,
        // paralysis;the surviving foe partner keeps the end-turn tie active.
        Assert.Equal(PrimaryStatusCondition.Paralysis,reaction.Condition);Assert.Equal("Applied",reaction.Reason);Assert.Equal(PrimaryStatusCondition.Paralysis,turn.Participants[0].Member.Status.Condition);Assert.Equal(PrimaryStatusCondition.None,turn.Participants[2].Member.Status.Condition);Assert.Equal(PrimaryStatusCondition.None,turn.Participants[3].Member.Status.Condition);Assert.Equal(34,turn.Participants[0].Member.Moves[0].CurrentPp);Assert.Equal(27u,random.Capture().Counter);
    }
    [Fact]public void SourceSporeOwnerCanSelectItsNoncontactAbsorbWithoutAnArtificialUserAbilityRestriction()
    {
        var user=Member(1,SpeciesId.Shroomish,30,MoveId.Absorb,27);var target=Member(2,SpeciesId.Mudkip,30,MoveId.Withdraw);
        var battle=new BattleState(user.Pokemon,target.Pokemon,[MoveId.Absorb],[MoveId.Withdraw],deferVictoryRewards:true);battle.SwitchPlayer(user);battle.SwitchOpponent(target);var random=new Sfc32Random(1);
        var turn=battle.ResolveTurn(MoveId.Absorb,ref random,MoveId.Withdraw);
        Assert.True(turn.Player.Executed);Assert.True(turn.Player.Damage!.Value.Damage>0);Assert.Equal(24,battle.PlayerPp[MoveId.Absorb]);Assert.Equal(23u,random.Capture().Counter);Assert.Equal(PrimaryStatusCondition.None,battle.PlayerPersistentStatus.Condition);Assert.Null(turn.Player.ContactReactions);
    }
}

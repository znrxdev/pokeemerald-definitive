using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class StatReactions067Tests
{
    private static PartyPokemon Mon(uint id,ushort ability=0,MoveId move=MoveId.Withdraw,byte level=30,ItemId? item=null)
        =>PartyPokemon.Create(id,new(SpeciesId.Mudkip,level,ExperienceTables.MediumSlow(level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item);
    private static BattleState Single(MoveId move,ushort ability=128)=>new(Mon(1,move:move,level:100).Pokemon,Mon(2,ability).Pokemon,[move],[MoveId.Withdraw]);
    [Theory]
    [InlineData(128,Stat.Attack,7)] [InlineData(172,Stat.SpecialAttack,8)] [InlineData(155,Stat.Speed,7)]
    public void IntimidateEntryUsesSharedSecondQueueForEachSourceReactionWithoutPpOrRng(ushort ability,Stat responseStat,byte expected)
    {
        var b=new BattleState(new[]{Mon(1,22),Mon(2,ability),Mon(3),Mon(4)});var random=new Sfc32Random(40);var before=random.Capture();var entry=b.ResolveEntryEvents067(ref random)!;
        var target=entry.Events.Single().Targets.Single(t=>t.Target==1);var reaction=Assert.Single(target.Reactions!);Assert.Equal(ability,reaction.Ability);Assert.Equal(responseStat,reaction.Change.Stat);Assert.Equal(expected,reaction.Change.After);Assert.Equal(expected,b.ParticipantSnapshots()[1].Stages[responseStat]);Assert.Equal(before,random.Capture());Assert.Equal(entry.Before,entry.After);
    }
    [Fact]
    public void EveryAppliedStatLossInOneGroupCanTriggerDefiantInSourceQueueOrder()
    {
        var b=Single(MoveId.NobleRoar);var random=new Sfc32Random(40);var result=b.ResolveTurn(MoveId.NobleRoar,ref random,MoveId.Withdraw);var effect=Assert.Single(result.Player.SecondaryEffects!);
        Assert.Equal(new[]{Stat.Attack,Stat.SpecialAttack},effect.Reactions!.Select(r=>r.TriggerStat!.Value));Assert.Equal(new byte[]{7,9},effect.Reactions!.Select(r=>r.Change.After));Assert.Equal(9,b.OpponentStages[Stat.Attack]);Assert.Equal(5,b.OpponentStages[Stat.SpecialAttack]);Assert.Equal(MoveCatalog.Get(MoveId.NobleRoar).Pp-1,b.PlayerPp[MoveId.NobleRoar]);
    }
    [Fact]
    public void StatCapIsCheckedAfterEachLossAndNoResponseIsQueuedWhenAlreadyAtCap()
    {
        var b=Single(MoveId.NobleRoar);b.OpponentStages[Stat.Attack]=11;var random=new Sfc32Random(40);var result=b.ResolveTurn(MoveId.NobleRoar,ref random,MoveId.Withdraw);Assert.Single(result.Player.SecondaryEffects!.Single().Reactions!);Assert.Equal(12,b.OpponentStages[Stat.Attack]);
        var capped=Single(MoveId.Confide);capped.OpponentStages[Stat.Attack]=12;var second=capped.ResolveTurn(MoveId.Confide,ref random,MoveId.Withdraw);Assert.Null(second.Player.SecondaryEffects!.Single().Reactions);Assert.Equal(12,capped.OpponentStages[Stat.Attack]);Assert.Equal(5,capped.OpponentStages[Stat.SpecialAttack]);
    }
    [Fact]
    public void AccuracyLossTriggersDefiantButOwnLossesAndAlliedLossesDoNot()
    {
        var b=Single(MoveId.Smokescreen);var random=new Sfc32Random(40);var result=b.ResolveTurn(MoveId.Smokescreen,ref random,MoveId.Withdraw);var reaction=Assert.Single(result.Player.SecondaryEffects!.Single().Reactions!);Assert.Equal(AccuracyStat.Accuracy,reaction.TriggerAccuracy);Assert.Equal(8,b.OpponentStages[Stat.Attack]);
        var own=new BattleState(Mon(1,128).Pokemon,Mon(2).Pokemon,[MoveId.ShellSmash],[MoveId.Withdraw]);var self=own.ResolveTurn(MoveId.ShellSmash,ref random,MoveId.Withdraw);Assert.All(self.Player.SecondaryEffects!,e=>Assert.Null(e.Reactions));Assert.Equal(8,own.PlayerStages[Stat.Attack]);
        var allies=new BattleState(new[]{Mon(1,move:MoveId.NobleRoar,level:100),Mon(2),Mon(3,128),Mon(4)});
        var turn=allies.ResolveDoublesTurn([new(0,MoveId.NobleRoar,2),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref random);Assert.Null(turn.Actions.Single(a=>a.Actor==0).Result.SecondaryEffects!.Single().Reactions);Assert.Equal(5,allies.ParticipantSnapshots()[2].Stages[Stat.Attack]);
    }
    [Fact]
    public void SpreadPrimaryGroupsAndDamagingAdditionalEffectsUseSameReactionPathPerRecipient()
    {
        var random=new Sfc32Random(40);var b=new BattleState(new[]{Mon(1,move:MoveId.Growl,level:100),Mon(2,128),Mon(3),Mon(4,172)});
        var choices=new[]{new DoublesMoveChoice067(0,MoveId.Growl,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)};var turn=b.ResolveDoublesTurn(choices,ref random);var action=turn.Actions.Single(a=>a.Actor==0).Result;
        Assert.Equal(new ushort[]{128,172},action.PrimaryStatTargets!.SelectMany(t=>t.Effects).SelectMany(e=>e.Reactions!).Select(r=>r.Ability));Assert.Equal(7,b.ParticipantSnapshots()[1].Stages[Stat.Attack]);Assert.Equal(8,b.ParticipantSnapshots()[3].Stages[Stat.SpecialAttack]);
        var spread=new BattleState(new[]{Mon(1,move:MoveId.StruggleBug),Mon(2,128),Mon(3),Mon(4,172)});var next=spread.ResolveDoublesTurn(choices.Select(c=>c.Actor==0?c with{Move=MoveId.StruggleBug}:c).ToArray(),ref random);var hit=next.Actions.Single(a=>a.Actor==0).Result;
        Assert.Equal(new[]{1,3},hit.SpreadEffects!.Select(t=>t.Target));Assert.All(hit.SpreadEffects!,t=>Assert.Single(t.Effects.Single().Reactions!));Assert.Equal(8,spread.ParticipantSnapshots()[1].Stages[Stat.Attack]);Assert.Equal(7,spread.ParticipantSnapshots()[3].Stages[Stat.SpecialAttack]);
    }
    [Fact]
    public void SelectedDamagingAdditionalEffectRecordsPrimaryLossBeforeReactionAndSpendsOnePp()
    {
        var b=new BattleState(Mon(1,move:MoveId.ChillingWater).Pokemon,Mon(2,128).Pokemon,[MoveId.ChillingWater],[MoveId.Withdraw]);var random=new Sfc32Random(40);var turn=b.ResolveTurn(MoveId.ChillingWater,ref random,MoveId.Withdraw);var effect=Assert.Single(turn.Player.SecondaryEffects!);var response=Assert.Single(effect.Reactions!);
        Assert.Equal(5,effect.Changes!.Single().After);Assert.Equal(5,response.Change.Before);Assert.Equal(7,response.Change.After);Assert.Equal(7,b.OpponentStages[Stat.Attack]);Assert.Equal(MoveCatalog.Get(MoveId.ChillingWater).Pp-1,b.PlayerPp[MoveId.ChillingWater]);
    }
    [Fact]
    public void ReactionAddsNoRngAndBlockedOrFlooredIntimidateDoesNotTriggerRattled()
    {
        var reactive=Single(MoveId.NobleRoar);var plain=Single(MoveId.NobleRoar,0);var a=new Sfc32Random(40);var b=a;reactive.ResolveTurn(MoveId.NobleRoar,ref a,MoveId.Withdraw);plain.ResolveTurn(MoveId.NobleRoar,ref b,MoveId.Withdraw);Assert.Equal(a.Capture(),b.Capture());
        var blocked=new BattleState(Mon(1,22).Pokemon,Mon(2,155).Pokemon,[MoveId.Withdraw],[MoveId.Withdraw]);blocked.SwitchOpponent(Mon(2,155,item:ItemId.ClearAmulet));blocked.ResolveEntryEvents067(ref a);Assert.Null(blocked.LastEntryPhase067!.Events.Single().Targets.Single().Reactions);Assert.Equal(6,blocked.OpponentStages[Stat.Speed]);
        var floor=new BattleState(Mon(1,22).Pokemon,Mon(2,155).Pokemon,[MoveId.Withdraw],[MoveId.Withdraw]);floor.OpponentStages[Stat.Attack]=0;floor.ResolveEntryEvents067(ref a);Assert.Null(floor.LastEntryPhase067!.Events.Single().Targets.Single().Reactions);Assert.Equal(6,floor.OpponentStages[Stat.Speed]);
    }
    [Fact]
    public void RattledDoesNotReactToOrdinaryStatLossAndItsEntryCapAttemptIsTracedWithoutWrapping()
    {
        var ordinary=Single(MoveId.Smokescreen,155);var random=new Sfc32Random(40);var turn=ordinary.ResolveTurn(MoveId.Smokescreen,ref random,MoveId.Withdraw);Assert.Null(turn.Player.SecondaryEffects!.Single().Reactions);Assert.Equal(6,ordinary.OpponentStages[Stat.Speed]);
        var entry=new BattleState(Mon(1,22).Pokemon,Mon(2,155).Pokemon,[MoveId.Withdraw],[MoveId.Withdraw]);entry.OpponentStages[Stat.Speed]=12;var before=random.Capture();entry.ResolveEntryEvents067(ref random);var attempt=Assert.Single(entry.LastEntryPhase067!.Events.Single().Targets.Single().Reactions!);Assert.Equal(SecondaryEffectFailure.StageAtLimit,attempt.Change.Failure);Assert.Equal(12,entry.OpponentStages[Stat.Speed]);Assert.Equal(before,random.Capture());
    }
    [Fact]
    public void RattledEntrySpeedChangesTheNextGlobalActionOrderWithoutAnExtraAction()
    {
        var baseMon=Mon(3);var treeckoPokemon=baseMon.Pokemon with{Species=SpeciesId.Treecko};var treecko=baseMon with{Pokemon=treeckoPokemon,CurrentHp=treeckoPokemon.CalculateStats().Hp};
        var b=new BattleState(new[]{Mon(1,22,level:1),Mon(2,155),treecko,Mon(4,level:1)});var random=new Sfc32Random(40);var before=random.Capture();b.ResolveEntryEvents067(ref random);Assert.Equal(before,random.Capture());
        var turn=b.ResolveDoublesTurn(Enumerable.Range(0,4).Select(id=>new DoublesMoveChoice067(id,MoveId.Withdraw,id)).ToArray(),ref random);Assert.Equal(1,turn.Actions[0].Actor);Assert.Equal(4,turn.Actions.Count);Assert.Equal(MoveCatalog.Get(MoveId.Withdraw).Pp-1,turn.Participants[1].Member.Moves[0].CurrentPp);
    }

}

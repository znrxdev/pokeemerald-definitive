using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class Recovery067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort? hp=null,ushort ability=0,SpeciesId species=SpeciesId.Treecko)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(MoveId.Recover,5)][InlineData(MoveId.SoftBoiled,5)][InlineData(MoveId.MilkDrink,5)][InlineData(MoveId.SlackOff,5)][InlineData(MoveId.HealOrder,10)]
    public void SharedRecoveryUsesNativeFloorCapFullHpFailureAndConfiguredPp(MoveId move,byte pp)
    {
        foreach(var (before,after) in new[]{(1,37),(70,73),(73,73)})
        {
            var s=Single(Mon(1,move,(ushort)before),Mon(2,ability:46));var rng=new Sfc32Random(1);var control=rng.State;var result=s.UseMove(move,rng);Assert.Equal((ushort)after,s.PlayerHp);Assert.Equal(control,result.RandomState);Assert.Equal(pp-1,s.PlayerPp[move]);Assert.Equal(PokemonType.Grass,SpeciesCatalog.Get(s.Player.Species).Types[0]);Assert.Equal(73,s.OpponentHp);
        }
    }
    [Fact] public void RecoveryDoesNotCurePoisonAndResidualFollowsHealing()
    {
        Assert.Equal((ushort)1,SourceRecoveryRules067.Amount(1));
        var user=Mon(1,MoveId.Recover,1) with{Status=new(PrimaryStatusCondition.Poison)};var s=Single(user,Mon(2));var rng=new Sfc32Random(1);s.UseMove(MoveId.Recover,rng);Assert.Equal(28,s.PlayerHp);Assert.Equal(PrimaryStatusCondition.Poison,s.PlayerStatus.Condition);Assert.Equal(4,s.PlayerPp[MoveId.Recover]);
    }

    [Theory]
    [InlineData(0, 1, 0, 37, 38)]
    [InlineData(178, 1, 0, 55, 56)]
    [InlineData(178, 1, 12, 55, 56)]
    [InlineData(178, 70, 0, 55, 73)]
    [InlineData(0, 73, 0, 37, 73)]
    public void HealPulseUsesTheSelectedTargetsMaxHpAndCostsPpWithoutAnAccuracyDraw(
        ushort ability, ushort before, ushort hpEffort, ushort requested, ushort after)
    {
        var user = Mon(1, MoveId.HealPulse, 24, ability) with { HeldItem = ItemId.BrightPowder };
        var target = Mon(2, hp: before, ability: 46);
        target = target with { Pokemon = target.Pokemon with { EVs = new(hpEffort, 0, 0, 0, 0, 0) }, HeldItem = ItemId.BrightPowder };
        Assert.Equal(hpEffort > 0 ? 74 : 73, target.MaxHp);
        var battle = Single(user, target);
        var random = new Sfc32Random(17);
        var outcome = battle.UseMove(MoveId.HealPulse, random);
        Assert.Equal(random.State, outcome.RandomState);
        Assert.Equal(24, battle.PlayerHp);
        Assert.Equal(after, battle.OpponentHp);
        Assert.Equal(8, battle.PlayerPp[MoveId.HealPulse]);

        battle = Single(user, target);
        var turn = battle.ResolveTurn(MoveId.HealPulse, ref random, MoveId.Withdraw);
        Assert.Equal(before < after, turn.Player.Hit);
        Assert.Null(turn.Player.Accuracy);
        Assert.Equal(new MoveRecovery067(1, before, after, requested, (ushort)(after - before),
            before == after ? "AlreadyAtFullHp" : "Recovered"), turn.Player.Recovery);
    }

    [Theory]
    [InlineData(2, false, 9)]
    [InlineData(1, false, 8)]
    [InlineData(2, true, 9)]
    public void HealPulseUsesTheSelectedPartnerOrFoeAndRespectsPartnerProtection(int target, bool protect, byte pp)
    {
        var battle = new BattleState(new[]
        {
            Mon(1, MoveId.HealPulse), Mon(2, hp: 1, ability: 46),
            Mon(3, protect ? MoveId.Protect : MoveId.Withdraw, 1), Mon(4)
        });
        Assert.Equal(new[] { 1, 2, 3 }, battle.LegalDoublesTargets(0, MoveId.HealPulse));
        var random = new Sfc32Random(7);
        var turn = battle.ResolveDoublesTurn([new(0, MoveId.HealPulse, target), new(1, MoveId.Withdraw, 1),
            new(2, protect ? MoveId.Protect : MoveId.Withdraw, 2), new(3, MoveId.Withdraw, 3)], ref random);
        var action = turn.Actions.Single(result => result.Actor == 0).Result;
        Assert.Equal(protect, action.BlockedByProtection);
        Assert.Equal(pp, turn.Participants[0].Member.Moves[0].CurrentPp);
        Assert.Equal(protect ? 1 : 38, turn.Participants[target].Member.CurrentHp);
        int other = target == 1 ? 2 : 1;
        Assert.Equal(1, turn.Participants[other].Member.CurrentHp);
        if (protect)
            Assert.Null(action.Recovery);
        else
            Assert.Equal(new MoveRecovery067(target, 1, 38, 37, 37, "Recovered"), action.Recovery);
    }

    [Fact]
    public void SinglesTrainerDiscouragesHealingAnOpponentWithoutBanningTheMove()
    {
        var battle = Single(Mon(1, hp: 1), Mon(2, MoveId.HealPulse));
        var decision = new SourceBackedTrainerActionPolicy().Decide(battle);
        Assert.Equal(-10, decision.CandidateScores[MoveId.HealPulse]);
        Assert.Equal(MoveId.HealPulse, decision.Move);
    }

    [Theory]
    [InlineData(MoveId.MorningSun)]
    [InlineData(MoveId.Synthesis)]
    [InlineData(MoveId.Moonlight)]
    public void WeatherRecoveryUsesHalfHpInClearWeatherAndQuarterInEffectiveRain(MoveId move)
    {
        var player = Mon(1, move, 1);
        var rainyOpponent = Mon(2, ability: 2);
        var dry = Single(player, Mon(2));
        var wet = Single(player, rainyOpponent);
        var protectedFromWeather = Single(player with { Pokemon = player.Pokemon with { AbilityId = 13 } }, rainyOpponent);
        var dryRng = new Sfc32Random(17);
        var wetRng = new Sfc32Random(17);
        var suppressedRng = new Sfc32Random(17);

        Assert.True(wet.ResolveEntryEvents067(ref wetRng)!.Events.Single().RainStarted);
        Assert.True(protectedFromWeather.ResolveEntryEvents067(ref suppressedRng)!.Events.Single().RainStarted);
        dry.UseMove(move, dryRng);
        wet.UseMove(move, wetRng);
        protectedFromWeather.UseMove(move, suppressedRng);

        Assert.Equal(37, dry.PlayerHp);
        Assert.Equal(19, wet.PlayerHp);
        Assert.Equal(37, protectedFromWeather.PlayerHp);
        Assert.Equal(4, wet.PlayerPp[move]);
    }
    [Fact] public void DoublesRecoveryOwnsItsSelectedSelfAndReportsActualDelta()
    {
        var s=new BattleState(new[]{Mon(1),Mon(2),Mon(3,MoveId.Recover,1),Mon(4)});Assert.Equal(new[]{2},s.LegalDoublesTargets(2,MoveId.Recover));var rng=new Sfc32Random(1);var t=s.ResolveDoublesTurn([new(0,MoveId.Withdraw,0),new(1,MoveId.Withdraw,1),new(2,MoveId.Recover,2),new(3,MoveId.Withdraw,3)],ref rng);var action=t.Actions.Single(a=>a.Actor==2).Result;Assert.Equal(new MoveRecovery067(2,1,37,36,36,"Recovered"),action.Recovery);Assert.Equal(37,t.Participants[2].Member.CurrentHp);Assert.Equal(73,t.Participants[0].Member.CurrentHp);Assert.Equal(4,t.Participants[2].Member.Moves[0].CurrentPp);
    }
    [Fact] public void TauntReceivedAfterCommitCancelsRecoveryWithoutSpendingPp()
    {
        var s=Single(Mon(1,MoveId.Recover,1,species:SpeciesId.Mudkip),Mon(2,MoveId.Taunt));var rng=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.Recover,ref rng,MoveId.Taunt);Assert.True(t.Player.PreventedByTaunt);Assert.Null(t.Player.Recovery);Assert.Equal(1,s.PlayerHp);Assert.Equal(5,s.PlayerPp[MoveId.Recover]);
    }
    [Fact] public void AUserFaintedBeforeItsActionDoesNotRecoverOrSpendPp()
    {
        var s=Single(Mon(1,MoveId.Recover,1),Mon(2,MoveId.QuickAttack));var rng=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.Recover,ref rng,MoveId.QuickAttack);Assert.Equal(BattleStatus.Lost,t.Status);Assert.Equal(0,s.PlayerHp);Assert.Equal(5,s.PlayerPp[MoveId.Recover]);Assert.Null(t.Player.Recovery);
    }
    [Fact] public void ContactMoveEndUsesHealingUsersOwnAbilityAndKeepsItsEarlyDraw()
    {
        var s=Single(Mon(1,MoveId.Recover,1,9),Mon(2));var rng=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.Recover,ref rng,MoveId.Withdraw);var e=Assert.Single(t.Player.ContactReactions!);Assert.Equal((0,0),(e.Actor,e.Target));Assert.Equal("NoDamage",e.Reason);Assert.Equal(e.Before!.Value.Counter+1,e.After!.Value.Counter);Assert.Equal(37,s.PlayerHp);
        var ordinary=Single(Mon(1,MoveId.Recover,1),Mon(2,ability:9));var original=new Sfc32Random(1);Assert.Equal(original.State,ordinary.UseMove(MoveId.Recover,original).RandomState);
    }
    [Theory][InlineData(100)][InlineData(158)][InlineData(205)][InlineData(298)]
    public void UnreviewedOrderAbilityRejectsBeforeRngPpOrHpMutation(ushort ability)
    {
        var s=new BattleState(new[]{Mon(1,MoveId.Recover,1,ability),Mon(2),Mon(3),Mon(4)});var rng=new Sfc32Random(1);var before=rng.Capture();var state=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.ResolveDoublesTurn([new(0,MoveId.Recover,0),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng));Assert.Equal(before,rng.Capture());Assert.Equal(state,JsonSerializer.Serialize(s.ParticipantSnapshots()));
    }
}

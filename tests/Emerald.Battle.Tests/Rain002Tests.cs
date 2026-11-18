using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class Rain002Tests
{
    private static PartyPokemon Member(uint id, byte level, ushort ability, MoveId[] moves,
        ushort? hp = null, PrimaryStatusCondition condition = PrimaryStatusCondition.None)
    {
        var mon = new PersistentPokemon(SpeciesId.Zigzagoon, level, ExperienceTables.MediumFast(level),
            NatureId.Hardy, new(29,31,31,31,31,31), new(), ability);
        return PartyPokemon.Create(id, mon,
            moves.Select(m => new MoveState((int)m, MoveCatalog.Get(m).Pp, MoveCatalog.Get(m).Pp)),
            status:new(condition,0), currentHp:hp);
    }

    private static BattleState Singles(PartyPokemon player, PartyPokemon opponent)
    {
        var battle = new BattleState(player.Pokemon, opponent.Pokemon,
            player.Moves.Select(m => (MoveId)m.MoveId), opponent.Moves.Select(m => (MoveId)m.MoveId),
            deferVictoryRewards:true);
        battle.SwitchPlayer(player);
        battle.SwitchOpponent(opponent);
        return battle;
    }

    [Theory]
    [InlineData(MoveId.WaterGun, false, 21)]
    [InlineData(MoveId.WaterGun, true, 31)]
    [InlineData(MoveId.Ember, false, 7)]
    [InlineData(MoveId.Ember, true, 10)]
    public void WeatherModifierIsAfterSpreadAndBeforeCritical(MoveId move, bool critical, uint expected)
    {
        // Base 19 -> spread 14 -> rain 21 (Water) or 7 (Fire) -> critical if any.
        var result = DamageCalculator.CalculateRaw(50,100,100,MoveCatalog.Get(move),
            critical,stab:false,typeMultiplier:1,randomize:false,presentTargets:2,rain:true);
        Assert.Equal(expected,result.Damage);
    }

    [Fact]
    public void RepeatingRainDanceConsumesPressurePpWithoutResettingWeatherOrAddingDraws()
    {
        var battle = Singles(Member(1,40,0,[MoveId.RainDance,MoveId.Withdraw]),
            Member(2,42,46,[MoveId.Withdraw]));
        var random = new Sfc32Random(1);
        var first = battle.ResolveTurn(MoveId.RainDance,ref random,MoveId.Withdraw);
        Assert.True(first.Player.RainStarted);
        Assert.Equal(new RainEndTurn067(5,4,null),first.RainEndTurn);
        Assert.Equal((byte)3,battle.PlayerPp[MoveId.RainDance]);
        Assert.Equal(21u,random.Capture().Counter); // tie, 2 prep, next tie

        var repeat = battle.ResolveTurn(MoveId.RainDance,ref random,MoveId.Withdraw);
        Assert.False(repeat.Player.RainStarted);
        Assert.Equal(new RainEndTurn067(4,3,null),repeat.RainEndTurn);
        Assert.Equal((byte)1,battle.PlayerPp[MoveId.RainDance]);
        Assert.Equal(24u,random.Capture().Counter);
        for(int before=3;before>0;before--)
            Assert.Equal(new RainEndTurn067((byte)before,(byte)(before-1),null),
                battle.ResolveTurn(MoveId.Withdraw,ref random,MoveId.Withdraw).RainEndTurn);
        Assert.Null(battle.ResolveTurn(MoveId.Withdraw,ref random,MoveId.Withdraw).RainEndTurn);
    }

    [Fact]
    public void DrizzleUsesEntryWithoutRngAndRainDishOccursBeforeAquaRingAndPoison()
    {
        var battle = Singles(Member(1,58,44,[MoveId.AquaRing,MoveId.Withdraw],
                hp:12,condition:PrimaryStatusCondition.Poison),
            Member(2,40,2,[MoveId.Withdraw]));
        var random = new Sfc32Random(1);
        var before = random.Capture();
        var entry = battle.ResolveEntryEvents067(ref random);
        var drizzle = Assert.Single(entry!.Events);
        Assert.True(drizzle.RainStarted);
        Assert.Equal(1,drizzle.Actor);
        Assert.Equal((ushort)2,drizzle.Ability);
        Assert.Equal(before,random.Capture());
        Assert.Equal((byte)5,battle.RainTurns);

        var turn = battle.ResolveTurn(MoveId.AquaRing,ref random,MoveId.Withdraw);
        var dish = Assert.Single(turn.RainEndTurn!.Recoveries!);
        Assert.Equal(new MoveRecovery067(0,12,20,8,8,"RainDish"),dish);
        Assert.Equal(new MoveRecovery067(0,20,28,8,8,"AquaRing"),Assert.Single(turn.AquaRingRecovery!));
        Assert.Equal((ushort)12,turn.PlayerHp);
        for(int i=0;i<3;i++)
            Assert.Equal((ushort)12,battle.ResolveTurn(MoveId.Withdraw,ref random,MoveId.Withdraw).PlayerHp);
        var dry = battle.ResolveTurn(MoveId.Withdraw,ref random,MoveId.Withdraw);
        Assert.Equal(new RainEndTurn067(1,0,null),dry.RainEndTurn);
        Assert.Equal((ushort)4,dry.PlayerHp);
    }

    [Theory]
    [InlineData(13)]
    [InlineData(76)]
    public void WeatherSuppressorLeavesTimerRunningAndSwiftSwimStartsWhenItLeaves(ushort suppressor)
    {
        var player = Member(1,20,33,[MoveId.RainDance,MoveId.Withdraw]);
        var foe = Member(2,32,suppressor,[MoveId.Withdraw]);
        var battle = Singles(player,foe);
        var random = new Sfc32Random(5);
        var first = battle.ResolveTurn(MoveId.RainDance,ref random,MoveId.Withdraw);
        Assert.True(first.Player.RainStarted);
        Assert.Equal(new[] { false,true },first.PlayerActionOrder003);
        var suppressed = battle.ResolveTurn(MoveId.Withdraw,ref random,MoveId.Withdraw);
        Assert.Equal(new[] { false,true },suppressed.PlayerActionOrder003);
        Assert.Equal((byte)3,battle.RainTurns);

        battle.SwitchOpponent(Member(3,32,0,[MoveId.Withdraw]));
        var active = battle.ResolveTurn(MoveId.Withdraw,ref random,MoveId.Withdraw);
        Assert.Equal(new[] { true,false },active.PlayerActionOrder003);
        Assert.Equal((byte)2,battle.RainTurns);
    }

    [Fact]
    public void DoublesFieldMoveChecksBothOpposingPressureHoldersAndSharesTimer()
    {
        var battle = new BattleState([Member(1,58,0,[MoveId.RainDance]),
            Member(2,42,46,[MoveId.Withdraw]),Member(3,31,0,[MoveId.Withdraw]),Member(4,38,46,[MoveId.Withdraw])]);
        Assert.Equal(new[] { 0 },battle.LegalDoublesTargets(0,MoveId.RainDance));
        var random = new Sfc32Random(3);
        var result = battle.ResolveDoublesTurn(
            [new(0,MoveId.RainDance,0),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],
            ref random);
        Assert.True(Assert.Single(result.Actions,action=>action.Actor==0).Result.RainStarted);
        Assert.Equal((byte)2,Assert.Single(result.Participants[0].Member.Moves).CurrentPp);
        Assert.Equal(new RainEndTurn067(5,4,null),result.RainEndTurn);
        Assert.Equal(23u,random.Capture().Counter);
    }

    [Fact]
    public void EntryRainReachesActualDamageWithoutChangingTheRngPrefix()
    {
        var player = Member(1,40,0,[MoveId.WaterGun]);
        var wetFoe = Member(2,58,2,[MoveId.FocusEnergy]);
        var dryFoe = wetFoe with { Pokemon = wetFoe.Pokemon with { AbilityId = 0 } };
        var wet = Singles(player,wetFoe);
        var dry = Singles(player,dryFoe);
        var wetRandom = new Sfc32Random(1);
        var dryRandom = wetRandom;
        Assert.Equal((ushort)41,player.Pokemon.CalculateStats().SpecialAttack);
        Assert.Equal((ushort)70,wetFoe.Pokemon.CalculateStats().SpecialDefense);

        var wetTurn = wet.ResolveTurn(MoveId.WaterGun,ref wetRandom,MoveId.FocusEnergy);
        var dryTurn = dry.ResolveTurn(MoveId.WaterGun,ref dryRandom,MoveId.FocusEnergy);
        Assert.Equal(13u,wetTurn.Player.Damage!.Value.Damage); // floor(15 * 90 / 100)
        Assert.Equal(9u,dryTurn.Player.Damage!.Value.Damage); // floor(10 * 90 / 100)
        Assert.Equal(wetRandom.Capture(),dryRandom.Capture());
    }

    [Fact]
    public void OpeningDrizzleChangesSwiftSwimOrderBeforeTheFirstDoublesTurn()
    {
        var battle = new BattleState([Member(1,20,33,[MoveId.Withdraw]),Member(2,32,0,[MoveId.Withdraw]),
            Member(3,30,0,[MoveId.Withdraw]),Member(4,58,2,[MoveId.Withdraw])]);
        var random = new Sfc32Random(3);
        var actions = Enumerable.Range(0,4).Select(id=>new DoublesMoveChoice067(id,MoveId.Withdraw,id)).ToArray();

        var turn = battle.ResolveDoublesTurn(actions,ref random);
        Assert.Equal(new[] { 3,0,1,2 },turn.Actions.Select(action=>action.Actor));
        Assert.True(Assert.Single(battle.LastEntryPhase067!.Events).RainStarted);
        Assert.Equal(new RainEndTurn067(5,4,null),turn.RainEndTurn);
    }

    [Fact]
    public void HydrationCuresBeforePoisonDamageWithNoRngDraw()
    {
        var player = Member(1, 40, 0, [MoveId.RainDance]);
        var foe = Member(2, 42, BattleState.HydrationAbility067, [MoveId.Withdraw],
            condition: PrimaryStatusCondition.Poison);
        var battle = Singles(player, foe);
        var comparison = Singles(player, foe with { Pokemon = foe.Pokemon with { AbilityId = 0 } });
        var random = new Sfc32Random(3);
        var comparisonRandom = random;
        var turn = battle.ResolveTurn(MoveId.RainDance, ref random, MoveId.Withdraw);
        var control = comparison.ResolveTurn(MoveId.RainDance, ref comparisonRandom, MoveId.Withdraw);

        var cure = Assert.Single(turn.EndTurnAbilities106!);
        Assert.Equal(BattleState.HydrationAbility067, cure.Ability);
        Assert.Equal(1, cure.Actor);
        Assert.Equal(PrimaryStatusCondition.Poison, cure.Check.Before.Condition);
        Assert.Equal(PrimaryStatusCondition.None, battle.OpponentPersistentStatus.Condition);
        Assert.Null(cure.Check.Roll16);
        Assert.Equal(cure.Check.RandomBefore, cure.Check.RandomAfter);
        Assert.Equal(comparisonRandom.Capture(), random.Capture());
        Assert.Equal(foe.MaxHp, turn.OpponentHp);
        Assert.True(control.OpponentHp < turn.OpponentHp);
    }

    [Fact]
    public void HydrationDoesNotCureDuringSuppressedRainOrAfterExpiration()
    {
        var foe = Member(2, 42, BattleState.HydrationAbility067, [MoveId.Withdraw],
            condition: PrimaryStatusCondition.Paralysis);
        var battle = Singles(Member(1, 40, 13, [MoveId.RainDance, MoveId.Withdraw]), foe);
        var random = new Sfc32Random(7);
        Assert.Null(battle.ResolveTurn(MoveId.RainDance, ref random, MoveId.Withdraw).EndTurnAbilities106);
        for (int tick = 0; tick < 3; tick++)
            Assert.Null(battle.ResolveTurn(MoveId.Withdraw, ref random, MoveId.Withdraw).EndTurnAbilities106);
        battle.SwitchPlayer(Member(3, 40, 0, [MoveId.Withdraw]));
        var ended = battle.ResolveTurn(MoveId.Withdraw, ref random, MoveId.Withdraw);
        Assert.Equal(new RainEndTurn067(1, 0, null), ended.RainEndTurn);
        Assert.Null(ended.EndTurnAbilities106);
        Assert.Equal(PrimaryStatusCondition.Paralysis, battle.OpponentPersistentStatus.Condition);
    }
}

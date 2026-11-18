using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class ShedSkin106Tests
{
    private static PartyPokemon Member(uint id, byte level = 20, ushort ability = 61,
        PrimaryStatusCondition status = PrimaryStatusCondition.Poison, ushort? hp = null,
        MoveId move = MoveId.Harden)
    {
        var mon = new PersistentPokemon((SpeciesId)266, level,
            ExperienceTables.For(GrowthRate.MediumFast, level), NatureId.Hardy,
            IndividualValues.Max, new(), ability);
        return PartyPokemon.Create(id, mon, [new((int)move, MoveCatalog.Get(move).Pp, MoveCatalog.Get(move).Pp)],
            status: new(status, status == PrimaryStatusCondition.ToxicPoison ? (byte)8 : (byte)0,
                status == PrimaryStatusCondition.Sleep ? (byte)3 : (byte)0), currentHp: hp);
    }

    private static BattleState Singles(PartyPokemon player, PartyPokemon? opponent = null)
    {
        opponent ??= Member(2, ability: 0, status: PrimaryStatusCondition.None);
        var battle = new BattleState(player.Pokemon, opponent.Pokemon,
            player.Moves.Select(m => (MoveId)m.MoveId), opponent.Moves.Select(m => (MoveId)m.MoveId), deferVictoryRewards: true);
        battle.SwitchPlayer(player);
        battle.SwitchOpponent(opponent);
        return battle;
    }

    [Theory]
    [InlineData(43690, false)]
    [InlineData(43691, true)]
    [InlineData(65535, true)]
    public void NativeWeightedBucketHasExactBoundary(ushort value, bool expected) =>
        Assert.Equal(expected, SourceShedSkinRules106.Activates(value));

    [Fact]
    public void EntireU16DomainContainsExactly21845SuccessfulValues() =>
        Assert.Equal(21845, Enumerable.Range(0, 65536).Count(value => SourceShedSkinRules106.Activates((ushort)value)));

    [Theory]
    [InlineData(0u, 14464, false)]
    [InlineData(1u, 28350, false)]
    [InlineData(2u, 52527, true)]
    [InlineData(6u, 65005, true)]
    [InlineData(8u, 59498, true)]
    public void IndependentStaticSfcVectorsConsumeOneDraw(uint seed, ushort expected, bool cured)
    {
        var random = new Sfc32Random(seed);
        var before = random.Capture();
        var check = Assert.IsType<EndTurnStatusCheck106>(SourceShedSkinRules106.Check(24, 61,
            new(PrimaryStatusCondition.ToxicPoison, 8, 0), ref random));
        Assert.Equal(expected, check.Roll16);
        Assert.Equal(cured, check.Cured);
        Assert.Equal(before, check.RandomBefore);
        Assert.Equal(before.Counter + 1, random.Capture().Counter);
        Assert.Equal(random.Capture(), check.RandomAfter);
        Assert.Equal(cured ? new(PrimaryStatusCondition.None, 0, 0) : new PersistentStatus(PrimaryStatusCondition.ToxicPoison, 8, 0), check.After);
    }

    [Theory]
    [InlineData(0, 61, PrimaryStatusCondition.Poison)]
    [InlineData(24, 0, PrimaryStatusCondition.Poison)]
    [InlineData(24, 61, PrimaryStatusCondition.None)]
    public void IneligibleOrSuppressedUsersConsumeNothing(ushort hp, ushort ability, PrimaryStatusCondition condition)
    {
        var random = new Sfc32Random(2);
        var before = random.Capture();
        Assert.Null(SourceShedSkinRules106.Check(hp, ability, new(condition, 0, 0), ref random));
        Assert.Equal(before, random.Capture());
    }

    [Theory]
    [InlineData(PrimaryStatusCondition.Poison)]
    [InlineData(PrimaryStatusCondition.ToxicPoison)]
    [InlineData(PrimaryStatusCondition.Burn)]
    [InlineData(PrimaryStatusCondition.Sleep)]
    [InlineData(PrimaryStatusCondition.Paralysis)]
    [InlineData(PrimaryStatusCondition.Freeze)]
    public void AllRepresentedPrimaryConditionsCureWithoutChangingOtherState(PrimaryStatusCondition condition)
    {
        var random = new Sfc32Random(2);
        var status = new PersistentStatus(condition, condition == PrimaryStatusCondition.ToxicPoison ? (byte)15 : (byte)0,
            condition == PrimaryStatusCondition.Sleep ? (byte)3 : (byte)0);
        var check = SourceShedSkinRules106.Check(24, 61, status, ref random)!;
        Assert.True(check.Cured);
        Assert.Equal(new PersistentStatus(PrimaryStatusCondition.None, 0, 0), check.After);
        Assert.Equal(status, check.Before);
    }

    [Fact]
    public void CurePrecedesAquaRingAndPoisonAndCanSaveAOneHpUser()
    {
        for (uint seed = 0; seed < 32; seed++)
        {
            var battle = Singles(Member(1, hp: 1, move: MoveId.AquaRing));
            var random = new Sfc32Random(seed);
            var turn = battle.ResolveTurn(MoveId.AquaRing, ref random, MoveId.Harden);
            var check = Assert.Single(turn.EndTurnAbilities106!);
            Assert.Equal(0, check.Actor);
            Assert.Equal(check.Check.RandomAfter, random.Capture());
            if (!check.Check.Cured) continue;
            Assert.Equal(PrimaryStatusCondition.None, battle.PlayerStatus.Condition);
            Assert.Equal(0, battle.PlayerStatus.ToxicCounter);
            Assert.Equal(0, battle.PlayerStatus.SleepTurns);
            var heal = Assert.Single(turn.AquaRingRecovery!);
            Assert.Equal((ushort)1, heal.HpBefore);
            Assert.Equal(heal.HpAfter, battle.PlayerHp);
            Assert.True(battle.PlayerHp > 0);
            var saved = battle.ParticipantSnapshots()[0].Member;
            Assert.Equal(PrimaryStatusCondition.None, saved.Status.Condition);
            var phase = random.Capture();
            // Refresh/export has no RNG ownership and cannot reroll the cure.
            _ = battle.ParticipantSnapshots();
            Assert.Equal(phase, random.Capture());
            return;
        }
        Assert.Fail("No source-success seed in the declared bounded fixture set.");
    }

    [Fact]
    public void FailedCureKeepsToxicEscalationAndEndTurnDamage()
    {
        for (uint seed = 0; seed < 32; seed++)
        {
            var battle = Singles(Member(1, status: PrimaryStatusCondition.ToxicPoison));
            var random = new Sfc32Random(seed);
            var turn = battle.ResolveTurn(MoveId.Harden, ref random, MoveId.Harden);
            var check = Assert.Single(turn.EndTurnAbilities106!);
            if (check.Check.Cured) continue;
            Assert.Equal(PrimaryStatusCondition.ToxicPoison, battle.PlayerStatus.Condition);
            Assert.Equal(1, battle.PlayerStatus.ToxicCounter); // RestoreOnEntry resets its battle counter.
            Assert.Equal(battle.Player.CalculateStats().Hp - Math.Max(1, battle.Player.CalculateStats().Hp / 16), battle.PlayerHp);
            return;
        }
        Assert.Fail("No source-failure seed in the declared bounded fixture set.");
    }

    [Fact]
    public void SinglesAndDoublesUseStableSpeedOrderAndChainEveryCheckRng()
    {
        var single = Singles(Member(1, 20), Member(2, 30));
        var random = new Sfc32Random(6);
        var turn = single.ResolveTurn(MoveId.Harden, ref random, MoveId.Harden);
        var singles = Assert.IsAssignableFrom<IReadOnlyList<EndTurnAbility106>>(turn.EndTurnAbilities106);
        Assert.Equal(new[] { 1, 0 }, singles.Select(item => item.Actor));
        Assert.Equal(singles[0].Check.RandomAfter, singles[1].Check.RandomBefore);

        var battle = new BattleState(new[] { Member(1), Member(2), Member(3), Member(4) });
        var result = battle.ResolveDoublesTurn(Enumerable.Range(0, 4)
            .Select(id => new DoublesMoveChoice067(id, MoveId.Harden, id)).ToArray(), ref random);
        var doubles = Assert.IsAssignableFrom<IReadOnlyList<EndTurnAbility106>>(result.EndTurnAbilities106);
        Assert.Equal(new[] { 0, 1, 2, 3 }, doubles.Select(item => item.Actor));
        for (int i = 1; i < 4; i++)
            Assert.Equal(doubles[i - 1].Check.RandomAfter, doubles[i].Check.RandomBefore);
        Assert.Equal(doubles[^1].Check.RandomAfter, random.Capture());
        Assert.Equal(4, battle.ParticipantSnapshots().Count);
    }

    [Fact]
    public void NonMoveResponseSharesPhaseAndTerminalTurnsDoNotRoll()
    {
        var battle = Singles(Member(1));
        var random = new Sfc32Random(2);
        var turn = battle.ResolveOpponentResponse(MoveId.Harden, ref random);
        Assert.Single(turn.EndTurnAbilities106!);

        var terminal = Singles(Member(1, 50, move: MoveId.Tackle), Member(2, 3, hp: 1));
        var result = terminal.ResolveTurn(MoveId.Tackle, ref random, MoveId.Harden);
        Assert.Equal(BattleStatus.Won, result.Status);
        Assert.Null(result.EndTurnAbilities106);
    }

    [Fact]
    public void GasContextIsRejectedBeforeAnyStateOrRngCommits()
    {
        var own = Member(1);
        var foe = Member(2, ability: 256);
        var battle = new BattleState(own.Pokemon, foe.Pokemon, [MoveId.Harden], [MoveId.Harden]);
        var random = new Sfc32Random(2);
        var before = random.Capture();
        string members = System.Text.Json.JsonSerializer.Serialize(battle.ParticipantSnapshots());
        Assert.Throws<NotSupportedException>(() => battle.ResolveTurn(MoveId.Harden, ref random, MoveId.Harden));
        Assert.Equal(before, random.Capture());
        Assert.Equal(members, System.Text.Json.JsonSerializer.Serialize(battle.ParticipantSnapshots()));
    }

    [Fact]
    public void OneHpPoisonedUserLivesOnSuccessAndFaintsOnFailure()
    {
        bool success = false, failure = false;
        for (uint seed = 0; seed < 32 && !(success && failure); seed++)
        {
            var battle = Singles(Member(1, hp: 1));
            var random = new Sfc32Random(seed);
            var turn = battle.ResolveTurn(MoveId.Harden, ref random, MoveId.Harden);
            var check = Assert.Single(turn.EndTurnAbilities106!);
            if (check.Check.Cured)
            {
                success = true;
                Assert.Equal((ushort)1, battle.PlayerHp);
                Assert.Equal(BattleStatus.AwaitingAction, turn.Status);
            }
            else
            {
                failure = true;
                Assert.Equal((ushort)0, battle.PlayerHp);
                Assert.Equal(BattleStatus.Lost, turn.Status);
            }
        }
        Assert.True(success && failure);
    }

    [Fact]
    public void ANewlySwitchedInCocoonCanCureButTheReserveNeverRolls()
    {
        for (uint seed = 0; seed < 32; seed++)
        {
            var own = Member(1, status: PrimaryStatusCondition.None);
            var incoming = Member(2);
            var untouched = Member(3);
            var party = new PartyState([own, incoming, untouched]);
            party.SelectActive(0);
            var foe = Member(4, ability: 0, status: PrimaryStatusCondition.None);
            var session = new PartyBattleSession(party, foe.Pokemon, [MoveId.Harden], deferVictoryRewards: true);
            var random = new Sfc32Random(seed);
            var turn = session.SwitchActive(1, ref random);
            var check = Assert.Single(turn.EndTurnAbilities106!);
            Assert.Equal(0, check.Actor);
            Assert.Same(untouched, party.Slots[2]);
            Assert.Equal(PrimaryStatusCondition.Poison, party.Slots[2]!.Status.Condition);
            if (!check.Check.Cured) continue;
            Assert.Equal(PrimaryStatusCondition.None, party.Slots[1]!.Status.Condition);
            Assert.Equal(incoming.Personality, party.Slots[1]!.Personality);
            Assert.Equal(1, party.ActiveSlot);
            Assert.Same(party, session.Party);
            return;
        }
        Assert.Fail("No source-success fixture seed.");
    }

    [Fact]
    public void TraceCanBorrowShedSkinWithoutChangingItsOwnedAbilitySlot()
    {
        for (uint seed = 0; seed < 32; seed++)
        {
            var data = SpeciesCatalog.Get(SpeciesId.Ralts);
            var mon = new PersistentPokemon(SpeciesId.Ralts, 20, ExperienceTables.For(data.GrowthRate, 20),
                NatureId.Hardy, IndividualValues.Max, new(), 36);
            var tracer = PartyPokemon.Create(1, mon, [new(106, 30, 30)],
                status: new(PrimaryStatusCondition.Poison, 0, 0)) with { AbilitySlot105 = 1 };
            var party = new PartyState([tracer]); party.SelectActive(0);
            var foe = Member(2, status: PrimaryStatusCondition.None);
            var session = new PartyBattleSession(party, foe.Pokemon, [MoveId.Harden], deferVictoryRewards: true);
            var random = new Sfc32Random(seed);
            var turn = session.ResolveTurn(MoveId.Harden, ref random, MoveId.Harden);
            var check = Assert.Single(turn.EndTurnAbilities106!);
            Assert.Equal((ushort)61, session.Battle.Player.AbilityId);
            Assert.Equal((ushort)36, party.Active!.Pokemon.AbilityId);
            Assert.Equal((byte)1, party.Active.AbilitySlot105);
            if (!check.Check.Cured) continue;
            Assert.Equal(PrimaryStatusCondition.None, party.Active.Status.Condition);
            return;
        }
        Assert.Fail("No source-success Trace fixture seed.");
    }
}

using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class PursuitTests
{
    private static PartyPokemon Member(uint personality, SpeciesId species, byte level, MoveId move,
        ushort ability = 0, ushort? hp = null)
    {
        var pokemon = new PersistentPokemon(species, level,
            ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, level),
            NatureId.Hardy, IndividualValues.Max, new(), ability);
        var pp = MoveCatalog.Get(move).Pp;
        return PartyPokemon.Create(personality, pokemon, [new MoveState((int)move, pp, pp)], currentHp: hp);
    }

    [Fact]
    public void TreeckoLearnsNormalPursuitAndTheStandardDamagePathUsesItsBasePower()
    {
        var row = MoveCatalog.Get(MoveId.Pursuit);
        Assert.Equal((40, 100, 20, PokemonType.Dark, MoveCategory.Physical),
            ((int)row.Power, (int)row.Accuracy, (int)row.Pp, row.Type, row.Category));
        Assert.Equal(16, SourceProgressionRules067.Learnset(SpeciesId.Treecko)
            .Single(entry => entry.Move == MoveId.Pursuit).Level);

        var player = Member(1, SpeciesId.Treecko, 16, MoveId.Pursuit);
        var foe = Member(2, SpeciesId.Mudkip, 16, MoveId.FocusEnergy);
        var battle = new BattleState(player.Pokemon, foe.Pokemon, [MoveId.Pursuit], [MoveId.FocusEnergy]);
        var random = new Sfc32Random(24);
        var turn = battle.ResolveTurn(MoveId.Pursuit, ref random, MoveId.FocusEnergy);

        Assert.Null(turn.Player.SwitchInterception);
        Assert.Equal(19, battle.PlayerPp[MoveId.Pursuit]);
        VerifyDamage(turn.Player, player.Pokemon, foe.Pokemon, 40);
    }

    [Fact]
    public void WildInterceptionIgnoresAccuracyAndHitsOutgoingPressureBeforeLoadingTheReserve()
    {
        var active = Member(1, SpeciesId.Mudkip, 18, MoveId.Tackle, ability: 46);
        var reserve = Member(2, SpeciesId.Torchic, 18, MoveId.Growl);
        var attacker = Member(3, SpeciesId.Treecko, 16, MoveId.Pursuit);
        var party = new PartyState([active, reserve]);
        party.SelectActive(0);
        var session = new PartyBattleSession(party, attacker.Pokemon, [MoveId.Pursuit]);
        session.Battle.OpponentAccuracyStages[AccuracyStat.Accuracy] = 0;
        session.Battle.PlayerAccuracyStages[AccuracyStat.Evasion] = 12;
        var random = new Sfc32Random(32);

        var turn = session.SwitchActive(1, ref random);

        VerifyDamage(turn.Opponent, attacker.Pokemon, active.Pokemon, 80);
        Assert.Equal(0, turn.Opponent.Accuracy!.Value.Roll);
        Assert.Equal(100, turn.Opponent.Accuracy.Value.EffectiveAccuracy);
        Assert.Equal(turn.Opponent.Accuracy.Value.RandomState, AsTuple(turn.Opponent.Critical!.Value.Before));
        Assert.Equal(18, session.Battle.OpponentPp[MoveId.Pursuit]);
        Assert.Equal(1, session.ActiveSlot);
        var saved = session.Party;
        var outgoingHp = saved.Slots[0]!.CurrentHp;
        Assert.InRange(outgoingHp, 1, active.CurrentHp - 1);
        Assert.Equal(new PursuitInterception(0, outgoingHp, attacker.CurrentHp), turn.Opponent.SwitchInterception);
        Assert.Equal(reserve.CurrentHp, saved.Slots[1]!.CurrentHp);
        Assert.Equal(reserve.CurrentHp, turn.PlayerHp);
    }

    [Fact]
    public void WildKnockoutAbortsTheVoluntarySwitchAndRequiresASeparateForcedChoice()
    {
        var active = Member(1, SpeciesId.Mudkip, 16, MoveId.Tackle, hp: 1);
        var reserve = Member(2, SpeciesId.Torchic, 16, MoveId.Tackle);
        var party = new PartyState([active, reserve]);
        party.SelectActive(0);
        var session = new PartyBattleSession(party, Member(3, SpeciesId.Treecko, 16, MoveId.Pursuit).Pokemon,
            [MoveId.Pursuit]);
        var random = new Sfc32Random(16);

        var turn = session.SwitchActive(1, ref random);

        Assert.Equal(BattleStatus.Lost, turn.Status);
        Assert.Equal(0, turn.Opponent.SwitchInterception!.TargetHp);
        Assert.Equal(0, session.ActiveSlot);
        Assert.Equal(PartyBattlePhase.AwaitingForcedSwitch, session.Phase);
        Assert.Equal(reserve, session.Party.Slots[1]);
        var afterHit = random.Capture();

        session.ForceSwitch(1);

        Assert.Equal(1, session.ActiveSlot);
        Assert.Equal(19, session.Battle.OpponentPp[MoveId.Pursuit]);
        Assert.Equal(afterHit, random.Capture());
    }

    [Fact]
    public void FlinchingPursuerSpendsNoPpAndTheSwitchStillCompletes()
    {
        var party = new PartyState([Member(1, SpeciesId.Torchic, 16, MoveId.Growl),
            Member(2, SpeciesId.Mudkip, 16, MoveId.Tackle)]);
        party.SelectActive(0);
        var session = new PartyBattleSession(party, Member(3, SpeciesId.Treecko, 16, MoveId.Pursuit).Pokemon,
            [MoveId.Pursuit]);
        session.Battle.OpponentVolatile.TryApplyFlinch(false);
        var random = new Sfc32Random(29);

        var turn = session.SwitchActive(1, ref random);

        Assert.True(turn.Opponent.PreventedByFlinch);
        Assert.False(turn.Opponent.Executed);
        Assert.Null(turn.Opponent.Damage);
        Assert.Equal(20, session.Battle.OpponentPp[MoveId.Pursuit]);
        Assert.Equal(1, session.ActiveSlot);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrainerSideUsesTheSameInterceptionAndDoesNotSpendTheReserveAction(bool knockout)
    {
        var player = Member(10, SpeciesId.Duskull, 30, MoveId.Pursuit);
        var outgoing = Member(20, SpeciesId.Zigzagoon, 30, MoveId.Tackle, hp: knockout ? (ushort)1 : null);
        var incoming = Member(21, SpeciesId.Taillow, 30, MoveId.Peck);
        var team = new PartyState([player]);
        var foes = new PartyState([outgoing, incoming]);
        team.SelectActive(0);
        foes.SelectActive(0);
        var random = new Sfc32Random(5);
        var projection = new TrainerPartyProjection(foes, random.Capture(), random.Capture(), "Directed switch test");
        var session = new TrainerBattleSession(team, projection,
            new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove, sourceCheckBadMoveV2: true));
        session.PrepareEntryEvents109(ref random);

        var turn = session.ResolveTurn(MoveId.Pursuit, ref random);

        VerifyDamage(turn.Player, player.Pokemon, outgoing.Pokemon, 80);
        Assert.Equal(1, turn.Player.SwitchInterception!.Target);
        Assert.Equal(turn.Player.SwitchInterception.TargetHp == 0, knockout);
        Assert.False(turn.Opponent.Executed);
        Assert.Equal(19, session.PlayerParty.Active!.Moves.Single().CurrentPp);
        Assert.Equal(35, session.TrainerParty.Slots[0]!.Moves.Single().CurrentPp);
        Assert.Equal(incoming.CurrentHp, session.TrainerParty.Slots[1]!.CurrentHp);
        Assert.Equal(!knockout, session.LastTrainerSwitch002 is not null);
        if (knockout)
            Assert.Equal(BattleStatus.Won, turn.Status);
        else
            Assert.Equal(1, session.TrainerActiveSlot);
    }

    [Fact]
    public void DoublesInterceptsTheFirstDepartingFoeInTurnOrderOnlyOncePerAttacker()
    {
        var partner = Member(3, SpeciesId.Mudkip, 37, MoveId.FocusEnergy);
        var fast = Member(4, SpeciesId.Treecko, 24, MoveId.Pursuit);
        var slow = Member(2, SpeciesId.Treecko, 16, MoveId.Pursuit);
        var outgoing = Member(1, SpeciesId.Mudkip, 42, MoveId.Tackle);
        var reserve = Member(5, SpeciesId.Wurmple, 14, MoveId.Tackle);
        var battle = new BattleState([outgoing, slow, partner, fast], playerReserves: [reserve]);
        var random = new Sfc32Random(119);

        var turn = battle.ResolveDoublesTurn([new(1, MoveId.Pursuit, 2), new(2, MoveId.FocusEnergy, 2),
            new(3, MoveId.Pursuit, 2)], ref random, [new(0, reserve.Personality)]);

        var intercepted = turn.Actions.Where(a => a.Result.SwitchInterception is not null).ToArray();
        Assert.Equal(new[] { 3, 1 }, intercepted.Select(a => a.Actor));
        Assert.All(intercepted, action =>
        {
            Assert.Equal(2, action.SelectedTarget);
            Assert.Equal(0, action.ActualTarget);
        });
        Assert.Equal(3, turn.Actions.Count);
        Assert.Equal(intercepted.Last().Result.SwitchInterception!.TargetHp, Assert.Single(turn.Switches!).Outgoing.CurrentHp);
    }

    private static void VerifyDamage(ActionResult actual, PersistentPokemon attacker, PersistentPokemon target,
        ushort basePower)
    {
        var critical = actual.Critical!.Value;
        var expectedRandom = new Sfc32Random(0);
        expectedRandom.Restore(critical.After);
        var expected = DamageCalculator.Calculate(new(attacker, target, MoveId.Pursuit, critical.IsCritical,
            PowerOverride: basePower), random: expectedRandom);
        // A lethal hit can advance the survival check after the damage roll.
        Assert.Equal(expected, actual.Damage!.Value with { RandomState = expected.RandomState });
    }

    private static (uint, uint, uint, uint) AsTuple(Sfc32State state)
        => (state.A, state.B, state.C, state.Counter);
}

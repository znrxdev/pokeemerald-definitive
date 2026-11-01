using Emerald.Core;
using System.Text.Json;

namespace Emerald.Battle.Tests;

/// <summary>
/// Permanent witnesses from the M91 parity audit. Expected arithmetic below is
/// independent integer evaluation of the reviewed native stat/damage phases;
/// a rejected command must preserve the complete observable transaction.
/// </summary>
public sealed class SemanticBoundary092Tests
{
    private static PersistentPokemon Mon(ushort ability = 0)
        => new(SpeciesId.Mudkip, 30, ExperienceTables.For(SpeciesCatalog.Get(SpeciesId.Mudkip).GrowthRate, 30),
            NatureId.Hardy, IndividualValues.Max, new(), ability);

    private static PartyPokemon Member(uint identity, MoveId move = MoveId.Withdraw, ushort ability = 0,
        PersistentStatus status = default, ushort? hp = null)
    {
        var data = MoveCatalog.Get(move);
        return PartyPokemon.Create(identity, Mon(ability), [new((int)move, data.Pp, data.Pp)], status, hp);
    }

    private static string Snapshot(BattleState battle) => JsonSerializer.Serialize(new
    {
        Participants = battle.ParticipantSnapshots(), battle.Status, battle.CurrentTurnTieIndex,
        battle.NextTurnTieIndex, battle.LastOrderPreparation, battle.RequiresEntryEvents067,
        battle.LastEntryPhase067, battle.HasSuspendedDoublesTurn067, battle.ExperienceGained,
        battle.LevelUpOccurred, battle.LastMessage, battle.LastStatusEffect, battle.LastSecondaryEffects,
        battle.CurrentOpponentRewarded, battle.PlayerVolatile, battle.OpponentVolatile,
        Hazards = Enumerable.Range(0, 2).Select(side => new
        {
            Spikes = battle.SpikesLayers067(side), Toxic = battle.ToxicSpikesLayers067(side),
            Rock = battle.HasStealthRock067(side), Web = battle.HasStickyWeb067(side)
        }).ToArray(),
        Reserves = battle.IsDoubleBattle
            ? Enumerable.Range(0, 2).Select(battle.DoublesReserveMembers).ToArray() : null
    });

    [Theory]
    [InlineData(0, PrimaryStatusCondition.None, 16)]
    [InlineData(37, PrimaryStatusCondition.None, 30)]
    [InlineData(74, PrimaryStatusCondition.None, 30)]
    [InlineData(62, PrimaryStatusCondition.None, 16)]
    [InlineData(62, PrimaryStatusCondition.Burn, 23)]
    [InlineData(62, PrimaryStatusCondition.Poison, 23)]
    [InlineData(62, PrimaryStatusCondition.ToxicPoison, 23)]
    [InlineData(62, PrimaryStatusCondition.Paralysis, 23)]
    [InlineData(62, PrimaryStatusCondition.Sleep, 23)]
    [InlineData(62, PrimaryStatusCondition.Freeze, 23)]
    [InlineData(0, PrimaryStatusCondition.Burn, 8)]
    public void NativeAttackModifiersUseThePhysicalStatPhase(ushort ability, PrimaryStatusCondition status, uint expected)
    {
        // Mudkip30: Atk56, Def44. Floor(floor(14*40*Atk/44)/50)+2.
        // Huge/Pure ->112; active Guts ->84. Normal is not STAB; no RNG.
        var input = new DamageInput(Mon(ability), Mon(), MoveId.Tackle, Randomize: false,
            Burned: status == PrimaryStatusCondition.Burn, AttackerStatus: status);
        Assert.Equal(expected, DamageCalculator.Calculate(input).Damage);
        Assert.Equal(expected, DamageCalculator.Calculate(input, 6, 6).Damage);
    }

    [Theory]
    [InlineData(0, PrimaryStatusCondition.None, 14)]
    [InlineData(37, PrimaryStatusCondition.None, 27)]
    [InlineData(74, PrimaryStatusCondition.None, 27)]
    [InlineData(62, PrimaryStatusCondition.Burn, 20)]
    public void AuditAttackWitnessNowUsesCorrectDamageWithoutAddingDrawsOrPpCosts(ushort ability, PrimaryStatusCondition status, uint expected)
    {
        var battle = new BattleState(Mon(ability), Mon(), [MoveId.Tackle], [MoveId.Withdraw]);
        battle.PlayerStatus.Restore(new(status)); var random = new Sfc32Random(1);
        var turn = battle.ResolveTurn(MoveId.Tackle, ref random, MoveId.Withdraw);
        // Seed1: tie, two order preparations, critical, variance90, next tie.
        // Six draws from the initial warmed STREAM1; no ability-specific draw.
        Assert.Equal(expected, turn.Player.Damage!.Value.Damage);
        Assert.Equal(90, turn.Player.Damage.Value.RollPercent); Assert.False(turn.Player.Damage.Value.IsCritical);
        Assert.Equal(new Sfc32State(2080738160, 2471545475, 2392766602, 23, 1), random.Capture());
        Assert.Equal(34, battle.PlayerPp[MoveId.Tackle]); Assert.Equal(39, battle.OpponentPp[MoveId.Withdraw]);
        Assert.Equal(BattleStatus.AwaitingAction, battle.Status);
    }

    [Theory]
    [InlineData(MoveId.FoulPlay, 37, 0, 69)]
    [InlineData(MoveId.FoulPlay, 0, 37, 35)]
    [InlineData(MoveId.BodyPress, 37, 0, 46)]
    [InlineData(MoveId.BodyPress, 0, 37, 24)]
    public void ModifierOwnerRemainsUserAfterSelectingBorrowedAttackOrDefense(MoveId move, ushort user, ushort target, uint expected)
    {
        var input = new DamageInput(Mon(user), Mon(target), move, Randomize: false);
        Assert.Equal(expected, DamageCalculator.Calculate(input).Damage);
        Assert.Equal(expected, DamageCalculator.Calculate(input, 6, 6).Damage);
    }

    [Theory]
    [InlineData(37)]
    [InlineData(74)]
    [InlineData(62)]
    public void PhysicalModifiersDoNotChangeSpecialOrFixedDamage(ushort ability)
    {
        foreach (var move in new[] { MoveId.WaterGun, MoveId.SonicBoom })
        {
            var ordinary = new DamageInput(Mon(), Mon(), move, Randomize: false);
            var modified = ordinary with { Attacker = Mon(ability), AttackerStatus = PrimaryStatusCondition.Poison };
            Assert.Equal(move == MoveId.WaterGun ? 9u : 20u, DamageCalculator.Calculate(modified).Damage);
            Assert.Equal(DamageCalculator.Calculate(ordinary).Damage, DamageCalculator.Calculate(modified).Damage);
        }
    }

    [Theory]
    [InlineData(MoveId.MudSlap, 26)]
    [InlineData(MoveId.ThunderShock, 10)]
    [InlineData(MoveId.WaterGun, 11)]
    public void UnreviewedBypassImmunityRejectsBeforeAnyEntryOrTurnMutation(MoveId move, ushort ability)
    {
        var battle = new BattleState(Mon(104), Mon(ability), [move, MoveId.Tackle], [MoveId.Withdraw]);
        var random = new Sfc32Random(1); var rng = random.Capture(); var before = Snapshot(battle);
        Assert.Throws<NotSupportedException>(() => battle.ResolveTurn(move, ref random, MoveId.Withdraw));
        Assert.Equal(rng, random.Capture()); Assert.Equal(before, Snapshot(battle));
        Assert.Equal(MoveCatalog.Get(move).Pp, battle.PlayerPp[move]);
        // The same session remains usable through a supported type, with no reset.
        var recovered = battle.ResolveTurn(MoveId.Tackle, ref random, MoveId.Withdraw);
        Assert.True(recovered.Player.Executed); Assert.True(recovered.Player.Damage!.Value.Damage > 0);
        Assert.Equal(MoveCatalog.Get(move).Pp, battle.PlayerPp[move]);
    }

    [Theory]
    [InlineData(MoveId.MudSlap, 26)]
    [InlineData(MoveId.ThunderShock, 10)]
    [InlineData(MoveId.WaterGun, 11)]
    public void OpponentResponseAndLegacyActionCannotBypassTheBoundary(MoveId move, ushort ability)
    {
        var response = new BattleState(Mon(ability), Mon(104), [MoveId.Withdraw], [move]);
        var random = new Sfc32Random(35); var rng = random.Capture(); var before = Snapshot(response);
        Assert.Throws<NotSupportedException>(() => response.ResolveOpponentResponse(move, ref random));
        Assert.Equal(rng, random.Capture()); Assert.Equal(before, Snapshot(response));
        var legacy = new BattleState(Mon(104), Mon(ability), [move]); before = Snapshot(legacy);
        Assert.Throws<NotSupportedException>(() => legacy.UseMove(move, random));
        Assert.Equal(before, Snapshot(legacy)); Assert.Equal(rng, random.Capture());
    }

    [Theory]
    [InlineData(MoveId.ThunderShock, 26)]
    [InlineData(MoveId.WaterGun, 10)]
    [InlineData(MoveId.MudSlap, 11)]
    public void AbilityDoesNotBlockAnUnrelatedAttackType(MoveId move, ushort ability)
    {
        var battle = new BattleState(Mon(), Mon(ability), [move], [MoveId.Withdraw]);
        var random = new Sfc32Random(1);
        var turn = battle.ResolveTurn(move, ref random, MoveId.Withdraw);
        Assert.True(turn.Player.Executed); Assert.True(turn.Player.Damage!.Value.Damage > 0);
        Assert.Equal(MoveCatalog.Get(move).Pp - 1, battle.PlayerPp[move]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void DoublesSelectedFoeAllyAndFoeRetargetAreCheckedBeforeCommit(int guardedTarget)
    {
        var participants = Enumerable.Range(0, 4)
            .Select(id => Member((uint)id + 1, id == 0 ? MoveId.MudSlap : id == 2 && guardedTarget == 3 ? MoveId.QuickAttack : MoveId.Withdraw,
                ability: (ushort)(id == 0 ? 104 : id == guardedTarget ? 26 : 0), hp: id == 1 && guardedTarget == 3 ? (ushort)1 : null)).ToArray();
        var battle = new BattleState(participants); var random = new Sfc32Random(35);
        int selected = guardedTarget == 2 ? 2 : 1;
        DoublesMoveChoice067[] choices = [new(0, MoveId.MudSlap, selected), new(1, MoveId.Withdraw, 1),
            guardedTarget == 3 ? new(2, MoveId.QuickAttack, 1) : new(2, MoveId.Withdraw, 2), new(3, MoveId.Withdraw, 3)];
        var rng = random.Capture(); var before = Snapshot(battle);
        Assert.Throws<NotSupportedException>(() => battle.ResolveDoublesTurn(choices, ref random));
        Assert.Equal(rng, random.Capture()); Assert.Equal(before, Snapshot(battle));
    }

    [Fact]
    public void DoublesSelectedAllyDoesNotAcquireUnrelatedFoeImmunity()
    {
        var battle = new BattleState(new[] { Member(1, MoveId.MudSlap), Member(2, ability: 26), Member(3), Member(4) });
        var random = new Sfc32Random(35);
        var turn = battle.ResolveDoublesTurn([new(0, MoveId.MudSlap, 2), new(1, MoveId.Withdraw, 1),
            new(2, MoveId.Withdraw, 2), new(3, MoveId.Withdraw, 3)], ref random);
        Assert.Equal(2, turn.Actions.Single(a => a.Actor == 0).ActualTarget);
        Assert.True(turn.Actions.Single(a => a.Actor == 0).Result.Damage!.Value.Damage > 0);
    }

    [Theory]
    [InlineData(MoveId.LandsWrath, 26)]
    [InlineData(MoveId.OriginPulse, 11)]
    public void SpreadCannotCommitOneRecipientBeforeDiscoveringAnUnsupportedOtherRecipient(MoveId move, ushort ability)
    {
        var battle = new BattleState(new[] { Member(1, move,104), Member(2), Member(3), Member(4, ability: ability) });
        var random = new Sfc32Random(35); var rng = random.Capture(); var before = Snapshot(battle);
        Assert.Throws<NotSupportedException>(() => battle.ResolveDoublesTurn([new(0, move, 1), new(1, MoveId.Withdraw, 1),
            new(2, MoveId.Withdraw, 2), new(3, MoveId.Withdraw, 3)], ref random));
        Assert.Equal(rng, random.Capture()); Assert.Equal(before, Snapshot(battle));
    }

    [Theory]
    [InlineData(MoveId.MudSlap, 26)]
    [InlineData(MoveId.ThunderShock, 10)]
    [InlineData(MoveId.WaterGun, 11)]
    public void PartySwitchValidatesIncomingTargetBeforeChangingPartyOrActiveOwner(MoveId move, ushort ability)
    {
        var party = new PartyState([Member(1), Member(2, ability: ability)]); party.SelectActive(0);
        var session = new PartyBattleSession(party, Mon(104), [move]);
        var beforeParty = JsonSerializer.Serialize(party.Snapshot()); var before = Snapshot(session.Battle);
        var random = new Sfc32Random(1); var rng = random.Capture();
        Assert.Throws<NotSupportedException>(() => session.SwitchActive(1, ref random));
        Assert.Equal(beforeParty, JsonSerializer.Serialize(party.Snapshot())); Assert.Equal(before, Snapshot(session.Battle));
        Assert.Equal(rng, random.Capture()); Assert.Equal(PartyBattlePhase.Active, session.Phase);
        Assert.Equal(0, session.ActiveSlot); Assert.Equal(1u, session.ActivePokemon.Personality);
    }

    [Fact]
    public void TrainerSwitchValidatesIncomingTargetBeforeRewardsParticipantsOrPartiesChange()
    {
        var player = new PartyState([Member(1), Member(2, ability: 26)]); player.SelectActive(0);
        var foe = new PartyState([Member(3, MoveId.MudSlap,104)]); foe.SelectActive(0);
        var random = new Sfc32Random(1); var rng = random.Capture();
        var projection = new TrainerPartyProjection(foe, rng, rng, "M92 private transaction fixture, not source trainer creation");
        var session = new TrainerBattleSession(player, projection, new FirstAvailableDamagingMovePolicy());
        var before = Snapshot(session.Battle); var playerBefore = JsonSerializer.Serialize(player.Snapshot());
        var foeBefore = JsonSerializer.Serialize(foe.Snapshot());
        Assert.Throws<NotSupportedException>(() => session.SwitchPlayer(1, ref random));
        Assert.Equal(before, Snapshot(session.Battle)); Assert.Equal(playerBefore, JsonSerializer.Serialize(player.Snapshot()));
        Assert.Equal(foeBefore, JsonSerializer.Serialize(foe.Snapshot())); Assert.Equal(rng, random.Capture());
        Assert.Equal(TrainerBattlePhase.Active, session.Phase); Assert.Empty(session.ExperienceAwardedByTrainerSlot);
        Assert.Empty(session.ItemTrace); Assert.Null(session.LastTrainerDecision);
    }
    [Theory][InlineData(10,MoveId.ThunderWave)][InlineData(26,MoveId.MudSlap)]
    public void EncoreAlternativeIsValidatedBeforeChangingTheTurn(ushort ability,MoveId forced)
    {
        var state=new BattleState(Mon(104),Mon(ability),[MoveId.Withdraw,forced],[MoveId.Encore]);
        state.PlayerVolatile.RecordMove(forced);var random=new Sfc32Random(1);var before=Snapshot(state);var rng=random.Capture();
        Assert.Throws<NotSupportedException>(()=>state.ResolveTurn(MoveId.Withdraw,ref random,MoveId.Encore));
        Assert.Equal(before,Snapshot(state));Assert.Equal(rng,random.Capture());
    }
    [Fact] public void DoubleSwitchProjectsIncomingImmunityBeforeCommittingEitherSide()
    {
        var reserve=Member(5,ability:26);
        var state=new BattleState(new[]{Member(1,MoveId.MudSlap,104),Member(2),Member(3),Member(4)},opponentReserves:[reserve]);
        var random=new Sfc32Random(1);var before=Snapshot(state);var rng=random.Capture();
        Assert.Throws<NotSupportedException>(()=>state.ResolveDoublesTurn([new(0,MoveId.MudSlap,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref random,[new(1,5)]));
        Assert.Equal(before,Snapshot(state));Assert.Equal(rng,random.Capture());
    }
    [Fact] public void GroundStatusAndHazardsRetainTheirImplementedLevitatePhases()
    {
        var state=new BattleState(Mon(),Mon(26),[MoveId.SandAttack,MoveId.Spikes],[MoveId.Withdraw]);var random=new Sfc32Random(1);
        Assert.True(state.ResolveTurn(MoveId.SandAttack,ref random,MoveId.Withdraw).Player.Executed);
        Assert.True(state.ResolveTurn(MoveId.Spikes,ref random,MoveId.Withdraw).Player.Executed);
        Assert.Equal(1,state.SpikesLayers067(1));
    }

}

using System.Text.Json;
using Emerald.Core;

namespace Emerald.Battle.Tests;

/// <summary>
/// Source contracts: battle_main.c switch selection uses raw Shed Shell for
/// ability trapping; battle_util.c IsAbilityPreventingEscape handles Ghost,
/// Shadow Tag immunity, grounding and Steel; switchoutabilities clears status
/// for Natural Cure and adds floor(maxHP/3) for Regenerator without a draw.
/// </summary>
public sealed class SwitchAbilities002Tests
{
    private static PartyPokemon Member(uint id, ushort ability = 0, SpeciesId species = SpeciesId.Mudkip,
        ushort? hp = null, ItemId? item = null, PrimaryStatusCondition condition = PrimaryStatusCondition.None,
        byte level = 30, MoveId move = MoveId.Withdraw)
    {
        var pokemon = new PersistentPokemon(species, level,
            ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, level), NatureId.Hardy,
            IndividualValues.Max, new(), ability);
        var status = new PersistentStatus(condition,
            ToxicCounter: condition == PrimaryStatusCondition.ToxicPoison ? (byte)7 : (byte)0,
            SleepTurns: condition == PrimaryStatusCondition.Sleep ? (byte)3 : (byte)0);
        return PartyPokemon.Create(id, pokemon,
            [new((int)move, MoveCatalog.Get(move).Pp, MoveCatalog.Get(move).Pp)], status, hp, item)
            with { OriginalTrainerId = 0x23456789, Nickname = "owner" + id };
    }

    private static PartyState Party(params PartyPokemon[] members)
    {
        var party = new PartyState(members);
        party.SelectActive(0);
        return party;
    }

    private static TrainerBattleSession Trainer(PartyState player, PartyPokemon foe)
    {
        var state = new Sfc32Random(7).Capture();
        var projection = new TrainerPartyProjection(Party(foe), state, state,
            "Private switch ability fixture, not a generated source trainer");
        return new TrainerBattleSession(player, projection, new FirstAvailableDamagingMovePolicy());
    }

    private static BattleState Battle(PartyPokemon subject, PartyPokemon foe, bool player)
    {
        var a = player ? subject : foe;
        var b = player ? foe : subject;
        var battle = new BattleState(a.Pokemon, b.Pokemon,
            a.Moves.Select(m => (MoveId)m.MoveId), b.Moves.Select(m => (MoveId)m.MoveId));
        battle.SwitchPlayer(a);
        battle.SwitchOpponent(b);
        return battle;
    }

    private static string State(BattleState battle) => JsonSerializer.Serialize(new
    {
        Participants = battle.ParticipantSnapshots(),
        battle.PlayerStages,
        battle.OpponentStages,
        battle.PlayerVolatile,
        battle.OpponentVolatile,
        battle.Status,
        battle.HpItemEvents097,
    });

    public static IEnumerable<object[]> TrappingCases()
    {
        // subject species, subject ability, opposing ability, raw item, trapped
        (SpeciesId Species, ushort Ability, ushort FoeAbility, ushort Item, bool Trapped)[] cases =
        [
            (SpeciesId.Mudkip, 0, 23, 0, true),
            (SpeciesId.Mudkip, 23, 23, 0, false),
            (SpeciesId.Duskull, 0, 23, 0, false),
            (SpeciesId.Mudkip, 0, 71, 0, true),
            (SpeciesId.Wingull, 0, 71, 0, false),
            (SpeciesId.Mudkip, 26, 71, 0, false),
            (SpeciesId.Duskull, 0, 71, 0, false),
            (SpeciesId.Magnemite, 0, 42, 0, true),
            (SpeciesId.Mudkip, 0, 42, 0, false),
            (SpeciesId.Duskull, 0, 42, 0, false),
            (SpeciesId.Mudkip, 0, 23, 490, false),
            (SpeciesId.Mudkip, 103, 23, 490, false),
            (SpeciesId.Mudkip, 103, 71, 490, false),
            (SpeciesId.Magnemite, 103, 42, 490, false),
        ];
        foreach (bool player in new[] { true, false })
            foreach (var row in cases)
                yield return [player, row.Species, row.Ability, row.FoeAbility, row.Item, row.Trapped];
    }

    [Theory]
    [MemberData(nameof(TrappingCases))]
    public void AbilityTrapAndRawShedShellRulesAreSymmetricAndReadOnly(bool player, SpeciesId species,
        ushort ability, ushort foeAbility, ushort rawItem, bool trapped)
    {
        var subject = Member(101, ability, species, item: rawItem == 0 ? null : (ItemId)rawItem);
        var battle = Battle(subject, Member(202, foeAbility), player);
        var before = State(battle);
        if (trapped) Assert.Throws<InvalidOperationException>(() => battle.ValidateVoluntarySwitch002(player));
        else battle.ValidateVoluntarySwitch002(player);
        Assert.Equal(before, State(battle));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GasSuppressionRejectsBeforeStatusHpOrOtherStateChanges(bool player)
    {
        var battle = Battle(Member(101, 30, hp: 20, condition: PrimaryStatusCondition.Burn),
            Member(202, 256), player);
        var before = State(battle);
        Assert.Throws<NotSupportedException>(() => battle.ValidateVoluntarySwitch002(player));
        Assert.Equal(before, State(battle));
        Assert.Throws<NotSupportedException>(() => battle.ApplySwitchOut002(player));
        Assert.Equal(before, State(battle));
    }

    [Theory]
    [InlineData(true, 758)]
    [InlineData(false, 758)]
    [InlineData(true, 484)]
    [InlineData(false, 484)]
    [InlineData(true, 497)]
    [InlineData(false, 497)]
    public void UnmodelledAbilityShieldAndGroundingItemsRejectAtomically(bool player, ushort item)
    {
        var battle = Battle(Member(101, item: (ItemId)item), Member(202, 71), player);
        string before = State(battle);
        Assert.Throws<NotSupportedException>(() => battle.ValidateVoluntarySwitch002(player));
        Assert.Equal(before, State(battle));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NaturalCureCallbackClearsEveryPrimaryStatusWithoutRngOrIdentityChanges(bool player)
    {
        foreach (var condition in Enum.GetValues<PrimaryStatusCondition>())
        {
            var subject = Member(101, 30, hp: 20, condition: condition);
            var foe = Member(202);
            var battle = Battle(subject, foe, player);
            var otherBefore = battle.ParticipantSnapshots()[player ? 1 : 0].Member;
            var random = new Sfc32Random(19);
            var randomBefore = random.Capture();

            battle.ApplySwitchOut002(player);

            var actual = battle.ParticipantSnapshots()[player ? 0 : 1].Member;
            Assert.Equal(PersistentStatus.Healthy, actual.Status);
            Assert.Equal(subject.CurrentHp, actual.CurrentHp);
            Assert.Equal(subject.Personality, actual.Personality);
            Assert.Equal(subject.OriginalTrainerId, actual.OriginalTrainerId);
            Assert.Equal(subject.Moves, actual.Moves);
            Assert.Equal(JsonSerializer.Serialize(otherBefore),
                JsonSerializer.Serialize(battle.ParticipantSnapshots()[player ? 1 : 0].Member));
            Assert.Equal(randomBefore, random.Capture());
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BothPartyOwnersPersistNaturalCureBeforeLoadingTheIncomingMember(bool trainer)
    {
        foreach (var condition in Enum.GetValues<PrimaryStatusCondition>())
        {
            var outgoing = Member(101, 30, hp: 20, condition: condition);
            var incoming = Member(202, hp: 60);
            var party = Party(outgoing, incoming);
            var random = new Sfc32Random(19);
            if (trainer)
            {
                var session = Trainer(party, Member(303));
                session.PrepareEntryEvents109(ref random);
                session.SwitchPlayer(1, ref random);
            }
            else
            {
                var session = new PartyBattleSession(party, Member(303).Pokemon, [MoveId.Withdraw]);
                session.ResolveEntryEvents067(ref random);
                session.SwitchActive(1, ref random);
            }
            Assert.Equal(PersistentStatus.Healthy, party.Slots[0]!.Status);
            Assert.Equal(outgoing.CurrentHp, party.Slots[0]!.CurrentHp);
            Assert.Equal(outgoing.Personality, party.Slots[0]!.Personality);
            Assert.Equal(outgoing.OriginalTrainerId, party.Slots[0]!.OriginalTrainerId);
            Assert.Equal(1, party.ActiveSlot);
            Assert.Equal(incoming.Status, party.Active!.Status);
            Assert.Equal(incoming.CurrentHp, party.Active.CurrentHp);
        }
    }

    [Theory]
    [InlineData(true, 20, 46)]
    [InlineData(false, 20, 46)]
    [InlineData(true, 70, 79)]
    [InlineData(false, 70, 79)]
    [InlineData(true, 79, 79)]
    [InlineData(false, 79, 79)]
    public void RegeneratorPersistsFloorOneThirdAndClampsOnlyTheDepartingMember(bool trainer,
        ushort hp, ushort expected)
    {
        // Mudkip30 with31HP IV and0EV has79maxHP: floor(79/3)=26.
        var outgoing = Member(101, 144, hp: hp, condition: PrimaryStatusCondition.Burn);
        var incoming = Member(202, hp: 60);
        var party = Party(outgoing, incoming);
        var random = new Sfc32Random(7);
        if (trainer)
        {
            var session = Trainer(party, Member(303));
            session.PrepareEntryEvents109(ref random);
            session.SwitchPlayer(1, ref random);
        }
        else
        {
            var session = new PartyBattleSession(party, Member(303).Pokemon, [MoveId.Withdraw]);
            session.ResolveEntryEvents067(ref random);
            session.SwitchActive(1, ref random);
        }
        Assert.Equal(expected, party.Slots[0]!.CurrentHp);
        Assert.Equal(PrimaryStatusCondition.Burn, party.Slots[0]!.Status.Condition);
        Assert.Equal(outgoing.Personality, party.Slots[0]!.Personality);
        Assert.Equal(outgoing.OriginalTrainerId, party.Slots[0]!.OriginalTrainerId);
        Assert.Equal(incoming.CurrentHp, party.Active!.CurrentHp);
        Assert.Equal(incoming.Personality, party.Active.Personality);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ForcedReplacementDoesNotRegenerateOrResurrectTheFaintedMember(bool trainer)
    {
        var party = Party(Member(101, 144, hp: 1), Member(202));
        var foe = Member(303, level: 100, move: MoveId.QuickAttack);
        var random = new Sfc32Random(7);
        if (trainer)
        {
            var session = Trainer(party, foe);
            session.PrepareEntryEvents109(ref random);
            session.ResolveTurn(MoveId.Withdraw, ref random);
            Assert.Equal(TrainerBattlePhase.AwaitingForcedPlayerSwitch, session.Phase);
            session.ForceSwitchPlayer(1);
        }
        else
        {
            var session = new PartyBattleSession(party, foe.Pokemon, [MoveId.QuickAttack]);
            session.ResolveEntryEvents067(ref random);
            session.ResolveTurn(MoveId.Withdraw, ref random, MoveId.QuickAttack);
            Assert.Equal(PartyBattlePhase.AwaitingForcedSwitch, session.Phase);
            session.ForceSwitch(1);
        }
        Assert.True(party.Slots[0]!.IsFainted);
        Assert.Equal((ushort)0, party.Slots[0]!.CurrentHp);
        Assert.Equal(1, party.ActiveSlot);
        Assert.Equal((uint)202, party.Active!.Personality);
    }
}

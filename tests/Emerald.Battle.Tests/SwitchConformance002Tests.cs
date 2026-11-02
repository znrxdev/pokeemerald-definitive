using System.Text.Json;
using Emerald.Core;

namespace Emerald.Battle.Tests;

/// <summary>
/// Independent transition contracts. Expected participation pairs and source
/// switch resets are literal rules, not values calculated by BattleState.
/// </summary>
public sealed class SwitchConformance002Tests
{
    private static PartyPokemon Member(uint identity, MoveId move = MoveId.WaterGun,
        ItemId? item = null, byte pp = 20)
    {
        const byte level = 30;
        var pokemon = new PersistentPokemon(SpeciesId.Mudkip, level,
            ExperienceTables.For(GrowthRate.MediumSlow, level), NatureId.Hardy,
            IndividualValues.Max, new(), 0);
        return PartyPokemon.Create(identity, pokemon,
            [new((int)move, pp, MoveCatalog.Get(move).Pp)], heldItem: item)
            with { Nickname = "owner" + identity, OriginalTrainerId = 0x12345678 };
    }

    private static PartyState Party(params PartyPokemon[] members)
    {
        var party = new PartyState(members);
        party.SelectActive(0);
        return party;
    }

    private static TrainerBattleSession Session(PartyState player, PartyState trainer)
    {
        var state = new Sfc32Random(9).Capture();
        var projection = new TrainerPartyProjection(trainer, state, state,
            "Private switch transition fixture; no native trainer generation claim");
        return new TrainerBattleSession(player, projection, new FirstAvailableDamagingMovePolicy());
    }

    private static string TransitionState(TrainerBattleSession session) => JsonSerializer.Serialize(new
    {
        PlayerParty = session.PlayerParty.Snapshot(),
        TrainerParty = session.TrainerParty.Snapshot(),
        Participants = session.Battle.ParticipantSnapshots(),
        session.Battle.PlayerHp,
        session.Battle.OpponentHp,
        session.Battle.PlayerPp,
        session.Battle.OpponentPp,
        session.Battle.PlayerStages,
        session.Battle.OpponentStages,
        session.Battle.PlayerVolatile,
        session.Battle.OpponentVolatile,
        session.Battle.Status,
        session.Phase,
        session.LastResolvedTurn,
        session.LastTrainerDecision,
        session.Battle.HpItemEvents097,
    });

    [Fact]
    public void UnsupportedAbsorbAgainstIncomingOranRejectsBeforeAnySwitchOrRngCommit()
    {
        var party = Party(Member(101), Member(202, item: ItemId.OranBerry));
        var session = Session(party, Party(Member(303, MoveId.Absorb)));
        var random = new Sfc32Random(67);
        session.PrepareEntryEvents109(ref random);
        session.Battle.PlayerStages[Stat.Attack] = 10;
        Assert.True(session.Battle.PlayerVolatile.TryApplyConfusion(5));
        Assert.True(session.Battle.PlayerVolatile.TryApplyFocusEnergy());
        var before = TransitionState(session);
        var randomBefore = random.Capture();

        // The bounded drain contract excludes an Oran holder as its target.
        // It must inspect the incoming member, while the old actor is intact.
        Assert.Throws<NotSupportedException>(() => session.SwitchPlayer(1, ref random));

        Assert.Equal(randomBefore, random.Capture());
        Assert.Equal(before, TransitionState(session));
        Assert.Equal(0, party.ActiveSlot);
        Assert.Equal((uint)101, session.Battle.ParticipantSnapshots()[0].Member.Personality);
        Assert.Equal(ItemId.OranBerry, party.Slots[1]!.HeldItem);
    }

    [Fact]
    public void ParticipationIsPerOpponentSoAnAbsentPreviousParticipantDoesNotEarnTheNextKo()
    {
        var party = Party(Member(101), Member(202));
        var session = new TrainerBattleSession(party, "TRAINER_EDDIE",
            actionPolicy: new FirstAvailableDamagingMovePolicy());
        var random = new Sfc32Random(0);
        session.PrepareEntryEvents109(ref random);
        session.SwitchPlayer(1, ref random);
        session.PrepareEntryEvents109(ref random);

        for (int turn = 0; turn < 40 && session.Phase == TrainerBattlePhase.Active; turn++)
        {
            session.ResolveTurn(MoveId.WaterGun, ref random);
            session.PrepareEntryEvents109(ref random);
        }

        Assert.Equal(TrainerBattlePhase.Won, session.Phase);
        // A faced foe0 before switching. B faced both foes. A was never sent
        // against foe1: source sent-in participation is reset for each enemy.
        var pairs = session.ExperienceAwards098.Select(a => (a.TrainerSlot, a.PlayerSlot))
            .OrderBy(p => p.TrainerSlot).ThenBy(p => p.PlayerSlot).ToArray();
        Assert.Equal(new[] { (0, 0), (0, 1), (1, 1) }, pairs);
        Assert.All(session.ExperienceAwards098, award => Assert.True(award.Experience > 0));
        Assert.Equal(3, session.ExperienceAwards098.Count);
        Assert.Equal((uint)101, party.Slots[0]!.Personality);
        Assert.Equal((uint)202, party.Slots[1]!.Personality);
        Assert.All(party.Slots.OfType<PartyPokemon>(), p => Assert.Equal(0x12345678u, p.OriginalTrainerId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReentryResetsToxicEscalationButPreservesThePersistentPoison(bool player)
    {
        var original = Member(101, MoveId.Withdraw, pp: 13);
        var spare = Member(202, MoveId.Withdraw, pp: 11);
        var battle = new BattleState(original.Pokemon, spare.Pokemon,
            [MoveId.Withdraw], [MoveId.Withdraw]);
        battle.SwitchPlayer(original);
        battle.SwitchOpponent(spare);
        var status = player ? battle.PlayerStatus : battle.OpponentStatus;
        status.Restore(new(PrimaryStatusCondition.ToxicPoison, ToxicCounter: 7));
        var departing = battle.ParticipantSnapshots()[player ? 0 : 1].Member;

        if (player) { battle.SwitchPlayer(spare); battle.SwitchPlayer(departing); }
        else { battle.SwitchOpponent(original); battle.SwitchOpponent(departing); }

        var returned = battle.ParticipantSnapshots()[player ? 0 : 1].Member;
        Assert.Equal(PrimaryStatusCondition.ToxicPoison, returned.Status.Condition);
        Assert.Equal((byte)0, returned.Status.ToxicCounter);
        Assert.Equal(departing.Personality, returned.Personality);
        Assert.Equal(departing.OriginalTrainerId, returned.OriginalTrainerId);
        Assert.Equal(departing.CurrentHp, returned.CurrentHp);
        Assert.Equal(departing.Moves, returned.Moves);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OrdinarySwitchClearsStagesConfusionAndFocusWithoutChangingIdentityOrBurn(bool player)
    {
        var original = Member(101, MoveId.Withdraw, pp: 13)
            with { Status = new(PrimaryStatusCondition.Burn) };
        var spare = Member(202, MoveId.Withdraw, pp: 11);
        var battle = new BattleState(original.Pokemon, spare.Pokemon,
            [MoveId.Withdraw], [MoveId.Withdraw]);
        battle.SwitchPlayer(original);
        battle.SwitchOpponent(original);
        var stages = player ? battle.PlayerStages : battle.OpponentStages;
        var volatiles = player ? battle.PlayerVolatile : battle.OpponentVolatile;
        stages[Stat.Attack] = 12;
        stages[Stat.Defense] = 1;
        stages[Stat.Speed] = 9;
        Assert.True(volatiles.TryApplyConfusion(5));
        Assert.True(volatiles.TryApplyFocusEnergy());

        if (player) { battle.SwitchPlayer(spare); battle.SwitchPlayer(original); }
        else { battle.SwitchOpponent(spare); battle.SwitchOpponent(original); }

        var loaded = battle.ParticipantSnapshots()[player ? 0 : 1].Member;
        Assert.All((player ? battle.PlayerStages : battle.OpponentStages).Values,
            stage => Assert.Equal(BattleStages.Default, stage));
        var cleared = player ? battle.PlayerVolatile : battle.OpponentVolatile;
        Assert.Equal((byte)0, cleared.ConfusionTurns);
        Assert.False(cleared.FocusEnergy);
        Assert.Equal(PrimaryStatusCondition.Burn, loaded.Status.Condition);
        Assert.Equal(original.Personality, loaded.Personality);
        Assert.Equal(original.OriginalTrainerId, loaded.OriginalTrainerId);
        Assert.Equal(original.Pokemon, loaded.Pokemon);
        Assert.Equal(original.Nickname, loaded.Nickname);
        Assert.Equal(original.CurrentHp, loaded.CurrentHp);
        Assert.Equal(original.Moves, loaded.Moves);
    }
}

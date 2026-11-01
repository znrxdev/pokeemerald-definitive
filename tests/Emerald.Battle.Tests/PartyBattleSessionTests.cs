using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class PartyBattleSessionTests
{
    private static PersistentPokemon Pokemon(SpeciesId species, byte level, uint experience = 0)
        => new(species, level, experience == 0 ? ExperienceTables.MediumSlow(level) : experience,
            NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 1);

    private static PartyPokemon Member(uint personality, SpeciesId species, byte level, ushort? hp = null, byte pp = 10)
        => PartyPokemon.Create(personality, Pokemon(species, level), [new MoveState((int)MoveId.Tackle, pp, MoveCatalog.Get(MoveId.Tackle).Pp)], currentHp: hp);

    [Fact]
    public void VoluntarySwitchPreservesStablePartyIdentityAndConsumesOpponentTurn()
    {
        var first = Member(0x11111111, SpeciesId.Mudkip, 20, pp: 7);
        var second = Member(0x22222222, SpeciesId.Torchic, 20, pp: 6);
        var party = new PartyState([first, second]);
        party.SelectActive(0);
        var opponent = Pokemon(SpeciesId.Zigzagoon, 5);
        var session = new PartyBattleSession(party, opponent, [MoveId.Tackle]);

        var beforeOpponentPp = session.Battle.OpponentPp[MoveId.Tackle];
        var result = session.SwitchActive(1, new Sfc32Random(0x014C014Cu));
        var snapshot = session.Snapshot();

        Assert.Equal(PartyBattlePhase.Active, session.Phase);
        Assert.Equal(1, snapshot.ActiveSlot);
        Assert.Equal((uint)0x22222222, snapshot.Slots[1]!.Personality);
        Assert.Equal((uint)0x11111111, snapshot.Slots[0]!.Personality);
        Assert.Equal((byte)7, snapshot.Slots[0]!.Moves.Single().CurrentPp);
        Assert.False(result.Player.Executed);
        Assert.True(result.Opponent.Executed);
        Assert.Equal(beforeOpponentPp - 1, session.Battle.OpponentPp[MoveId.Tackle]);
    }

    [Fact]
    public void FaintingActiveRequestsForcedReplacementAndLoadsSelectedMember()
    {
        // A one-HP, low-level active slot is a legal persisted party state. The
        // high-level opponent's real Tackle action produces the faint transition.
        var active = Member(0xABCDEF01, SpeciesId.Mudkip, 5, hp: 1);
        var reserve = Member(0xABCDEF02, SpeciesId.Torchic, 5);
        var party = new PartyState([active, reserve]);
        party.SelectActive(0);
        var session = new PartyBattleSession(party, Pokemon(SpeciesId.Zigzagoon, 100), [MoveId.Tackle]);

        var turn = session.ResolveTurn(MoveId.Tackle, new Sfc32Random(0x12345678u));

        Assert.Equal(BattleStatus.Lost, turn.Status);
        Assert.Equal(PartyBattlePhase.AwaitingForcedSwitch, session.Phase);
        Assert.True(session.Snapshot().Slots[0]!.Fainted);

        session.ForceSwitch(1);

        Assert.Equal(PartyBattlePhase.Active, session.Phase);
        Assert.Equal(1, session.ActiveSlot);
        Assert.Equal((uint)0xABCDEF02, session.ActivePokemon.Personality);
        Assert.Equal(BattleStatus.AwaitingAction, session.Battle.Status);
        Assert.Equal(session.ActivePokemon.CurrentHp, session.Battle.PlayerHp);
    }

    [Fact]
    public void SwitchingRejectsEmptyFaintedAndSameSlotTargets()
    {
        var active = Member(0x10000001, SpeciesId.Mudkip, 10);
        var fainted = Member(0x10000002, SpeciesId.Torchic, 10, hp: 0);
        var party = new PartyState([active, fainted]);
        party.SelectActive(0);
        var session = new PartyBattleSession(party, Pokemon(SpeciesId.Zigzagoon, 5), [MoveId.Tackle]);

        Assert.Throws<InvalidOperationException>(() => session.SwitchActive(0, new Sfc32Random(1)));
        Assert.Throws<InvalidOperationException>(() => session.SwitchActive(1, new Sfc32Random(1)));
        Assert.Throws<InvalidOperationException>(() => session.ForceSwitch(1));
    }
}

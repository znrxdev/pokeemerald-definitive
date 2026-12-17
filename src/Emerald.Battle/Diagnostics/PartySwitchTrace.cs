using System.Text.Json;
using Emerald.Core;

namespace Emerald.Battle;

/// <summary>
/// Small structured contract trace for party ownership and switching. It compares
/// state transitions, not a claim of complete production battle parity.
/// </summary>
public static class PartySwitchTraceScenario
{
    public static string RunJson()
    {
        var active = Member(0x20000001, SpeciesId.Mudkip, 20);
        var reserve = Member(0x20000002, SpeciesId.Torchic, 20);
        var party = new PartyState([active, reserve]);
        party.SelectActive(0);
        var voluntary = new PartyBattleSession(party, Pokemon(SpeciesId.Zigzagoon, 5), [MoveId.Tackle]);
        var voluntaryResult = voluntary.SwitchActive(1, new Sfc32Random(0x014C014Cu));

        var forcedParty = new PartyState([
            Member(0xABCDEF01, SpeciesId.Mudkip, 5, 1),
            Member(0xABCDEF02, SpeciesId.Torchic, 5),
        ]);
        forcedParty.SelectActive(0);
        var forced = new PartyBattleSession(forcedParty, Pokemon(SpeciesId.Zigzagoon, 100), [MoveId.Tackle]);
        var faintResult = forced.ResolveTurn(MoveId.Tackle, new Sfc32Random(0x12345678u));
        var awaiting = forced.Phase == PartyBattlePhase.AwaitingForcedSwitch;
        forced.ForceSwitch(1);

        return JsonSerializer.Serialize(new
        {
            voluntaryActiveSlot = voluntary.ActiveSlot,
            voluntaryPlayerExecuted = voluntaryResult.Player.Executed,
            voluntaryOpponentExecuted = voluntaryResult.Opponent.Executed,
            voluntaryOpponentPpConsumed = voluntaryResult.Opponent.Executed,
            forcedBattleStatus = faintResult.Status.ToString(),
            forcedAwaitingReplacement = awaiting,
            forcedActiveSlotAfterReplacement = forced.ActiveSlot,
            forcedReserveIdentity = forced.ActivePokemon.Personality,
            invalidTargetsRejected = InvalidTargetsRejected(),
        });
    }

    private static bool InvalidTargetsRejected()
    {
        var party = new PartyState([Member(0x30000001, SpeciesId.Mudkip, 10), Member(0x30000002, SpeciesId.Torchic, 10, 0)]);
        party.SelectActive(0);
        var session = new PartyBattleSession(party, Pokemon(SpeciesId.Zigzagoon, 5), [MoveId.Tackle]);
        try { session.SwitchActive(1, new Sfc32Random(1)); return false; }
        catch (InvalidOperationException) { return true; }
    }

    private static PartyPokemon Member(uint identity, SpeciesId species, byte level, ushort? hp = null)
    {
        var pokemon = Pokemon(species, level);
        var move = MoveId.Tackle;
        return PartyPokemon.Create(identity, pokemon, [new MoveState((int)move, MoveCatalog.Get(move).Pp, MoveCatalog.Get(move).Pp)], currentHp: hp);
    }

    private static PersistentPokemon Pokemon(SpeciesId species, byte level)
        => new(species, level, ExperienceTables.MediumSlow(level), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 1);
}

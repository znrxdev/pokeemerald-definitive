using System.Text.Json;
using Emerald.Core;

namespace Emerald.Battle;

public static class TrainerBattleTraceScenario
{
    public static string RunJson()
    {
        var playerPokemon = new PersistentPokemon(SpeciesId.Mudkip, 30, ExperienceTables.MediumSlow(30), NatureId.Hardy,
            IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);
        var player = PartyPokemon.Create(0x60000001, playerPokemon,
            [new MoveState((int)MoveId.WaterGun, MoveCatalog.Get(MoveId.WaterGun).Pp, MoveCatalog.Get(MoveId.WaterGun).Pp)]);
        var party = new PartyState([player]);
        party.SelectActive(0);
        var policy = new SourceBackedTrainerActionPolicy();
        var session = new TrainerBattleSession(party, "TRAINER_EDDIE", policy);
        var decision = policy.Decide(session.Battle);
        var beforeExp = session.PlayerParty.Snapshot().Slots[0]!.Experience;
        var first = session.ResolveTurn(MoveId.WaterGun, new Sfc32Random(0));
        var afterFirst = session.Phase.ToString();
        var activeAfterFirst = session.TrainerActiveSlot;
        var final = session.ResolveTurn(MoveId.WaterGun, new Sfc32Random(1));
        var afterExp = session.PlayerParty.Snapshot().Slots[0]!.Experience;
        return JsonSerializer.Serialize(new
        {
            trainerSymbol = session.Definition.Symbol,
            trainerPartyCount = session.TrainerParty.Count,
            firstSpeciesId = (ushort)session.TrainerParty.Slots[0]!.Pokemon.Species,
            firstLevel = session.TrainerParty.Slots[0]!.Pokemon.Level,
            secondLevel = session.TrainerParty.Slots[1]!.Pokemon.Level,
            firstMoveNames = session.TrainerParty.Slots[0]!.Moves.Select(move => MoveCatalog.Get((MoveId)move.MoveId).Name).ToArray(),
            aiFlags = (ulong)decision.Flags,
            selectedMoveName = decision.Move is { } selected ? MoveCatalog.Get(selected).Name : null,
            selectionReason = decision.Reason,
            selectionScore = decision.Score,
            selectedMoveCanFaint = decision.CanFaint,
            candidateScores = decision.CandidateScores.ToDictionary(pair => MoveCatalog.Get(pair.Key).Name, pair => pair.Value),
            experienceAwardedByTrainerSlot = session.ExperienceAwardedByTrainerSlot,
            totalTrainerExperienceAwarded = session.ExperienceAwardedByTrainerSlot.Values.Aggregate(0u, (total, value) => total + value),
            playerExperienceGained = afterExp - beforeExp,
            firstTurnStatus = first.Status.ToString(),
            phaseAfterFirst = afterFirst,
            trainerActiveSlotAfterFirst = activeAfterFirst,
            finalTurnStatus = final.Status.ToString(),
            finalPhase = session.Phase.ToString(),
            playerExperienceIncreased = session.PlayerParty.Snapshot().Slots[0]!.Experience > beforeExp,
        });
    }
}

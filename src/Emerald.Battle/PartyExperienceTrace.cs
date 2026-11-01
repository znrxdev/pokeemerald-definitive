using System.Text.Json;
using Emerald.Core;

namespace Emerald.Battle;

/// <summary>Bounded trace for active/inactive party progression and move decisions.</summary>
public static class PartyExperienceTraceScenario
{
    public static string RunJson()
    {
        var sourceMoves = new[]
        {
            new LevelUpMove(6, MoveId.MudSlap),
            new LevelUpMove(7, MoveId.Waterfall),
        };
        var pokemon = new PersistentPokemon(SpeciesId.Mudkip, 5, ExperienceTables.MediumSlow(5), NatureId.Hardy,
            IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 67);
        var reserve = PartyPokemon.Create(0x70000002, pokemon,
            [MoveState(MoveId.Tackle), MoveState(MoveId.WaterGun)]);
        var before = reserve;
        var first = ExperienceProgression.ApplyToPartyMember(reserve, 156, sourceMoves);
        var second = ExperienceProgression.ApplyToPartyMember(first.Member, 179, sourceMoves);

        var full = PartyPokemon.Create(0x70000003, pokemon,
            [MoveState(MoveId.Tackle), MoveState(MoveId.WaterGun), MoveState(MoveId.Growl), MoveState(MoveId.Leer)]);
        var pending = ExperienceProgression.ApplyToPartyMember(full, 156, [new LevelUpMove(6, MoveId.MudSlap)]);
        var pendingStatus = pending.MoveLearning?.Status.ToString();
        var resolvedStatus = pending.MoveLearning?.Resolve(0).ToString();
        var resolvedMoves = pending.MoveLearning?.Moves.Select(move => (int)move).ToArray() ?? [];

        return JsonSerializer.Serialize(new
        {
            rewardFirst = 156u,
            rewardSecond = 179u,
            beforeExperience = before.Pokemon.Experience,
            afterFirstExperience = first.Member.Pokemon.Experience,
            afterSecondExperience = second.Member.Pokemon.Experience,
            afterFirstLevel = first.Member.Pokemon.Level,
            afterSecondLevel = second.Member.Pokemon.Level,
            beforeHp = before.CurrentHp,
            afterFirstHp = first.Member.CurrentHp,
            afterSecondHp = second.Member.CurrentHp,
            afterFirstMoves = first.Member.Moves.Select(move => move.MoveId).ToArray(),
            afterSecondMoves = second.Member.Moves.Select(move => move.MoveId).ToArray(),
            pendingStatus,
            resolvedStatus,
            resolvedMoves,
            pendingExperience = pending.Member.Pokemon.Experience,
            pendingLevel = pending.Member.Pokemon.Level,
        });
    }

    private static MoveState MoveState(MoveId move)
    {
        var pp = MoveCatalog.Get(move).Pp;
        return new((int)move, pp, pp);
    }
}

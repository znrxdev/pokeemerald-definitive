using Emerald.Core;

namespace Emerald.Battle;

/// <summary>Result of one source-backed EXP transaction for one Pokémon.</summary>
public sealed record ExperienceProgressionResult(
    PersistentPokemon Pokemon,
    ushort CurrentHp,
    IReadOnlyList<MoveId> Moves,
    MoveLearningSession? MoveLearning,
    bool LevelUpOccurred,
    byte OldLevel,
    byte NewLevel);

/// <summary>
/// Shared party-member progression used by active and inactive recipients.
/// It deliberately contains no battle or party-selection side effects.
/// </summary>
public static class ExperienceProgression
{
    public static ExperienceProgressionResult Apply(
        PersistentPokemon pokemon,
        ushort currentHp,
        IEnumerable<MoveId> currentMoves,
        uint reward,
        IEnumerable<LevelUpMove>? levelUpLearnset = null)
    {
        if (reward == 0)
        {
            var unchangedMoves = currentMoves.Distinct().ToArray();
            return new(pokemon, currentHp, unchangedMoves, null, false, pokemon.Level, pokemon.Level);
        }

        var moves = currentMoves.Distinct().ToList();
        if (moves.Count > 4) throw new ArgumentException("A Pokémon can have at most four distinct moves.", nameof(currentMoves));
        foreach (var move in moves) _ = MoveCatalog.Get(move);

        var oldLevel = pokemon.Level;
        var newExperience = checked(pokemon.Experience + reward);
        var newLevel = ExperienceTables.GetLevel(newExperience, SpeciesCatalog.Get(pokemon.Species).GrowthRate);
        var updatedPokemon = pokemon with { Experience = newExperience, Level = newLevel };
        var updatedHp = currentHp;
        MoveLearningSession? moveLearning = null;

        if (newLevel > oldLevel)
        {
            var oldMaxHp = pokemon.CalculateStats().Hp;
            var newMaxHp = updatedPokemon.CalculateStats().Hp;
            updatedHp = (ushort)Math.Min(newMaxHp, currentHp + Math.Max(0, newMaxHp - oldMaxHp));

            if (levelUpLearnset is not null)
            {
                moveLearning = new MoveLearningSession(oldLevel, newLevel, moves, levelUpLearnset);
                while (moveLearning.Status == MoveLearningStatus.Pending && moveLearning.PendingMove is not null && moveLearning.Moves.Count < 4)
                    moveLearning.Resolve();
                moves = moveLearning.Moves.ToList();
            }
        }

        return new(updatedPokemon, updatedHp, moves, moveLearning, newLevel > oldLevel, oldLevel, newLevel);
    }

    public static PartyExperienceProgressionResult ApplyToPartyMember(
        PartyPokemon member,
        uint reward,
        IEnumerable<LevelUpMove>? levelUpLearnset = null)
    {
        var result = Apply(member.Pokemon, member.CurrentHp,
            member.Moves.Select(move => (MoveId)move.MoveId), reward, levelUpLearnset);
        var existingMoves = member.Moves.ToDictionary(move => (MoveId)move.MoveId);
        var moves = result.Moves.Select(move => existingMoves.TryGetValue(move, out var existing) ? existing : ToMoveState(move)).ToArray();
        var updated = member with
        {
            Pokemon = result.Pokemon,
            CurrentHp = result.CurrentHp,
            Moves = moves,
        };
        return new(updated, result.MoveLearning, result.LevelUpOccurred, result.OldLevel, result.NewLevel);
    }

    private static MoveState ToMoveState(MoveId move)
    {
        var pp = MoveCatalog.Get(move).Pp;
        return new((int)move, pp, pp);
    }
}

public sealed record PartyExperienceProgressionResult(
    PartyPokemon Member,
    MoveLearningSession? MoveLearning,
    bool LevelUpOccurred,
    byte OldLevel,
    byte NewLevel);

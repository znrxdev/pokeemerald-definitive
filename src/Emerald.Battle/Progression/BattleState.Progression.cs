using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    public void FinalizeDeferredVictory()
    {
        RequireSingles();
        if (Status != BattleStatus.Won)
            throw new InvalidOperationException("A deferred victory is not ready to finalize.");
        if (CurrentOpponentRewarded)
            return;
        AwardExperience(ExperienceReward.For(OwnedOpponent));
    }

    /// <summary>Applies one legitimate defeated-Pokémon reward to the active player.</summary>
    public void AwardExperience(uint reward, IEnumerable<LevelUpMove>? levelUpLearnset = null)
    {
        RequireSingles();
        if (Status is not (BattleStatus.Won or BattleStatus.Captured))
            throw new InvalidOperationException("Experience requires a genuine victory or capture.");
        if (CurrentOpponentRewarded)
            throw new InvalidOperationException("The current defeated opponent has already paid its experience reward.");
        if (reward == 0)
        {
            CurrentOpponentRewarded = true;
            return;
        }
        ExperienceGained = checked(ExperienceGained + reward);
        var result = ExperienceProgression.Apply(OwnedPlayer, PlayerHp, _playerMoves, reward, levelUpLearnset ?? _levelUpLearnset);
        Acting.OwnedPokemon = result.Pokemon;
        PlayerHp = result.CurrentHp;
        _playerMoves.Clear();
        _playerMoves.AddRange(result.Moves);
        MoveLearning = result.MoveLearning;
        if (MoveLearning is not null)
            SyncLearnedMoves();
        LevelUpOccurred |= result.LevelUpOccurred;
        CurrentOpponentRewarded = true;
        LastMessage = result.LevelUpOccurred
            ? $"{Player.GetSpeciesFacts().Name} grew to level {result.NewLevel}"
            : $"{Player.GetSpeciesFacts().Name} gained {reward} EXP";
    }

    private void FinalizeVictory()
    {
        AwardExperience(ExperienceReward.For(Opponent));
    }

    public void AwardEffort(EffortValues yield, int perStatCap)
    {
        RequireSingles();
        if (Status is not (BattleStatus.Won or BattleStatus.Captured) || _effortAwarded)
            throw new InvalidOperationException("Effort reward requires one genuine unrewarded victory or capture.");
        if (perStatCap is < 1 or > 255)
            throw new ArgumentOutOfRangeException(nameof(perStatCap));
        Acting.OwnedPokemon = OwnedPlayer with
        {
            EVs = SourceProgressionRules.AddEffort(OwnedPlayer.EVs, yield, perStatCap)
        };
        _effortAwarded = true;
    }

    public MoveLearningStatus ResolveMoveLearning(int? replacementSlot = null)
    {
        RequireSingles();
        if (MoveLearning is null)
            throw new InvalidOperationException("No level-up move is pending.");
        var status = MoveLearning.Resolve(replacementSlot);
        SyncLearnedMoves();
        return status;
    }

    public MoveLearningStatus CancelMoveLearning()
    {
        RequireSingles();
        if (MoveLearning is null)
            throw new InvalidOperationException("No level-up move is pending.");
        var status = MoveLearning.CancelPendingMove();
        SyncLearnedMoves();
        return status;
    }

    private void ResolveAvailableMoveLearning()
    {
        while (MoveLearning is { Status: MoveLearningStatus.Pending, PendingMove: not null } && MoveLearning.Moves.Count < 4)
            MoveLearning.Resolve();
        SyncLearnedMoves();
    }

    private void SyncLearnedMoves()
    {
        if (MoveLearning is null)
            return;
        _playerMoves.Clear();
        _playerMoves.AddRange(MoveLearning.Moves);
        foreach (var move in _playerMoves)
            if (!PlayerPp.ContainsKey(move))
                PlayerPp[move] = MoveCatalog.Get(move).Pp;
        foreach (var move in PlayerPp.Keys.Except(_playerMoves).ToArray())
            PlayerPp.Remove(move);
    }
}

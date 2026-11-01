using Emerald.Core;

namespace Emerald.Battle;

public readonly record struct LevelUpMove(byte Level, MoveId Move);

public enum MoveLearningStatus : byte
{
    Pending,
    NeedsReplacement,
    Completed,
    Cancelled,
}

/// <summary>Deterministic counterpart of Expansion's level-up learn loop.</summary>
public sealed class MoveLearningSession
{
    private readonly Queue<MoveId> _pending;
    private readonly List<MoveId> _moves;

    public MoveLearningSession(byte oldLevel, byte newLevel, IEnumerable<MoveId> currentMoves, IEnumerable<LevelUpMove> learnset)
    {
        if (oldLevel > newLevel || newLevel is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(newLevel));
        _moves = currentMoves.ToList();
        if (_moves.Count > 4 || _moves.Distinct().Count() != _moves.Count) throw new ArgumentException("A Pokémon can have at most four distinct moves.", nameof(currentMoves));
        _pending = new Queue<MoveId>(learnset.Where(x => x.Level > oldLevel && x.Level <= newLevel && !_moves.Contains(x.Move)).Select(x => x.Move));
        Status = _pending.Count == 0 ? MoveLearningStatus.Completed : MoveLearningStatus.Pending;
    }

    public IReadOnlyList<MoveId> Moves => _moves;
    public MoveLearningStatus Status { get; private set; }
    public MoveId? PendingMove => _pending.Count == 0 ? null : _pending.Peek();

    /// <summary>Accepts a free slot or a replacement slot (0..3); null cancels the current move.</summary>
    public MoveLearningStatus Resolve(int? replacementSlot = null)
    {
        if (Status is MoveLearningStatus.Completed or MoveLearningStatus.Cancelled) return Status;
        if (_pending.Count == 0) { Status = MoveLearningStatus.Completed; return Status; }
        if (_moves.Count < 4)
        {
            if (replacementSlot is not null) throw new ArgumentException("A replacement slot is not needed while a free slot exists.", nameof(replacementSlot));
            _moves.Add(_pending.Dequeue());
        }
        else
        {
            if (replacementSlot is null) { Status = MoveLearningStatus.NeedsReplacement; return Status; }
            if (replacementSlot is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(replacementSlot));
            _moves[replacementSlot.Value] = _pending.Dequeue();
        }
        Status = _pending.Count == 0 ? MoveLearningStatus.Completed : MoveLearningStatus.Pending;
        return Status;
    }

    public MoveLearningStatus CancelPendingMove()
    {
        if (Status is MoveLearningStatus.Completed or MoveLearningStatus.Cancelled) return Status;
        if (_pending.Count > 0) _pending.Dequeue();
        Status = _pending.Count == 0 ? MoveLearningStatus.Completed : MoveLearningStatus.Pending;
        return Status;
    }
}

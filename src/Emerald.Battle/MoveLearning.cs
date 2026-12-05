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
        _moves = ValidateMoves(currentMoves);
        _pending = new Queue<MoveId>(learnset.Where(x => x.Level > oldLevel && x.Level <= newLevel && !_moves.Contains(x.Move)).Select(x => x.Move));
        Status = _pending.Count == 0 ? MoveLearningStatus.Completed : MoveLearningStatus.Pending;
    }

    private MoveLearningSession(IEnumerable<MoveId> currentMoves,MoveId reminder)
    {
        _moves=ValidateMoves(currentMoves);
        if((int)reminder==0||_moves.Contains(reminder))
            throw new ArgumentException("The reminder must be a nonempty, unknown move.",nameof(reminder));
        _=MoveCatalog.Get(reminder);
        _pending=new([reminder]);
        Status=MoveLearningStatus.Pending;
    }

    /// <summary>Reuses the same resolution and replacement rules for an eligible source-backed reminder.
    /// The caller verifies learnset eligibility; no artificial old/new levels are supplied.</summary>
    public static MoveLearningSession ForReminder(IEnumerable<MoveId> currentMoves,MoveId move)=>new(currentMoves,move);

    private static List<MoveId> ValidateMoves(IEnumerable<MoveId> moves)
    {
        var result=moves.ToList();
        if(result.Count>4||result.Distinct().Count()!=result.Count)
            throw new ArgumentException("A Pokémon can have at most four distinct moves.",nameof(moves));
        return result;
    }

    public IReadOnlyList<MoveId> Moves => _moves;
    public MoveLearningStatus Status { get; private set; }
    public MoveId? PendingMove => _pending.Count == 0 ? null : _pending.Peek();
    public bool CanReplace(int slot)=>_moves.Count==4&&slot is >=0 and <4&&SourceMoveLearningRules005.CanForget(_moves[slot]);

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
            if(!CanReplace(replacementSlot.Value))throw new InvalidOperationException("HM moves can't be forgotten.");
            _moves[replacementSlot.Value] = _pending.Dequeue();
        }
        return Advance();
    }

    public MoveLearningStatus CancelPendingMove()
    {
        if (Status is MoveLearningStatus.Completed or MoveLearningStatus.Cancelled) return Status;
        if (_pending.Count > 0) _pending.Dequeue();
        return Advance();
    }

    private MoveLearningStatus Advance()
    {
        while (_pending.TryPeek(out var move) && _moves.Contains(move)) _pending.Dequeue();
        return Status = _pending.Count == 0 ? MoveLearningStatus.Completed : MoveLearningStatus.Pending;
    }
}

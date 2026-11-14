using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Application;

public sealed record EvolutionEntry105(int Slot, uint Personality, SpeciesId Species, byte Level);
public sealed record EvolutionProposal105(int Slot, PartyPokemon Before, PartyPokemon After,
    IReadOnlyList<MoveId> EligibleMoves);
public sealed record EvolutionResult105(int Slot, SpeciesId Before, SpeciesId After, bool Canceled);

/// <summary>Postbattle evolution ownership, independent of scene rendering and audio.</summary>
public sealed class BattleEvolutionBatch105
{
    private readonly ApplicationGameState _state;
    private readonly Queue<EvolutionEntry105> _entry;
    private readonly List<EvolutionResult105> _results = [];
    private PartyPokemon? _owned;
    private Queue<MoveId> _moves = new();
    private MoveLearningSession? _learning;
    private bool _committed;

    public BattleEvolutionBatch105(ApplicationGameState state, IEnumerable<EvolutionEntry105> beforeBattle)
    {
        _state = state;
        var entries = beforeBattle.OrderBy(entry => entry.Slot).ToArray();
        if (entries.Any(entry => entry.Slot is < 0 or >= PartyState.MaxPartySize || entry.Level is < 1 or > 100) ||
            entries.Select(entry => entry.Slot).Distinct().Count() != entries.Length ||
            entries.Select(entry => entry.Personality).Distinct().Count() != entries.Length)
            throw new ArgumentException("Evolution requires a unique legal battle-entry party.", nameof(beforeBattle));
        _entry = new(entries);
        Next();
    }

    public static IReadOnlyList<EvolutionEntry105> Capture(PartyState party) => party.Slots
        .Select((member, slot) => member is null ? null
            : new EvolutionEntry105(slot, member.Personality, member.Pokemon.Species, member.Pokemon.Level))
        .OfType<EvolutionEntry105>().ToArray();

    public EvolutionProposal105? Current { get; private set; }
    public bool Committed => _committed;
    public bool Complete => Current is null && Failure is null;
    public string? Failure { get; private set; }
    public MoveId? PendingMove => _learning?.PendingMove;
    public IReadOnlyList<EvolutionResult105> Results => _results.AsReadOnly();

    private void Next()
    {
        Current = null;
        _owned = null;
        _committed = false;
        _learning = null;
        _moves.Clear();
        while (_entry.TryDequeue(out var entry))
        {
            var before = _state.Party.Slots[entry.Slot];
            if (before is null || before.Personality != entry.Personality ||
                before.Pokemon.Species != entry.Species ||
                SourceEvolutionRules105.LevelTarget(before, entry.Level) is not { } target)
                continue;
            var after = SourceEvolutionRules105.PrepareByLevel(before, entry.Level);
            if (after is null)
            {
                Failure = $"Evolution ability slot is unknown for personality {before.Personality:X8}.";
                return;
            }
            var moves = SourceEvolutionRules105.EvolutionMoves(target, after.Pokemon.Level)
                .Select(move => (MoveId)move.MoveId).Distinct()
                .Where(move => before.Moves.All(old => old.MoveId != (int)move)).ToArray();
            foreach (var move in moves)
            {
                _ = MoveCatalog.Get(move);
                _ = BattleSourceRules.Priority(move);
                _ = SourceCriticalRules.Move(move);
            }
            Current = new(entry.Slot, before, after, moves);
            _owned = before;
            _moves = new(moves);
            return;
        }
    }

    /// <summary>Called after the evolved cry, at the source congratulations boundary.</summary>
    public void Commit()
    {
        var proposal = Current ?? throw new InvalidOperationException("No evolution owns the party.");
        ValidateOwner();
        if (_committed) return;
        _state.Party.UpdateSlot(proposal.Slot, _ => proposal.After);
        _owned = proposal.After;
        _state.CampaignServices005?.Acquisition006?.Pokedex?.RegisterCaught(proposal.After.Pokemon.Species);
        _committed = true;
    }

    /// <summary>Enter one source evolution move after acknowledging the congratulations.</summary>
    public MoveId? BeginNextMove()
    {
        ValidateOwner();
        if (!_committed) throw new InvalidOperationException("Evolution must commit before learning.");
        if (_learning?.PendingMove is not null) return _learning.PendingMove;
        _learning = _moves.TryDequeue(out var move)
            ? MoveLearningSession.ForReminder(_owned!.Moves.Select(value => (MoveId)value.MoveId), move)
            : null;
        return _learning?.PendingMove;
    }

    public void ResolveMove(int? replacementSlot = null, bool decline = false)
    {
        ValidateOwner();
        if (!_committed || _learning?.PendingMove is null)
            throw new InvalidOperationException("No evolution move is awaiting a decision.");
        if (decline)
        {
            _learning.CancelPendingMove();
            return;
        }
        _learning.Resolve(replacementSlot);
        if (_learning.Status == MoveLearningStatus.NeedsReplacement) return;
        var moves = MovePpPersistence.Learn(_owned!.Moves, _learning.Moves);
        var updated = (_owned with { Moves = Array.AsReadOnly(moves) }).Validate();
        _state.Party.UpdateSlot(Current!.Slot, _ => updated);
        _owned = updated;
    }

    public void Finish(bool canceled = false)
    {
        var proposal = Current ?? throw new InvalidOperationException("No evolution to finish.");
        ValidateOwner();
        if (canceled && _committed || !canceled && (!_committed || _moves.Count != 0 || PendingMove is not null))
            throw new InvalidOperationException("The evolution continuation is unsettled.");
        _results.Add(new(proposal.Slot, proposal.Before.Pokemon.Species,
            canceled ? proposal.Before.Pokemon.Species : proposal.After.Pokemon.Species, canceled));
        Next();
    }

    private void ValidateOwner()
    {
        if (Current is null || !ReferenceEquals(_owned, _state.Party.Slots[Current.Slot]))
            throw new InvalidOperationException("The evolving party slot changed outside its owner.");
    }
}

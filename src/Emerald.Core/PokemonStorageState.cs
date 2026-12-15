using System.Text.Json;
namespace Emerald.Core;

public readonly record struct StorageSlot(int Box, int Position);
public sealed record StoredPokemon(StorageSlot Slot, PartyPokemon Member);
public sealed record PokemonStorageSnapshot(int CurrentBox, IReadOnlyList<StoredPokemon> Members);

public static class PokemonStorageRules
{
    private sealed record Profile(int Schema, int BoxCount, int Rows, int Columns, bool SwapIntoParty, bool BlockHmSwap, int[] HmMoves);
    private static readonly Profile Data = Load();
    private static Profile Load()
    {
        using var stream = typeof(PokemonStorageRules).Assembly.GetManifestResourceStream("Emerald.Core.Data.storage-rules.json")!;
        var data = JsonSerializer.Deserialize<Profile>(stream)!;
        if (data.Schema != 1)
            throw new InvalidDataException("Unknown source storage profile.");
        return data;
    }
    public static int BoxCount => Data.BoxCount;
    public static int BoxSize => Data.Rows * Data.Columns;
    public static int BoxColumns => Data.Columns;
    public static int BoxRows => Data.Rows;
    public static bool SwapIntoParty => Data.SwapIntoParty;
    public static bool CanSwapOut(PartyPokemon member) => !Data.BlockHmSwap || !member.Moves.Any(m => Data.HmMoves.Contains(m.MoveId));
}

/// <summary>Session-owned source-capacity storage, shared by encounters. Reuses the
/// existing Pokémon record; HP/status remain because this source's BoxPokemon stores them.
/// No disk save, native box layout or full PC management UI is implied.</summary>
public sealed class PokemonStorageState
{
    private readonly PartyPokemon?[] _members = new PartyPokemon?[PokemonStorageRules.BoxCount * PokemonStorageRules.BoxSize];
    public int CurrentBox
    {
        get; private set;
    }
    public int Count => _members.Count(m => m is not null);
    public bool Contains(uint identity) => _members.Any(m => m?.Personality == identity);
    public void SelectBox(int box)
    {
        if (box < 0 || box >= PokemonStorageRules.BoxCount)
            throw new ArgumentOutOfRangeException(nameof(box));
        CurrentBox = box;
    }
    private static int Index(StorageSlot slot)
    {
        if (slot.Box < 0 || slot.Box >= PokemonStorageRules.BoxCount || slot.Position < 0 || slot.Position >= PokemonStorageRules.BoxSize)
            throw new ArgumentOutOfRangeException(nameof(slot));
        return slot.Box * PokemonStorageRules.BoxSize + slot.Position;
    }
    public PartyPokemon? Get(StorageSlot slot) => _members[Index(slot)];
    public bool TryFindFree(out StorageSlot slot)
    {
        for (int offset = 0; offset < PokemonStorageRules.BoxCount; offset++)
        {
            int box = (CurrentBox + offset) % PokemonStorageRules.BoxCount;
            for (int position = 0; position < PokemonStorageRules.BoxSize; position++)
            {
                slot = new(box, position);
                if (_members[Index(slot)] is null)
                    return true;
            }
        }
        slot = default;
        return false;
    }
    public void Deposit(StorageSlot slot, PartyPokemon member)
        => Store(slot, member, true);
    /// <summary>SetPlacedMonData/SetBoxMonAt with effective OW_PC_HEAL=GEN9.
    /// PC placement preserves PP; sending a newly caught Pokémon uses Deposit instead.</summary>
    public void PlaceFromPc(StorageSlot slot, PartyPokemon member)
        => Store(slot, member, false);
    private void Store(StorageSlot slot, PartyPokemon member, bool restorePp)
    {
        ValidateBoxed(member);
        int index = Index(slot);
        if (_members[index] is not null)
            throw new InvalidOperationException("Storage destination is occupied.");
        if (Contains(member.Personality))
            throw new InvalidOperationException("This Pokémon identity is already stored.");
        // CopyMonToPC explicitly calls MonRestorePP before copying the boxed data.
        _members[index] = restorePp ? member with
        {
            Moves = member.RestoredMoves()
        } : member;
    }
    public void HealAll()
    {
        for (int i = 0; i < _members.Length; i++)
            if (_members[i] is { } member)
                _members[i] = member.Heal();
    }

    public void Remove(StorageSlot slot)
    {
        int index = Index(slot);
        if (_members[index] is null)
            throw new InvalidOperationException("Storage slot is empty.");
        _members[index] = null;
    }

    public void Move(StorageSlot source, StorageSlot destination)
    {
        int from = Index(source);
        int to = Index(destination);
        var member = _members[from] ?? throw new InvalidOperationException("Storage slot is empty.");
        if (from == to)
            return;
        if (_members[to] is not null)
            throw new InvalidOperationException("Storage destination is occupied.");
        _members[to] = member;
        _members[from] = null;
    }
    public void SwapFromPc(StorageSlot first, StorageSlot second)
    {
        int a = Index(first), b = Index(second);
        if (_members[a] is null)
            throw new InvalidOperationException("Storage slot is empty.");
        (_members[a], _members[b]) = (_members[b], _members[a]);
    }
    public bool TryMoveBoxGroup(IReadOnlyList<(StorageSlot From, StorageSlot To, PartyPokemon Member)> moves)
    {
        if (moves.Count == 0)
            return false;
        var sources = new HashSet<int>();
        var destinations = new HashSet<int>();
        var plan = moves.Select(move => (From: Index(move.From), To: Index(move.To), move.Member)).ToArray();
        foreach (var move in plan)
        {
            if (!sources.Add(move.From) || !destinations.Add(move.To) || !ReferenceEquals(_members[move.From], move.Member))
                return false;
        }
        if (plan.Any(move => _members[move.To] is not null && !sources.Contains(move.To)))
            return false;
        foreach (var move in plan)
            _members[move.From] = null;
        foreach (var move in plan)
            _members[move.To] = move.Member;
        return true;
    }
    public void ReplaceFromPc(StorageSlot slot, PartyPokemon expected, PartyPokemon replacement)
    {
        int index = Index(slot);
        ValidateBoxed(replacement);
        if (!ReferenceEquals(_members[index], expected))
            throw new InvalidOperationException("Storage member changed before placement.");
        if (_members.Where((_, i) => i != index).Any(mon => mon?.Personality == replacement.Personality))
            throw new InvalidOperationException("Duplicate boxed Pokémon identity.");
        _members[index] = replacement;
    }

    public PokemonStorageSnapshot Snapshot() => new(CurrentBox, Array.AsReadOnly(_members.Select((member, index) => member is null ? null : new StoredPokemon(new(index / PokemonStorageRules.BoxSize, index % PokemonStorageRules.BoxSize), member)).OfType<StoredPokemon>().ToArray()));
    public void RestoreInPlace(PokemonStorageSnapshot checkpoint)
    {
        var validated = FromCheckpoint(checkpoint);
        Array.Copy(validated._members, _members, _members.Length);
        CurrentBox = validated.CurrentBox;
    }
    /// <summary>Restore stored state, without repeating the PP-restoring deposit
    /// operation. The new owner is published only after every slot is valid.</summary>
    public static PokemonStorageState FromCheckpoint(PokemonStorageSnapshot checkpoint)
    {
        if (checkpoint.CurrentBox < 0 || checkpoint.CurrentBox >= PokemonStorageRules.BoxCount || checkpoint.Members is null)
            throw new InvalidDataException("Invalid storage checkpoint.");
        var restored = new PokemonStorageState();
        var identities = new HashSet<uint>();
        foreach (var stored in checkpoint.Members)
        {
            if (stored is null || stored.Member is null)
                throw new InvalidDataException("Missing stored Pokémon.");
            int index = Index(stored.Slot);
            var member = stored.Member;
            ValidateBoxed(member);
            if (restored._members[index] is not null || !identities.Add(member.Personality))
                throw new InvalidDataException("Duplicate storage slot or Pokémon identity.");
            restored._members[index] = member with
            {
                Moves = Array.AsReadOnly(member.Moves.ToArray())
            };
        }
        restored.CurrentBox = checkpoint.CurrentBox;
        return restored;
    }

    private static void ValidateBoxed(PartyPokemon member)
    {
        member.Validate();
        if (member.HeldMail002 is not null)
            throw new InvalidOperationException("Remove the MAIL before storing this POKéMON.");
    }
}

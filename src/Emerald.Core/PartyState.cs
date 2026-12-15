using System.Text.Json.Serialization;
namespace Emerald.Core;

public readonly record struct MoveState(int MoveId, byte CurrentPp, byte MaxPp);

/// <summary>
/// Save-facing party member state. Expansion's stable per-mon identity is the
/// personality value; battle-local stat stages and volatile effects do not live here.
/// </summary>
public sealed record PartyPokemon(
    uint Personality,
    PersistentPokemon Pokemon,
    ushort CurrentHp,
    IReadOnlyList<MoveState> Moves,
    PersistentStatus Status)
{
    /// <summary>Absent in legacy data; populated explicitly for source-owned campaign acquisitions.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public uint? OriginalTrainerId
    {
        get; init;
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PokemonOrigin? Origin005
    {
        get; init;
    }

    /// <summary>Null means the source species name is displayed. The saved
    /// nickname is deliberately separate from PersistentPokemon.Species.</summary>
    public string? Nickname
    {
        get; init;
    }
    public ItemId? HeldItem
    {
        get; init;
    }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WrittenMail? HeldMail002
    {
        get; init;
    }
    /// <summary>Native packed strain/days byte. Null preserves absent legacy ownership.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public byte? Pokerus
    {
        get; init;
    }
    /// <summary>Explicit native ability slot recorded prospectively. Legacy identity keeps null.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public byte? AbilitySlot105
    {
        get; init;
    }
    /// <summary>Prospective bound on possible native slots. Null retains unknown legacy history.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public byte? AbilitySlotMask107
    {
        get; init;
    }

    public ushort MaxHp => Pokemon.CalculateStats().Hp;
    public bool IsFainted => CurrentHp == 0;

    public PartyPokemon Validate()
    {
        if (Pokemon.HasBattleForm)
            throw new InvalidDataException("A temporary battle form cannot occupy a party or PC slot.");
        if (AbilitySlot105 is { } slot &&
            !EvolutionRules.ValidateAbilitySlot(Pokemon.Species, Pokemon.AbilityId, slot))
            throw new InvalidDataException("The explicit ability slot disagrees with its species and ability.");
        if (AbilitySlotMask107 is { } mask &&
            !EvolutionRules.ValidateAbilitySlotMask(Pokemon.Species, Pokemon.AbilityId, mask, AbilitySlot105))
            throw new InvalidDataException("The ability-slot possibility mask is incompatible with its current identity.");
        if (Moves.Count > 4)
            throw new ArgumentOutOfRangeException(nameof(Moves), "Expansion parties have at most four moves per Pokémon.");
        if (CurrentHp > MaxHp)
            throw new ArgumentOutOfRangeException(nameof(CurrentHp));
        if (Moves.Any(move => move.CurrentPp > move.MaxPp))
            throw new ArgumentException("Current PP cannot exceed max PP.", nameof(Moves));
        if (Moves.Select(move => move.MoveId).Distinct().Count() != Moves.Count)
            throw new ArgumentException("Duplicate moves are not valid in a party slot.", nameof(Moves));
        if (Nickname is not null)
            NicknameRules.Validate(Nickname);
        if (HeldMail002 is { } mail && (HeldItem != mail.Item || Origin005?.IsEgg == true))
            throw new InvalidDataException("The letter does not match the party carrier and held item.");
        if (Origin005 is { } origin)
        {
            origin.Validate();
            if (OriginalTrainerId is null || origin.MetLevel > Pokemon.Level)
                throw new InvalidDataException("Pokémon origin disagrees with OTID or level.");
        }
        return this;
    }

    internal IReadOnlyList<MoveState> RestoredMoves() =>
        Array.AsReadOnly(Moves.Select(move => move with { CurrentPp = move.MaxPp }).ToArray());

    public PartyPokemon Heal() => this with
    {
        CurrentHp = MaxHp,
        Status = default,
        Moves = RestoredMoves()
    };

    public PartyPokemon WithNickname(string? nickname) => this with { Nickname = NicknameRules.Normalize(nickname) };

    public static PartyPokemon Create(
        uint personality,
        PersistentPokemon pokemon,
        IEnumerable<MoveState> moves,
        PersistentStatus status = default,
        ushort? currentHp = null,
        ItemId? heldItem = null)
    {
        var member = new PartyPokemon(personality, pokemon, currentHp ?? pokemon.CalculateStats().Hp, moves.ToArray(), status);
        return member.Validate() with
        {
            HeldItem = heldItem
        };
    }
}

public sealed record PartyPokemonSnapshot(
    int Slot,
    uint Personality,
    SpeciesId Species,
    byte Level,
    uint Experience,
    ushort Hp,
    ushort MaxHp,
    IReadOnlyList<MoveState> Moves,
    PersistentStatus Status,
    bool Fainted,
    string? Nickname)
{
    public ItemId? HeldItem
    {
        get; init;
    }
    /// <summary>Native packed strain/days byte. Null preserves absent legacy ownership.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public byte? Pokerus
    {
        get; init;
    }
}

// HeldItem is an init-only extension so existing snapshot consumers remain
// source-compatible while source trainer objects such as Roxanne's Nosepass
// retain their validated held-item identity.

public sealed record PartyStateSnapshot(int ActiveSlot, IReadOnlyList<PartyPokemonSnapshot?> Slots);

/// <summary>
/// Ordered six-slot party boundary matching Expansion's PARTY_SIZE. Empty slots
/// are represented explicitly; mutation is limited to validated slot operations.
/// </summary>
public sealed class PartyState
{
    public const int MaxPartySize = 6;
    private readonly PartyPokemon?[] _slots = new PartyPokemon?[MaxPartySize];
    private int _activeSlot = -1;

    public PartyState(IEnumerable<PartyPokemon?>? slots = null)
    {
        if (slots is null)
            return;
        var initial = slots.ToArray();
        if (initial.Length > MaxPartySize)
            throw new ArgumentOutOfRangeException(nameof(slots), "Expansion PARTY_SIZE is six.");
        for (var i = 0; i < initial.Length; i++)
            SetSlot(i, initial[i]);
    }

    /// <summary>Preserves a fainted active slot after a confirmed defeat; this is
    /// restoration, not permission to select a fainted battler for a new action.</summary>
    public static PartyState FromPersistentState(PartyPokemon?[] slots, int activeSlot)
    {
        if (slots.Length != MaxPartySize || activeSlot is < -1 or >= MaxPartySize
            || activeSlot >= 0 && slots[activeSlot] is null)
            throw new InvalidDataException("Invalid persistent party slots or active identity.");
        return new PartyState(slots) { _activeSlot = activeSlot };
    }

    public int ActiveSlot => _activeSlot;
    public PartyPokemon? Active => _activeSlot >= 0 ? _slots[_activeSlot] : null;
    public IReadOnlyList<PartyPokemon?> Slots => Array.AsReadOnly(_slots);
    public int Count => _slots.Count(member => member is not null);

    public int Add(PartyPokemon member)
    {
        member.Validate();
        var slot = Array.FindIndex(_slots, memberAtSlot => memberAtSlot is null);
        if (slot < 0)
            throw new InvalidOperationException("The party is full.");
        AssignSlot(slot, member);
        return slot;
    }

    public void SetSlot(int slot, PartyPokemon? member)
    {
        ValidateSlot(slot);
        AssignSlot(slot, member?.Validate());
    }

    private void AssignSlot(int slot, PartyPokemon? member)
    {
        if (member is not null && _slots.Where((_, index) => index != slot)
            .Any(existing => existing?.Personality == member.Personality))
            throw new InvalidOperationException($"Party identity 0x{member.Personality:X8} is already present.");
        if (member is null && _activeSlot == slot)
            _activeSlot = -1;
        _slots[slot] = member;
    }

    public void SwapSlots(int first, int second)
    {
        ValidateSlot(first);
        ValidateSlot(second);
        if (_slots[first] is null || _slots[second] is null)
            throw new InvalidOperationException("Party swap requires two occupied slots.");

        (_slots[first], _slots[second]) = (_slots[second], _slots[first]);
        _activeSlot = FirstUsableSlot();
    }

    public void RemoveAndCompact(int slot)
    {
        RemoveForPc(slot);
        CompactForPc();
    }

    /// <summary>Native PurgeMonOrBoxMon leaves a hole until the PC finishes its messages.</summary>
    public void RemoveForPc(int slot)
    {
        ValidateSlot(slot);
        if (_slots[slot] is null)
            throw new InvalidOperationException("Cannot remove an empty slot.");
        _slots[slot] = null;
        if (_activeSlot == slot)
            _activeSlot = FirstUsableSlot();
    }

    public void MoveToEmptySlotForPc(int from, int to)
    {
        ValidateSlot(from);
        ValidateSlot(to);
        if (_slots[from] is not { } member || _slots[to] is not null)
            throw new InvalidOperationException("PC placement requires an occupied source and an empty destination.");
        _slots[to] = member;
        _slots[from] = null;
        if (_activeSlot == from)
            _activeSlot = to;
    }

    public void CompactForPc()
    {
        uint? active = Active?.Personality;
        var remaining = _slots.OfType<PartyPokemon>().ToArray();
        Array.Clear(_slots);
        Array.Copy(remaining, _slots, remaining.Length);
        _activeSlot = Array.FindIndex(_slots, member => member is { IsFainted: false } &&
            member.Personality == active);
        if (_activeSlot < 0)
            _activeSlot = FirstUsableSlot();
    }

    public void UpdateSlot(int slot, Func<PartyPokemon, PartyPokemon> update)
    {
        ValidateSlot(slot);
        var current = _slots[slot] ?? throw new InvalidOperationException("Cannot update an empty party slot.");
        SetSlot(slot, update(current));
    }

    public void UpdateNickname(int slot, string? nickname)
        => UpdateSlot(slot, member => member.WithNickname(nickname));

    /// <summary>Ordinary party portion of HealPlayerParty: HP, persistent status and stored PP capacity.</summary>
    public void HealAll()
    {
        for (int i = 0; i < MaxPartySize; i++)
            if (_slots[i] is not null)
                UpdateSlot(i, member => member.Heal());
    }

    public bool TrySelectActive(int slot)
    {
        if (!IsSelectable(slot))
            return false;
        _activeSlot = slot;
        return true;
    }

    public void SelectActive(int slot)
    {
        if (!TrySelectActive(slot))
            throw new InvalidOperationException("The selected party slot is empty, fainted or invalid.");
    }

    private int FirstUsableSlot() => Array.FindIndex(_slots, member => member is { IsFainted: false });

    public bool IsSelectable(int slot) => slot >= 0 && slot < MaxPartySize && _slots[slot] is { IsFainted: false };

    public IReadOnlyList<int> UsableSlots(bool includeActive = true)
        => Enumerable.Range(0, MaxPartySize).Where(slot => IsSelectable(slot) && (includeActive || slot != _activeSlot)).ToArray();

    public PartyStateSnapshot Snapshot()
    {
        var slots = _slots.Select((member, slot) =>
        {
            if (member is null)
                return (PartyPokemonSnapshot?)null;
            return new PartyPokemonSnapshot(slot, member.Personality, member.Pokemon.Species,
                member.Pokemon.Level, member.Pokemon.Experience, member.CurrentHp, member.MaxHp,
                member.Moves.ToArray(), member.Status, member.IsFainted, member.Nickname)
            {
                HeldItem = member.HeldItem,
                Pokerus = member.Pokerus
            };
        }).ToArray();
        return new PartyStateSnapshot(_activeSlot, slots);
    }

    private static void ValidateSlot(int slot)
    {
        if (slot is < 0 or >= MaxPartySize)
            throw new ArgumentOutOfRangeException(nameof(slot));
    }
}

public static class NicknameRules
{
    // include/constants/global.h: POKEMON_NAME_LENGTH 12 in this checkout.
    public const int MaxLength = 12;

    public static string? Normalize(string? nickname)
    {
        if (nickname is null)
            return null;
        Validate(nickname);
        return nickname;
    }

    public static void Validate(string nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname) || nickname.Length > MaxLength)
            throw new ArgumentException($"A Pokémon nickname must contain 1-{MaxLength} characters.", nameof(nickname));
        if (nickname.Any(character => !(char.IsLetterOrDigit(character) || character is ' ' or '.' or ',' or '!' or '?' or '-' or '\'' or '/' or '♂' or '♀' or '…' or '“' or '”' or '‘')))
            throw new ArgumentException("The nickname contains a character outside the configured source character subset.", nameof(nickname));
    }
}

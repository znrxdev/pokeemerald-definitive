namespace Emerald.Core;

/// <summary>Small save-facing inventory boundary for source-confirmed story rewards.</summary>
public enum ItemId : ushort
{
    // Mirrors include/constants/items.h (ITEM_POKE_BALL = 1).
    PokeBall = 1,
    // Mirrors include/constants/items.h (ITEM_GREAT_BALL = 2).
    GreatBall = 2,
    // Mirrors include/constants/items.h (ITEM_ULTRA_BALL = 3).
    UltraBall = 3,
    // Mirrors include/constants/items.h (ITEM_MASTER_BALL = 4).
    MasterBall = 4,
    // Mirrors include/constants/items.h (ITEM_PARALYZE_HEAL = 44).
    ParalyzeHeal = 44,
    // Mirrors include/constants/items.h (ITEM_FULL_HEAL = 48).
    FullHeal = 48,
    // Mirrors include/constants/items.h (ITEM_ESCAPE_ROPE = 120).
    EscapeRope = 120,
    // Mirrors include/constants/items.h (ITEM_THUNDER_STONE = 213).
    ThunderStone = 213,
    // Mirrors include/constants/items.h (ITEM_REPEAT_BALL = 13).
    RepeatBall = 13,
    // Mirrors include/constants/items.h (ITEM_POTION = 28).  This is used
    // only by the isolated Wally tutorial bag; it never touches the player bag.
    Potion = 28,
    // Mirrors include/constants/items.h (ITEM_REVIVE = 33).
    Revive = 33,
    // Mirrors include/constants/items.h (ITEM_ORAN_BERRY = 520).
    OranBerry = 520,
    SitrusBerry = 545,
    // Mirrors include/constants/items.h (ITEM_TM39 / ITEM_TM_ROCK_TOMB = 620).
    RockTombTm = 620,
    // ITEM_TM_SECRET_POWER is TM43, immediately after TM39.
    SecretPowerTm = 624,
    SteelWingTm = 628,
    // Mirrors ITEM_TM_SHOCK_WAVE (TM34) from include/constants/items.h.
    ShockWaveTm = 615,
    // Mirrors ITEM_TM24 / ITEM_TM_THUNDERBOLT from include/constants/items.h.
    ThunderboltTm = 605,
    // Mirrors include/constants/items.h (ITEM_POKEBLOCK_CASE = 722).
    PokeblockCase = 722,
    Letter = 732,
    // Mirrors include/constants/items.h (ITEM_DOWSING_MACHINE = 712).
    DowsingMachine = 712,
    DevonParts = 733,
    BasementKey = 736
}

public sealed class InventoryState
{
    private readonly Dictionary<ItemId, ushort> _counts = [];

    public const int DefaultDistinctItemCapacity = 30;
    public int DistinctItemCapacity { get; }

    public InventoryState(int distinctItemCapacity = DefaultDistinctItemCapacity)
    {
        if (distinctItemCapacity < 1) throw new ArgumentOutOfRangeException(nameof(distinctItemCapacity));
        DistinctItemCapacity = distinctItemCapacity;
    }

    public ushort Count(ItemId item) => _counts.TryGetValue(item, out var count) ? count : (ushort)0;

    public bool CanAdd(ItemId item, ushort amount)
    {
        if (amount == 0) return true;
        if (ushort.MaxValue - Count(item) < amount) return false;
        return _counts.ContainsKey(item) || _counts.Count < DistinctItemCapacity;
    }

    public bool TryAdd(ItemId item, ushort amount)
    {
        if (amount == 0) return true;
        var current = Count(item);
        if (!CanAdd(item, amount)) return false;
        _counts[item] = (ushort)(current + amount);
        return true;
    }

    public bool TryRemove(ItemId item, ushort amount)
    {
        if (amount == 0) return true;
        var current = Count(item);
        if (current < amount) return false;
        var remaining = (ushort)(current - amount);
        if (remaining == 0) _counts.Remove(item);
        else _counts[item] = remaining;
        return true;
    }

    public IReadOnlyDictionary<ItemId, ushort> Snapshot()
        => new Dictionary<ItemId, ushort>(_counts);
}

/// <summary>Save-facing money boundary; the cap mirrors MAX_MONEY in the game.
/// Reward scripts must preflight this boundary before mutating other state.</summary>
public sealed class WalletState
{
    public const uint MaxMoney = 999_999;
    public uint Money { get; private set; }

    public WalletState(uint initialMoney = 0)
    {
        if (initialMoney > MaxMoney) throw new ArgumentOutOfRangeException(nameof(initialMoney));
        Money = initialMoney;
    }

    public bool CanAdd(uint amount) => amount <= MaxMoney - Money;

    public bool TryAdd(uint amount)
    {
        if (!CanAdd(amount)) return false;
        Money += amount;
        return true;
    }

    /// <summary>Authoritative AddMoney semantics: the game saturates at
    /// MAX_MONEY instead of rejecting a positive payout.</summary>
    public uint AddCapped(uint amount)
    {
        Money = amount > MaxMoney - Money ? MaxMoney : Money + amount;
        return Money;
    }
}

/// <summary>Persistent gym-badge ownership, kept separate from transient event
/// execution while retaining the source flag in WorldState.</summary>
public sealed class BadgeState
{
    public bool StoneBadge { get; private set; }
    public bool DynamoBadge { get; private set; }
    public void GrantStoneBadge() => StoneBadge = true;
    public void GrantDynamoBadge() => DynamoBadge = true;

    /// <summary>Rehydrates the persisted badge bits without exposing mutable
    /// setters to gameplay code.</summary>
    public void Restore(bool stoneBadge, bool dynamoBadge)
    {
        StoneBadge = stoneBadge;
        DynamoBadge = dynamoBadge;
    }
}

/// <summary>Persistent Pokédex ownership boundary used by source story events.</summary>
public sealed class PokedexState
{
    public bool Obtained { get; private set; }
    private readonly HashSet<SpeciesId> _seen = [];
    private readonly HashSet<SpeciesId> _caught = [];

    public IReadOnlySet<SpeciesId> Seen => _seen;
    public IReadOnlySet<SpeciesId> Caught => _caught;
    public void Grant() => Obtained = true;
    public void RegisterSeen(SpeciesId species) => _seen.Add(species);
    public void RegisterCaught(SpeciesId species)
    {
        _seen.Add(species);
        _caught.Add(species);
    }

    /// <summary>Rehydrates the persisted Pokédex boundary. Caught species are
    /// always also seen, matching RegisterCaught semantics.</summary>
    public void Restore(bool obtained, IEnumerable<SpeciesId> seen, IEnumerable<SpeciesId> caught)
    {
        Obtained = obtained;
        _seen.Clear();
        _caught.Clear();
        foreach (var species in seen) _seen.Add(species);
        foreach (var species in caught) { _caught.Add(species); _seen.Add(species); }
    }
}

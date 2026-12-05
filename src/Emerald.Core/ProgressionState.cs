namespace Emerald.Core;

/// <summary>Small save-facing inventory boundary for source-confirmed story rewards.</summary>
public enum ItemId : ushort
{
    PrettyFeather = 156,
    Manectite = 321,
    MysticWater = 427,
    PoisonBarb = 432,
    BrightPowder = 459,
    MentalHerb = 464,
    PowerHerb = 480,
    PechaBerry = 516,
    LoadedDice = 762,
    SafetyGoggles = 504,
    HeavyDutyBoots = 510,
    ProtectivePads = 507,
    WhiteHerb = 460,
    ExpShare = 461,
    AdrenalineOrb = 505,
    QuickClaw = 462,
    ClearAmulet = 759,
    CovertCloak = 761,
    // Mirrors include/constants/items.h (ITEM_POKE_BALL = 1).
    PokeBall = 1,
    // Mirrors include/constants/items.h (ITEM_GREAT_BALL = 2).
    GreatBall = 2,
    // Mirrors include/constants/items.h (ITEM_ULTRA_BALL = 3).
    UltraBall = 3,
    // Mirrors include/constants/items.h (ITEM_MASTER_BALL = 4).
    MasterBall = 4,
    PremierBall = 5,
    // Mirrors include/constants/items.h (ITEM_PARALYZE_HEAL = 44).
    ParalyzeHeal = 44,
    Antidote = 43,
    Awakening = 47,
    // Mirrors include/constants/items.h (ITEM_FULL_HEAL = 48).
    FullHeal = 48,
    Ether = 49,
    MaxEther = 50,
    Elixir = 51,
    MaxElixir = 52,
    // Mirrors include/constants/items.h (ITEM_ESCAPE_ROPE = 120).
    EscapeRope = 120,
    // Mirrors include/constants/items.h (ITEM_THUNDER_STONE = 213).
    ThunderStone = 213,
    // Mirrors include/constants/items.h (ITEM_REPEAT_BALL = 13).
    RepeatBall = 13,
    // Mirrors include/constants/items.h (ITEM_POTION = 28).  This is used
    // only by the isolated Wally tutorial bag; it never touches the player bag.
    Potion = 28,
    SuperPotion = 29,
    Repel = 114,
    XAttack = 121,
    XDefense = 122,
    XSpeed = 125,
    OrangeMail = 199,
    // Mirrors include/constants/items.h (ITEM_REVIVE = 33).
    Revive = 33,
    RareCandy = 102,
    // Mirrors include/constants/items.h (ITEM_ORAN_BERRY = 520).
    CheriBerry = 514,
    OranBerry = 520,
    SitrusBerry = 523,
    MegaRing = 703,
    WailmerPail = 720,
    // Mirrors ITEM_BIG_ROOT; affects health restored by drain moves.
    BigRoot = 491,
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

public sealed record InventoryCheckpoint104(int DistinctItemCapacity,Dictionary<ItemId,ushort> Items)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? SourcePocketProfile133 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public InventoryStack008[]? SourceStacks008 {get;init;}
}

public sealed partial class InventoryState
{
    private readonly Dictionary<ItemId, ushort> _counts = [];
    private readonly List<ItemId> _slotOrder = [];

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
        if(UsesSourcePockets133)return CanAddSource133(item,amount);
        if (amount == 0) return true;
        if (ushort.MaxValue - Count(item) < amount) return false;
        return _counts.ContainsKey(item) || _counts.Count < DistinctItemCapacity;
    }

    public bool TryAdd(ItemId item, ushort amount)
    {
        if (UsesSourcePockets133) return AddSource008(item, amount);
        if (!CanAdd(item, amount)) return false;
        if (amount == 0) return true;
        var current = Count(item);
        if (current == 0) _slotOrder.Add(item);
        _counts[item] = (ushort)(current + amount);
        return true;
    }

    public bool TryRemove(ItemId item, ushort amount)
    {
        if (UsesSourcePockets133) return RemoveSource008(item, amount);
        if (amount == 0) return true;
        var current = Count(item);
        if (current < amount) return false;
        var remaining = (ushort)(current - amount);
        if (remaining == 0)
        {
            _counts.Remove(item);
            _slotOrder.Remove(item);
        }
        else _counts[item] = remaining;
        return true;
    }

    public IReadOnlyDictionary<ItemId, ushort> Snapshot()
        => _slotOrder.ToDictionary(item => item, item => _counts[item]);

    public InventoryCheckpoint104 CaptureCheckpoint104() => new(DistinctItemCapacity, new(Snapshot()))
        { SourcePocketProfile133 = UsesSourcePockets133 ? SourceBagPocketRules133.Fingerprint : null,
            SourceStacks008 = RequiresStackSave008 ? StackSnapshot008().ToArray() : null };
    public static InventoryState FromCheckpoint104(InventoryCheckpoint104 checkpoint)
    {
        if(checkpoint.SourcePocketProfile133 is not null)return RestoreSource133(checkpoint);
        if(checkpoint.DistinctItemCapacity<1||checkpoint.Items is null)throw new InvalidDataException("Invalid checkpoint inventory capacity/stacks.");
        var inventory=new InventoryState(checkpoint.DistinctItemCapacity);
        foreach(var (item,count) in checkpoint.Items)
            if(!Enum.IsDefined(item)||count==0||!inventory.TryAdd(item,count))throw new InvalidDataException("Invalid checkpoint inventory stack/capacity.");
        return inventory;
    }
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

    /// <summary>Source RemoveMoney saturates at zero. Returns the amount actually removed.</summary>
    public uint RemoveCapped(uint amount)
    {
        uint removed=Math.Min(amount,Money);
        Money-=removed;
        return removed;
    }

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
public sealed record PokedexCheckpoint105(bool Obtained,SpeciesId[] Seen,SpeciesId[] Caught);
public sealed class PokedexState
{
    public bool Obtained { get; private set; }
    private readonly HashSet<SpeciesId> _seen = [];
    private readonly HashSet<SpeciesId> _caught = [];

    public IReadOnlySet<SpeciesId> Seen => _seen;
    public IReadOnlySet<SpeciesId> Caught => _caught;
    public void Grant() => Obtained = true;
    public PokedexCheckpoint105 CaptureCheckpoint105()=>new(Obtained,_seen.Order().ToArray(),_caught.Order().ToArray());
    public static PokedexState FromCheckpoint105(PokedexCheckpoint105 checkpoint)
    {
        if(checkpoint.Seen is null||checkpoint.Caught is null
            ||checkpoint.Seen.Distinct().Count()!=checkpoint.Seen.Length||checkpoint.Caught.Distinct().Count()!=checkpoint.Caught.Length
            ||checkpoint.Caught.Except(checkpoint.Seen).Any()
            // Historical metadata and the source-backed gameplay supplements
            // share this boundary, including newly verified water species.
            ||checkpoint.Seen.Any(s=>!CompleteSpeciesCatalog.TryGet((ushort)s,out _)
                && !SourceSpeciesFacts.Entries.ContainsKey(s) && !SpeciesCatalog.TryGetMetadata((ushort)s,out _)))
            throw new InvalidDataException("Invalid Pokédex checkpoint; caught must be seen and species must have source metadata.");
        var restored=new PokedexState();restored.Restore(checkpoint.Obtained,checkpoint.Seen,checkpoint.Caught);return restored;
    }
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

namespace Emerald.Core;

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

/// <summary>Persistent Pokédex ownership boundary used by source story events.</summary>
public sealed record PokedexCheckpoint(bool Obtained,SpeciesId[] Seen,SpeciesId[] Caught);
public sealed class PokedexState
{
    public bool Obtained { get; private set; }
    private readonly HashSet<SpeciesId> _seen = [];
    private readonly HashSet<SpeciesId> _caught = [];

    public IReadOnlySet<SpeciesId> Seen => _seen;
    public IReadOnlySet<SpeciesId> Caught => _caught;
    public void Grant() => Obtained = true;
    public PokedexCheckpoint CaptureCheckpoint()=>new(Obtained,_seen.Order().ToArray(),_caught.Order().ToArray());
    public static PokedexState FromCheckpoint(PokedexCheckpoint checkpoint)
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
        foreach (var species in caught) RegisterCaught(species);
    }
}

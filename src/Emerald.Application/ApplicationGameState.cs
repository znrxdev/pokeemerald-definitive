using Emerald.Core;

namespace Emerald.Application;

/// <summary>The Application lifetime owns one persistent party, bag, wallet and world RNG.
/// Battle borrows the party and a ref to this stream; Godot only submits commands.</summary>
public sealed partial class ApplicationGameState
{
    private Sfc32Random _random;
    internal ref Sfc32Random Random => ref _random;
    public Sfc32State RandomState => _random.Capture();
    public PartyState Party { get; }
    public WalletState Wallet { get; }
    public InventoryState Inventory { get; }

    public ApplicationGameState(PartyState party, Sfc32State random, WalletState? wallet = null, InventoryState? inventory = null)
    {
        if (random.Stream != 1) throw new ArgumentException("The world uses source STREAM1.", nameof(random));
        Party = party ?? throw new ArgumentNullException(nameof(party));
        Wallet = wallet ?? new();
        Inventory = inventory ?? new();
        _random.Restore(random);
    }

    public static ApplicationGameState Empty(uint seed) => new(new(), new Sfc32Random(seed).Capture());

    internal BattleRollback CaptureBattleRollback() => new(
        Party.Slots.Select(p => p is null ? null : p with { Moves = p.Moves.ToArray() }).ToArray(),
        Party.ActiveSlot, RandomState, Inventory.Snapshot().ToDictionary(p => p.Key, p => p.Value));

    internal void RestoreBattleRollback(BattleRollback snapshot)
    {
        // Restore in place: consumers keep the same PartyState and InventoryState identities.
        for (int slot = 0; slot < PartyState.MaxPartySize; slot++) Party.SetSlot(slot, null);
        for (int slot = 0; slot < snapshot.Party.Length; slot++) Party.SetSlot(slot, snapshot.Party[slot]);
        if (snapshot.ActiveSlot >= 0) Party.SelectActive(snapshot.ActiveSlot);
        foreach (var pair in Inventory.Snapshot()) Inventory.TryRemove(pair.Key, pair.Value);
        foreach (var pair in snapshot.Items)
            if (!Inventory.TryAdd(pair.Key, pair.Value)) throw new InvalidOperationException("Bounded bag rollback failed.");
        _random.Restore(snapshot.Random);
    }
}

internal sealed record BattleRollback(PartyPokemon?[] Party, int ActiveSlot, Sfc32State Random,
    Dictionary<ItemId, ushort> Items);

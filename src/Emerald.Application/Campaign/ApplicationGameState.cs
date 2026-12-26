using Emerald.Core;

namespace Emerald.Application;

/// <summary>Una partida mantiene el mismo equipo, inventario y flujo aleatorio durante los combates.</summary>
public sealed partial class ApplicationGameState
{
    private Sfc32Random _random;
    internal ref Sfc32Random Random => ref _random;
    public Sfc32State RandomState => _random.Capture();
    public PartyState Party { get; }
    public WalletState Wallet { get; }
    public InventoryState Inventory { get; }
    public DayCareTraining DayCare { get; }

    public CampaignServicesStateOwner? CampaignServices { get; internal set; }
    // Ambos PC comparten el almacén. La fábrica añade la poción inicial una sola vez.
    public PcItemStorage PcItems { get; } = new();
    public NewGameRngTrace? NewGameTrace { get; internal set; }

    public ApplicationGameState(PartyState party, Sfc32State random, WalletState? wallet = null, InventoryState? inventory = null)
    {
        if (random.Stream != 1) throw new ArgumentException("The world uses source STREAM1.", nameof(random));
        Party = party ?? throw new ArgumentNullException(nameof(party));
        Wallet = wallet ?? new();
        Inventory = inventory ?? new();
        DayCare = new(this);
        _random.Restore(random);
    }

    public static ApplicationGameState Empty(uint seed) => new(new(), new Sfc32Random(seed).Capture());

    internal void HealPlayerParty()
    {
        Party.HealAll();
        if (Party.Active is null && Party.UsableSlots().FirstOrDefault(-1) is int slot && slot >= 0)
            Party.SelectActive(slot);
        // Effective OW_PC_HEAL is GEN9. HealPlayerParty heals BoxPokemon too.
        CampaignServices?.Storage.HealAll();
    }

    internal PartyPokemon[] CaptureOwnedMembers()
    {
        var members = Party.Slots.OfType<PartyPokemon>()
            .Concat(CampaignServices?.Storage.Snapshot().Members.Select(stored => stored.Member) ?? [])
            .ToArray();
        if (members.Select(member => member.Personality).Distinct().Count() != members.Length)
            throw new InvalidDataException("Each Pokémon requires a unique identity across the party and PC.");
        foreach (var member in members) member.Validate();
        return members;
    }

    internal bool OwnsPokemon(uint personality) => Party.Slots.Any(member => member?.Personality == personality) ||
        CampaignServices?.Storage.Contains(personality) == true || DayCare.Contains(personality);

    internal BattleRollback CaptureBattleRollback() => new(
        Party.Slots.Select(p => p is null ? null : p with { Moves = p.Moves.ToArray() }).ToArray(),
        Party.ActiveSlot, RandomState, Inventory.CaptureCheckpoint(),
        CampaignServices?.Storage.Snapshot(), CampaignServices?.Acquisition?.Capture());

    internal void RestoreBattleRollback(BattleRollback snapshot)
    {
        // Restore in place: consumers keep the same PartyState and InventoryState identities.
        for (int slot = 0; slot < PartyState.MaxPartySize; slot++) Party.SetSlot(slot, null);
        for (int slot = 0; slot < snapshot.Party.Length; slot++) Party.SetSlot(slot, snapshot.Party[slot]);
        if (snapshot.ActiveSlot >= 0) Party.SelectActive(snapshot.ActiveSlot);
        Inventory.RestoreCheckpointInPlace(snapshot.Bag);
        _random.Restore(snapshot.Random);
        if (snapshot.Storage is { } storage) CampaignServices!.Storage.RestoreInPlace(storage);
        if (snapshot.Acquisition is { } acquisition) CampaignServices!.Acquisition!.RestoreInPlace(acquisition);
    }
}

internal sealed record BattleRollback(PartyPokemon?[] Party, int ActiveSlot, Sfc32State Random,
    InventoryCheckpoint Bag, PokemonStorageSnapshot? Storage,
    CampaignAcquisitionCheckpoint? Acquisition);

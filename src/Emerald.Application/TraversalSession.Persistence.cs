using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private EventContentCatalog? _persistentContent;
    private TrainerCampaignConfiguration098? _persistentTrainers;

    public string? SaveBlockedReason => GameState.IsPlayerIdentityInitializationPending
        ? "Player identity initialization is incomplete; finish the new-game boundary before saving."
        : Events?.IsActive == true || Events?.Snapshot.InputLocked == true
        ? "An event or battle is active; finish the interaction before saving."
        : _remaining != 0 || _warpTicks != 0 || _warpNeutral
            ? "Movement or a map transition is not settled."
            : Events?.TrainerBattles?.Phase is TrainerCampaignPhase098.Intro or TrainerCampaignPhase098.Active or TrainerCampaignPhase098.DefeatText
                ? "A trainer result is not confirmed."
                : _world.IsPlayerHidden ? "The player is hidden by an unfinished scene." : null;

    public GameSaveStateV1 CaptureGameSave()
    {
        if (SaveBlockedReason is { } reason) throw new InvalidOperationException(reason);
        var bag = GameState.Inventory.CaptureCheckpoint104();
        var rng = GameState.RandomState;
        var state = new GameSaveStateV1(Party.Slots.Select(ToSaved).ToArray(), Party.ActiveSlot,
            new(bag.DistinctItemCapacity, bag.SourcePocketProfile133,
                bag.Items.OrderBy(p => p.Key).Select(p => new SavedItemV1((ushort)p.Key, p.Value)).ToArray()),
            GameState.Wallet.Money, new(rng.A, rng.B, rng.C, rng.Counter, rng.Stream),
            _world.CapturePersistentState(), _objects.CapturePersistentState());
        GameSaveValidation.Validate(state, Catalogue);
        return state;
    }

    public TraversalSession CreateGameSaveCandidate(GameSaveStateV1 state)
        => CreateGameSaveCandidate(state, null);

    internal TraversalSession CreateGameSaveCandidate(GameSaveStateV1 state, PlayerTrainerIdentity001? identity)
    {
        if (SaveBlockedReason is { } reason) throw new InvalidOperationException("Load unavailable: " + reason);
        GameSaveValidation.Validate(state, Catalogue);
        var party = PartyState.FromPersistentState(state.Party.Select(FromSaved).ToArray(), state.ActiveSlot);
        var bag = InventoryState.FromCheckpoint104(new(state.Inventory.DistinctItemCapacity,
            state.Inventory.Items.ToDictionary(i => (ItemId)i.Id, i => i.Count)) { SourcePocketProfile133 = state.Inventory.SourcePocketProfile });
        var r = state.WorldRandom;
        var owned = new ApplicationGameState(party, new(r.A, r.B, r.C, r.Counter, r.Stream), new(state.Money), bag);
        owned.RestorePlayerIdentity(identity);
        var world = state.World;
        var candidate = new TraversalSession(Catalogue, world.Map, world.X, world.Y, world.Facing,
            eventContent: _persistentContent, warpResources: _warpResources, gameState: owned, trainers: _persistentTrainers);
        // Todos los pasos afectan solo al candidato; el host cambia el owner al final.
        candidate._world.RestorePersistentState(world); candidate.EnterMap();
        candidate._objects.RestorePersistentState(state.Actors);
        candidate._world.RestorePersistentState(world);
        candidate._from = candidate._to = candidate._world.Position;
        return candidate;
    }

    private static SavedPokemonV1? ToSaved(PartyPokemon? member)
    {
        if (member is null) return null;
        var p = member.Pokemon; var iv = p.IVs; var ev = p.EVs;
        return new(member.Personality, (ushort)p.Species, p.Level, p.Experience, p.Nature,
            [iv.Hp, iv.Attack, iv.Defense, iv.Speed, iv.SpecialAttack, iv.SpecialDefense],
            [ev.Hp, ev.Attack, ev.Defense, ev.Speed, ev.SpecialAttack, ev.SpecialDefense], p.AbilityId, member.CurrentHp,
            member.Moves.Select(m => new SavedMoveV1(m.MoveId, m.CurrentPp, m.MaxPp)).ToArray(),
            member.Status.Condition, member.Status.ToxicCounter, member.Status.SleepTurns, member.Nickname,
            member.HeldItem is { } item ? (ushort)item : null, member.Pokerus);
    }

    internal static PartyPokemon? FromSaved(SavedPokemonV1? m)
    {
        if (m is null) return null;
        var iv = m.IVs; var ev = m.EVs;
        var mon = new PersistentPokemon((SpeciesId)m.Species, m.Level, m.Experience, m.Nature,
            new(iv[0], iv[1], iv[2], iv[3], iv[4], iv[5]), new(ev[0], ev[1], ev[2], ev[3], ev[4], ev[5]), m.AbilityId);
        return new PartyPokemon(m.Personality, mon, m.Hp, m.Moves.Select(move => new MoveState(move.Id, move.Pp, move.MaxPp)).ToArray(),
            new(m.Status, m.ToxicCounter, m.SleepTurns)) { Nickname = m.Nickname, HeldItem = m.HeldItem is { } held ? (ItemId)held : null, Pokerus = m.Pokerus };
    }
}

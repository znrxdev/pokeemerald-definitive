using Emerald.Battle;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal static class GameSaveValidation
{
    private static readonly IReadOnlyDictionary<int, ValidatedMoveMetadata> KnownMoves = MoveParityCatalog.Entries.ToDictionary(p => (int)p.Metadata.Id, p => p.Metadata);
    public static void Validate(SavedDomain state, WorldMapCatalogue maps, InventoryStack[]? stacks = null)
    {
        if (state.Party is null || state.Party.Length != PartyState.MaxPartySize || state.ActiveSlot is < -1 or >= PartyState.MaxPartySize
            || state.ActiveSlot >= 0 && state.Party[state.ActiveSlot] is null)
            throw new InvalidDataException("Invalid party slots or active identity.");
        if (state.Party.OfType<SavedPokemon>().Select(m => m.Personality).Distinct().Count() != state.Party.Count(m => m is not null))
            throw new InvalidDataException("Duplicate Pokémon identity.");
        foreach (var member in state.Party.OfType<SavedPokemon>())
            ValidatePokemon(member);
        if (state.Money > WalletState.MaxMoney)
            throw new InvalidDataException("Money exceeds the source cap.");
        if (state.WorldRandom is not { Stream: 1 })
            throw new InvalidDataException("Missing or incompatible world STREAM1 state.");
        var bag = state.Inventory ?? throw new InvalidDataException("Missing inventory.");
        if (stacks is not null && (bag.SourcePocketProfile is null || stacks.Any(row => row is null)))
            throw new InvalidDataException("Physical BAG data cannot be assigned to a legacy inventory.");
        if (bag.Items is null || bag.Items.Length > 4096 || bag.DistinctItemCapacity is < 1 or > 4096
            || bag.Items.Any(i => i is null || i.Count == 0 || i.Id == 0 || (bag.SourcePocketProfile is null && !KnownItem(i.Id)))
            || bag.Items.Select(i => i.Id).Distinct().Count() != bag.Items.Length)
            throw new InvalidDataException("Invalid inventory items, quantities or capacity.");
        _ = InventoryState.FromCheckpoint(new(bag.DistinctItemCapacity, bag.Items.ToDictionary(i => (ItemId)i.Id, i => i.Count))
        {
            SourcePocketProfile133 = bag.SourcePocketProfile,
            SourceStacks008 = stacks
        });
        ValidateWorld(state.World ?? throw new InvalidDataException("Missing world."), maps);
        ValidateActors(state.Actors ?? throw new InvalidDataException("Missing source actors."), state.World, maps);
    }

    internal static void ValidatePokemon(SavedPokemon m)
    {
        if (m.IVs is not { Length: 6 } || m.EVs is not { Length: 6 } || m.Moves is null || m.Moves.Length > 4
            || !Enum.IsDefined(m.Nature) || !Enum.IsDefined(m.Status) || m.Level is < 1 or > 100)
            throw new InvalidDataException("Invalid persistent Pokémon fields.");
        var species = SpeciesCatalog.Get((SpeciesId)m.Species);
        uint minimum = ExperienceTables.For(species.GrowthRate, m.Level);
        uint maximum = m.Level == 100 ? minimum : ExperienceTables.For(species.GrowthRate, (byte)(m.Level + 1)) - 1;
        if (m.Experience < minimum || m.Experience > maximum)
            throw new InvalidDataException("Experience and level disagree.");
        // Ability 0 is an existing explicit diagnostic ownership value. Other IDs must be source-known.
        if (m.AbilityId != 0 && !species.Abilities.Contains(m.AbilityId))
            throw new InvalidDataException("Ability is not a source ability of the saved species.");
        if (m.HeldItem is { } item && !KnownItem(item))
            throw new InvalidDataException("Unknown held item.");
        if (m.ToxicCounter > 15 || m.Status != PrimaryStatusCondition.ToxicPoison && m.ToxicCounter != 0
            || m.SleepTurns > 7 || m.Status != PrimaryStatusCondition.Sleep && m.SleepTurns != 0)
            throw new InvalidDataException("Inconsistent persistent status counters.");
        foreach (var move in m.Moves)
        {
            if (move is null || move.Id <= 0 || move.Id > ushort.MaxValue || !KnownMoves.TryGetValue(move.Id, out var data)
                || move.MaxPp < data.Pp || move.MaxPp > data.Pp * 8 / 5 || move.Pp > move.MaxPp)
                throw new InvalidDataException("Invalid saved move identity or PP.");
        }
        _ = TraversalSession.FromSaved(m)!.Validate();
    }

    private static void ValidateWorld(WorldPersistentState w, WorldMapCatalogue maps)
    {
        var map = maps.Find(w.Map) ?? throw new InvalidDataException("Saved map is unavailable: " + w.Map);
        if (map.Cell(w.X, w.Y) is not { Collision: 0 } cell || !Enum.IsDefined(w.Facing) || w.Elevation > 15
            || cell.Elevation is not (0 or 15) && cell.Elevation != w.Elevation || w.PlayerHidden
            || string.IsNullOrWhiteSpace(w.PlayerName) || w.PlayerName.Length > 12 || w.PlayerGender is < 0 or > 1)
            throw new InvalidDataException("Invalid or unstable world position/identity.");
        if (w.Variables is null || w.Variables.Keys.Any(k => !ValidKey(k)))
            throw new InvalidDataException("Invalid world variables.");
        if (w.Variables.TryGetValue("VAR_PLAYER_GENDER", out int gender) && gender != w.PlayerGender)
            throw new InvalidDataException("Player identity and gender variable disagree.");
        foreach (var set in new[] { w.Flags, w.RewardLedger, w.ItemLedger, w.ConsumedItems, w.ConsumedTriggers, w.RemovedObjects })
            ValidateKeys(set);
        foreach (string key in w.RewardLedger)
            if ((key.StartsWith("trainer:FLAG_NATIVE_BIT_", StringComparison.Ordinal) ||
                 key.StartsWith("trainer:FLAG_PROJECT_TRAINER_", StringComparison.Ordinal) ||
                 key.StartsWith("trainer:FLAG_FORGE_TRAINER_", StringComparison.Ordinal)) &&
                !w.Flags.Contains(key[8..], StringComparer.Ordinal))
                throw new InvalidDataException("A trainer reward ledger entry has no confirmed defeat flag.");
        if (w.DynamicObjects is null || w.Metatiles is null || w.DynamicObjects.Select(a => a.LocalId).Distinct().Count() != w.DynamicObjects.Length
            || w.Metatiles.Select(t => (t.X, t.Y)).Distinct().Count() != w.Metatiles.Length)
            throw new InvalidDataException("Invalid or duplicate world objects/metatiles.");
        foreach (var actor in w.DynamicObjects)
            if (!ValidKey(actor.LocalId) || maps.Find(actor.Map)?.Cell(actor.X, actor.Y) is null)
                throw new InvalidDataException("Invalid dynamic object position or identity.");
        if (w.DynamicObjects.Any(a => a.Visible && a.Map == w.Map && a.X == w.X && a.Y == w.Y))
            throw new InvalidDataException("The player overlaps an occupied world cell.");
        foreach (var tile in w.Metatiles)
            if (map.Cell(tile.X, tile.Y) is null || !ValidKey(tile.Name))
                throw new InvalidDataException("Invalid metatile override.");
        foreach (string key in w.RemovedObjects)
            _ = SourceObject(key, maps);
    }

    private static void ValidateActors(NativeObjectPersistentState actors, WorldPersistentState world, WorldMapCatalogue maps)
    {
        if (actors.Active is null || actors.Positions is null || actors.MovementTypes is null ||
            actors.Active.Any(actor => actor is null) || actors.Positions.Any(position => position is null) ||
            actors.MovementTypes.Any(movement => movement is null))
            throw new InvalidDataException("Missing actor state.");
        ValidateKeys(actors.Active.Select(a => a.Key).ToArray());
        ValidateKeys(actors.Positions.Select(a => a.Key).ToArray());
        ValidateKeys(actors.MovementTypes.Select(a => a.Key).ToArray());
        ValidateKeys(actors.Removed);
        foreach (var actor in actors.Active)
        {
            var (map, definition) = SourceObject(actor.Key, maps);
            if (map.Id != world.Map || map.Cell(actor.X, actor.Y) is null || !Enum.IsDefined(actor.Facing)
                || actor.Cycle < 0 || actor.AcceptedMoves < 0 ||
                actor.MovementType != definition.MovementType && !NativeNpcState.IsSupportedMovementType(actor.MovementType)
                || world.RemovedObjects.Contains(actor.Key, StringComparer.Ordinal))
                throw new InvalidDataException($"Invalid actor pose, movement or visibility: {actor.Key} ({actor.X},{actor.Y}) {actor.Facing} {actor.MovementType}; map={world.Map}; removed={world.RemovedObjects.Contains(actor.Key)}.");
            if (!world.DynamicObjects.Any(a => a.LocalId == actor.Key && a.Map == world.Map && a.X == actor.X && a.Y == actor.Y && a.Visible))
                throw new InvalidDataException("World occupancy and saved actor pose disagree.");
        }
        foreach (var definition in maps.Find(world.Map)!.Objects)
        {
            string key = world.Map + ":" + definition.LocalId;
            bool visible = !world.RemovedObjects.Contains(key, StringComparer.Ordinal)
                && (definition.AuthoredVisibility is { } authored
                    ? world.Flags.Contains(authored.Flag, StringComparer.Ordinal) == authored.Value
                    : definition.Flag is "" or "0" || !world.Flags.Contains(definition.Flag, StringComparer.Ordinal));
            if (visible != actors.Active.Any(a => a.Key == key))
                throw new InvalidDataException("Source visibility and saved actor roster disagree.");
        }
        foreach (var position in actors.Positions)
        {
            var (map, _) = SourceObject(position.Key, maps);
            if (map.Cell(position.X, position.Y) is null)
                throw new InvalidDataException("Invalid permanent actor position.");
        }
        foreach (var movement in actors.MovementTypes)
        {
            _ = SourceObject(movement.Key, maps);
            if (!NativeNpcState.IsSupportedMovementType(movement.MovementType))
                throw new InvalidDataException("Invalid persistent movement table.");
        }
        foreach (string key in actors.Removed)
            if (!world.RemovedObjects.Contains(key, StringComparer.Ordinal))
                throw new InvalidDataException("Source removal state disagrees.");
    }

    private static (WorldMap Map, WorldObject Object) SourceObject(string key, WorldMapCatalogue maps)
    {
        int separator = key.IndexOf(':');
        if (separator < 1)
            throw new InvalidDataException("Source object needs a map-qualified identity.");
        var map = maps.Find(key[..separator]) ?? throw new InvalidDataException("Unknown source object map.");
        return (map, map.Objects.SingleOrDefault(o => o.LocalId == key[(separator + 1)..]) ?? throw new InvalidDataException("Unknown source object."));
    }
    private static bool KnownItem(ushort id) => id != 0 && (ItemCatalog.IsDefined((ItemId)id) || ItemCatalog.TryGet(id, out _));
    private static bool ValidKey(string key) => !string.IsNullOrWhiteSpace(key) && key.Length <= 512 && !key.Any(char.IsControl);
    private static void ValidateKeys(string[] keys)
    {
        if (keys is null || keys.Length > 65536 || keys.Any(k => !ValidKey(k)) || keys.Distinct(StringComparer.Ordinal).Count() != keys.Length)
            throw new InvalidDataException("Invalid or duplicate persistent identifiers.");
    }

    internal static void ValidateWalda(CampaignServicesState services, PlayerTrainerIdentity identity)
    {
        if (services.Walda is { } wallpaper && (!wallpaper.IsValid ||
            wallpaper.Unlocked && wallpaper.TryPhrase((ushort)identity.OriginalTrainerId) != wallpaper))
            throw new InvalidDataException("Invalid Walda wallpaper state.");
    }

    internal static void ValidateCampaign(CampaignTimeline state, SavedDomain domain)
    {
        if (state is not { Scene: { SourceMetatiles: not null, SourceGraphics: not null }, Clock: not null } ||
            state.Scene.SourceMetatiles.Any(change => change is null))
            throw new InvalidDataException("Campaign scene or clock missing.");
        WorldClock.Validate(state.Clock);
        if (state.Scene.BerryPlots is not { Length: BerryCatalog.PlotCount })
            throw new InvalidDataException("Campaign requires 128 indexed plots.");
        foreach (var plot in state.Scene.BerryPlots)
            BerryGrowthRules.Validate(plot);
        ValidateCampaignMembers(state.RngContract, state.PcItems, state.PartyOriginalTrainerIds, domain);
    }

    internal static void ValidateCampaignMembers(string contract, SavedItem[] items, uint?[] trainers, SavedDomain domain)
    {
        if (domain.Party is not { Length: PartyState.MaxPartySize } || contract != NewGameSessionFactory.RngContract ||
            items is null || items.Any(item => item is null) || trainers is not { Length: PartyState.MaxPartySize })
            throw new InvalidDataException("Invalid campaign party, PC items or RNG.");
        new PcItemStorage().RestoreInPlace(items.Select(item => new InventoryStack((ItemId)item.Id, item.Count)));
        for (int i = 0; i < trainers.Length; i++)
            if (domain.Party[i] is null && trainers[i] is not null)
                throw new InvalidDataException("OTID assigned to an empty slot.");
    }
}

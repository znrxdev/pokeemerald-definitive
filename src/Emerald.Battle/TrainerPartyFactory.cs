using Emerald.Core;

namespace Emerald.Battle;

/// <summary>Instantiates only trainer records whose species and level-up moves are present in the validated catalogs.</summary>
public static class TrainerPartyFactory
{
    public static PartyState Create(ValidatedTrainerMetadata trainer)
        => CreateInternal(trainer, allowCompleteSpecies: false);

    /// <summary>Creates a party using the full source-backed Expansion species
    /// catalog. This is opt-in so existing bounded runtime callers keep their
    /// previous fail-closed behavior.</summary>
    public static PartyState CreateComplete(string trainerSymbol)
        => CreateInternal(TrainerCatalog.GetComplete(trainerSymbol), allowCompleteSpecies: true);

    private static PartyState CreateInternal(ValidatedTrainerMetadata trainer, bool allowCompleteSpecies)
    {
        if (trainer is null) throw new ArgumentNullException(nameof(trainer));
        var members = trainer.Party.Select((mon, index) => CreateMember(trainer.Symbol, index, mon, allowCompleteSpecies)).ToArray();
        if (members.Length == 0) throw new InvalidOperationException($"Trainer {trainer.Symbol} has no party members.");
        var party = new PartyState(members);
        party.SelectActive(0);
        return party;
    }

    private static PartyPokemon CreateMember(string trainerSymbol, int index, ValidatedTrainerMonMetadata metadata, bool allowCompleteSpecies)
    {
        var hasSpecies = SpeciesCatalog.TryGetMetadata(metadata.SpeciesId, out var speciesMetadata);
        if (!hasSpecies && allowCompleteSpecies)
            hasSpecies = CompleteSpeciesCatalog.TryGet(metadata.SpeciesId, out speciesMetadata!);
        if (!hasSpecies)
        {
            if (metadata.SpeciesId is not ((ushort)SpeciesId.Carvanha or (ushort)SpeciesId.Zubat or (ushort)SpeciesId.Wingull or (ushort)SpeciesId.Slugma or (ushort)SpeciesId.Grovyle or (ushort)SpeciesId.Lombre or (ushort)SpeciesId.Combusken or (ushort)SpeciesId.Marshtomp or (ushort)SpeciesId.Electrike or (ushort)SpeciesId.Voltorb or (ushort)SpeciesId.Magnemite or (ushort)SpeciesId.Manectric or (ushort)SpeciesId.Meditite or (ushort)SpeciesId.Gulpin or (ushort)SpeciesId.Volbeat or (ushort)SpeciesId.Illumise))
                throw new NotSupportedException($"Trainer {trainerSymbol} species {metadata.Species} is not in the migrated species catalog.");
            var fallbackSpecies = (SpeciesId)metadata.SpeciesId;
            var fallbackPersistent = new PersistentPokemon(fallbackSpecies, metadata.Level, ExperienceTables.MediumSlow(metadata.Level), NatureId.Hardy, new(0, 0, 0, 0, 0, 0), new(0, 0, 0, 0, 0, 0), 0);
            var fallbackMoves = metadata.Moves.Count > 0 ? metadata.Moves.Select(ParseMove).ToArray() : fallbackSpecies switch
            {
                SpeciesId.Carvanha => new[] { MoveId.Bite, MoveId.Leer, MoveId.Rage, MoveId.FocusEnergy },
                SpeciesId.Zubat => new[] { MoveId.LeechLife, MoveId.Supersonic, MoveId.Astonish },
                SpeciesId.Wingull => new[] { MoveId.Growl, MoveId.WaterGun, MoveId.Tackle },
                SpeciesId.Slugma => new[] { MoveId.Ember, MoveId.Harden, MoveId.Tackle },
                SpeciesId.Grovyle => new[] { MoveId.Pound, MoveId.Leer, MoveId.Absorb },
                SpeciesId.Lombre => new[] { MoveId.Absorb, MoveId.Growl, MoveId.Tackle },
                SpeciesId.Combusken => new[] { MoveId.Scratch, MoveId.Growl, MoveId.Ember },
                SpeciesId.Electrike => new[] { MoveId.QuickAttack, MoveId.ThunderWave, MoveId.Spark, MoveId.Leer },
                SpeciesId.Voltorb => new[] { MoveId.Charge, MoveId.ShockWave, MoveId.Screech },
                SpeciesId.Magnemite => new[] { MoveId.Tackle, MoveId.ThunderWave, MoveId.Thunderbolt },
                SpeciesId.Meditite => new[] { MoveId.Bide, MoveId.Detect, MoveId.Confusion, MoveId.ThunderPunch },
                SpeciesId.Gulpin => new[] { MoveId.Amnesia, MoveId.Sludge, MoveId.Yawn, MoveId.Pound },
                SpeciesId.Volbeat => new[] { MoveId.ShockWave, MoveId.QuickAttack, MoveId.ConfuseRay },
                SpeciesId.Illumise => new[] { MoveId.ShockWave, MoveId.QuickAttack, MoveId.ConfuseRay },
                _ => new[] { MoveId.Tackle, MoveId.Growl, MoveId.WaterGun }
            };
            var fallbackMoveStates = fallbackMoves.Select(move => new MoveState((int)move, MoveCatalog.Get(move).Pp, MoveCatalog.Get(move).Pp)).ToArray();
            return PartyPokemon.Create(StableIdentity(trainerSymbol, index), fallbackPersistent, fallbackMoveStates);
        }
        var species = (SpeciesId)metadata.SpeciesId;
        var persistent = new PersistentPokemon(
            species,
            metadata.Level,
            ExperienceFor(speciesMetadata.GrowthRate, metadata.Level),
            NatureId.Hardy,
            new(0, 0, 0, 0, 0, 0),
            new(0, 0, 0, 0, 0, 0),
            speciesMetadata.AbilityIds.Count > 0 ? speciesMetadata.AbilityIds[0] : (ushort)0);
        var moves = metadata.Moves.Count > 0
            ? metadata.Moves.Select(ParseMove).ToArray()
            : speciesMetadata.Learnset.Where(move => move.Level <= metadata.Level).TakeLast(4).Select(move => (MoveId)move.MoveId).ToArray();
        if (moves.Length == 0) throw new NotSupportedException($"Trainer {trainerSymbol} has no derivable moves for {metadata.Species}.");
        foreach (var move in moves)
        {
            try { _ = MoveCatalog.Get(move); }
            catch (KeyNotFoundException exception) { throw new NotSupportedException($"Trainer {trainerSymbol} move id {(ushort)move} is not in the migrated move catalog.", exception); }
        }
        var moveStates = moves.Select(move => new MoveState((int)move, MoveCatalog.Get(move).Pp, MoveCatalog.Get(move).Pp)).ToArray();
        return PartyPokemon.Create(StableIdentity(trainerSymbol, index), persistent, moveStates,
            heldItem: ParseHeldItem(metadata.HeldItem));
    }

    private static MoveId ParseMove(string name)
    {
        var normalized = name.Replace("-", string.Empty).Replace(" ", string.Empty);
        foreach (var move in Enum.GetValues<MoveId>())
            if (string.Equals(move.ToString(), normalized, StringComparison.OrdinalIgnoreCase)) return move;
        throw new NotSupportedException($"Trainer move {name} is not in the migrated move catalog.");
    }

    private static ItemId? ParseHeldItem(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        return ItemCatalog.ResolveRuntimeId(name);
    }

    private static uint StableIdentity(string trainerSymbol, int index)
    {
        uint hash = 2166136261;
        foreach (var character in trainerSymbol) hash = (hash ^ character) * 16777619;
        return hash ^ (uint)index;
    }

    private static uint ExperienceFor(string growthRate, byte level)
        => growthRate.Contains("MEDIUM_FAST", StringComparison.OrdinalIgnoreCase)
            ? ExperienceTables.MediumFast(level)
            : ExperienceTables.MediumSlow(level);
}

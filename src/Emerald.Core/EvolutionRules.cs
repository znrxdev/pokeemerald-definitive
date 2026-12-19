using System.Text.Json;

namespace Emerald.Core;

/// <summary>Level evolution edges and the matching species data projected from Expansion.</summary>
public static class EvolutionRules
{
    private const string Resource = "Emerald.Core.Data.evolution-rules.json";
    private const string Route104Resource = "Emerald.Core.Data.hoenn-route104-species.json";
    private const ItemId Everstone = (ItemId)245;
    private sealed record Document(int Schema, int Generation, string LearnsetSource,
        Dictionary<string, string> SourceHashes, Row[] Species);
    private sealed record Row(ushort Id, string Identifier, string Symbol, string Name, BaseStats BaseStats,
        string[] Types, ushort[] TypeIds, string GrowthRate, string[] Abilities, ushort[] AbilityIds, byte CatchRate, ushort ExperienceYield,
        byte GenderRatio, byte Friendship, byte PerfectIVCount, ushort[] Effort,
        int UnevolvedBonusLevel, MoveRow[] Moves, Edge[] LevelEvolutions, string SourcePath, string SourceSha256);
    private sealed record MoveRow(byte Level, ushort Id, string Symbol);
    private sealed record Edge(byte Level, ushort TargetId, string Condition);
    private sealed record Entry(ValidatedSpeciesMetadata Metadata, EffortValues Effort, int BonusLevel, Edge[] Evolutions);

    private static readonly IReadOnlyDictionary<SpeciesId, Entry> Entries =
        Load(Resource).Concat(Load(Route104Resource)).Concat(Load("Emerald.Core.Data.hoenn-dewford-species.json")).ToDictionary();

    internal static bool TryGetMetadata(ushort species, out ValidatedSpeciesMetadata metadata)
    {
        if (Entries.TryGetValue((SpeciesId)species, out var entry))
        {
            metadata = entry.Metadata;
            return true;
        }
        metadata = null!;
        return false;
    }

    public static int? UnevolvedBonusLevel(SpeciesId species) => Entries.GetValueOrDefault(species)?.BonusLevel;
    public static EffortValues? EffortYield(SpeciesId species) => Entries.GetValueOrDefault(species)?.Effort;
    public static IReadOnlyList<ValidatedLevelUpMove>? Learnset(SpeciesId species) =>
        Entries.GetValueOrDefault(species)?.Metadata.Learnset;

    public static bool ValidateAbilitySlot(SpeciesId species, ushort ability, byte slot)
    {
        var abilities = SpeciesCatalog.Get(species).Abilities;
        return slot < abilities.Count && abilities.Any(value => value != 0) &&
            ResolveAbility(abilities.Select(value => checked((ushort)value)).ToArray(), slot) == ability;
    }

    public static byte CompatibleAbilitySlots(SpeciesId species, ushort ability)
    {
        if (ability == 0) return 0;
        var slots = SpeciesCatalog.Get(species).Abilities.Select(value => checked((ushort)value)).ToArray();
        if (!slots.Any(value => value != 0)) return 0;
        byte compatible = 0;
        for (int slot = 0; slot < Math.Min(3, slots.Length); slot++)
            if (ResolveAbility(slots, slot) == ability) compatible |= (byte)(1 << slot);
        return compatible;
    }

    public static bool ValidateAbilitySlotMask(SpeciesId species, ushort ability, byte mask, byte? exactSlot)
        => mask is >= 1 and <= 7 && (mask & CompatibleAbilitySlots(species, ability)) != 0 &&
            (exactSlot is null || ValidateAbilitySlot(species, ability, exactSlot.Value) && (mask & (1 << exactSlot.Value)) != 0);

    // battle_main.c also requires that this party member gained a level in the current battle.
    public static SpeciesId? LevelTarget(PartyPokemon member, byte levelBeforeBattle)
    {
        if (member.Pokemon.Level <= levelBeforeBattle || member.HeldItem == Everstone ||
            member.Origin005?.IsEgg == true || !Entries.TryGetValue(member.Pokemon.Species, out var entry))
            return null;

        int branch = (int)((member.Personality >> 16) % 10);
        foreach (var edge in entry.Evolutions)
        {
            if (member.Pokemon.Level >= edge.Level && (edge.Condition switch
                {
                    "Always" => true,
                    "PidUpperModulo10GreaterThan4" => branch > 4,
                    "PidUpperModulo10LessThan5" => branch < 5,
                    _ => throw new InvalidDataException("Unreviewed evolution condition.")
                }))
                return (SpeciesId)edge.TargetId;
        }
        return null;
    }

    /// <summary>Recalculate the evolved slot using only identity information present in the save.</summary>
    public static PartyPokemon? PrepareByLevel(PartyPokemon member, byte levelBeforeBattle)
    {
        if (LevelTarget(member, levelBeforeBattle) is not { } targetId) return null;
        var source = Entries[member.Pokemon.Species].Metadata;
        var target = Entries[targetId].Metadata;
        member.Validate();
        byte possible = (byte)((member.AbilitySlotMask107 ?? 7) &
            (member.AbilitySlot105 is { } slot ? 1 << slot : 7) &
            CompatibleAbilitySlots(member.Pokemon.Species, member.Pokemon.AbilityId));
        var abilities = Enumerable.Range(0, 3).Where(slot => (possible & (1 << slot)) != 0)
            .Select(slot => ResolveAbility(target.AbilityIds, slot)).Distinct().ToArray();
        if (abilities.Length != 1) return null;

        var pokemon = member.Pokemon with { Species = targetId, AbilityId = abilities[0] };
        ushort maxHp = pokemon.CalculateStats().Hp;
        ushort hp = member.IsFainted ? (ushort)0
            : (ushort)Math.Min(maxHp, member.CurrentHp + Math.Max(0, maxHp - member.MaxHp));
        var nickname = member.Nickname == source.Name ? null : member.Nickname;
        return (member with { Pokemon = pokemon, CurrentHp = hp, Nickname = nickname,
            // This knowledge is produced by the new transition. It never fills
            // an unknown exact slot, including when the set has one member.
            AbilitySlotMask107 = member.AbilitySlot105 is not null && member.AbilitySlotMask107 is null
                ? null : possible }).Validate();
    }

    public static IReadOnlyList<ValidatedLevelUpMove> EvolutionMoves(SpeciesId species, byte level) =>
        Entries.TryGetValue(species, out var target)
            ? target.Metadata.Learnset.Where(move => move.Level == 0 || move.Level == level && level > 1).ToArray()
            : [];

    private static ushort ResolveAbility(IReadOnlyList<ushort> slots, int slot)
        => slots[slot] != 0 ? slots[slot] : slots.First(value => value != 0);

    private static IReadOnlyDictionary<SpeciesId, Entry> Load(string resource)
    {
        using var stream = typeof(EvolutionRules).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException("Missing source evolution data.");
        var data = JsonSerializer.Deserialize<Document>(stream)
            ?? throw new InvalidDataException("Empty source evolution data.");
        if (data.Schema != 1 || data.Generation != 9 || data.Species is not { Length: > 0 } ||
            !data.SourceHashes.ContainsKey(data.LearnsetSource))
            throw new InvalidDataException("Unreviewed evolution schema.");

        var byId = data.Species.ToDictionary(row => row.Id);
        var catalog = new Dictionary<SpeciesId, Entry>();
        foreach (var row in data.Species)
        {
            if (row.Id == 0 || row.Symbol != "SPECIES_" + row.Identifier || string.IsNullOrWhiteSpace(row.Name) ||
                row.BaseStats is { Hp: 0 } or { Attack: 0 } or { Defense: 0 } or { Speed: 0 } or
                    { SpecialAttack: 0 } or { SpecialDefense: 0 } ||
                row.Types.Length is < 1 or > 2 || row.TypeIds.Length != row.Types.Length ||
                row.Abilities.Length != 3 || row.AbilityIds.Length != 3 || row.AbilityIds[0] == 0 ||
                row.CatchRate == 0 || row.ExperienceYield == 0 || row.PerfectIVCount > 6 ||
                row.Effort.Length != 6 || row.Effort.Any(value => value > 3) ||
                !data.SourceHashes.TryGetValue(row.SourcePath, out string? hash) ||
                hash.Length != 64 || !hash.Equals(row.SourceSha256, StringComparison.OrdinalIgnoreCase) ||
                row.Moves.Length == 0 || row.Moves.Any(move => move.Level > 100 || move.Id == 0) ||
                row.LevelEvolutions.Any(edge => edge.Level is < 2 or > 100 ||
                    !byId.TryGetValue(edge.TargetId, out var target) || target.GrowthRate != row.GrowthRate ||
                    edge.Condition is not ("Always" or "PidUpperModulo10GreaterThan4" or "PidUpperModulo10LessThan5")) ||
                row.UnevolvedBonusLevel != row.LevelEvolutions.Select(edge => (int)edge.Level).DefaultIfEmpty(0).Min())
                throw new InvalidDataException($"Unreviewed evolution profile {row.Symbol}.");

            foreach (string type in row.Types) _ = SourcePokemonData.ParseType(type);
            _ = SourcePokemonData.ParseGrowth(row.GrowthRate);
            var moves = row.Moves.Select(move => new ValidatedLevelUpMove(move.Level, move.Id, move.Symbol)).ToArray();
            var metadata = new ValidatedSpeciesMetadata(row.Id, row.Identifier, row.Name, row.BaseStats,
                Array.AsReadOnly(row.Types), Array.AsReadOnly(row.TypeIds), row.GrowthRate,
                Array.AsReadOnly(row.Abilities), Array.AsReadOnly(row.AbilityIds), row.SourcePath, data.LearnsetSource,
                Array.AsReadOnly(moves), row.CatchRate, row.ExperienceYield, row.GenderRatio, row.Friendship, row.PerfectIVCount);
            var e = row.Effort;
            catalog.Add((SpeciesId)row.Id, new(metadata, new(e[0], e[1], e[2], e[3], e[4], e[5]),
                row.UnevolvedBonusLevel, row.LevelEvolutions));
        }
        return catalog;
    }
}

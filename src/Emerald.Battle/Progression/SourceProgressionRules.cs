using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

/// <summary>Expansion progression, with the Emerald level-up learnsets for the three base Hoenn starters.
/// EXP context is an ordinary untraded participant without Lucky Egg, affection or EXP Charm.</summary>
public static class SourceProgressionRules
{
    private sealed record MoveRow(byte Level, ushort Id, string Symbol);
    private sealed record SpeciesRow(ushort Id, string Name, MoveRow[] Moves, ushort[] Effort, int UnevolvedBonusLevel, string SourcePath, string SourceSha256, string LearnsetSymbol);
    private sealed record Document(int Schema, int Generation, SpeciesRow[] Species, uint[] ScalingFactors, Dictionary<string, string> SourceHashes, string SourcePlanSha256);
    private sealed record StarterDocument(int Schema, int Generation, Dictionary<SpeciesId, MoveRow[]> Learnsets, Dictionary<string, string> SourceHashes);
    private sealed record WaterDocument(int Schema, int Generation, string BaseSha256, SpeciesRow[] Species,
        Dictionary<string, string> SourceHashes, string SourcePlanSha256);
    private static readonly Document Data = Load();
    private static readonly IReadOnlyDictionary<SpeciesId, SpeciesRow> Species = Data.Species.ToDictionary(row => (SpeciesId)row.Id);
    private static readonly IReadOnlyDictionary<SpeciesId, MoveRow[]> StarterLearnsets = LoadStarters();
    private static Document Load()
    {
        var (data, water, digest) = BattleResources.ReadPair<Document, WaterDocument>("progression.json");
        var historicalSpecies = data.Species.Select(row => (SpeciesId)row.Id).ToHashSet();
        if (historicalSpecies.Count != data.Species.Length || historicalSpecies.Any(id => !Enum.IsDefined(id)) ||
            Enum.GetValues<SpeciesId>().Any(id => !historicalSpecies.Contains(id) && EvolutionRules.Learnset(id) is null))
            throw new InvalidDataException("The historical progression species set changed.");
        if (water.Schema != 1 || water.Generation != data.Generation || water.Species.Length != 4 ||
            !string.Equals(water.BaseSha256, digest, StringComparison.OrdinalIgnoreCase) ||
            water.SourcePlanSha256.Length != 64 || water.Species.Select(s => s.Id).Distinct().Count() != water.Species.Length ||
            water.Species.Any(row => data.Species.Any(existing => existing.Id == row.Id) ||
                !SpeciesCatalog.TryGetMetadata(row.Id, out var facts) || facts.Source != row.SourcePath ||
                facts.Learnset.Count != row.Moves.Length || !facts.Learnset.Zip(row.Moves).All(pair =>
                    pair.First.Level == pair.Second.Level && pair.First.MoveId == pair.Second.Id &&
                    pair.First.MoveIdentifier == pair.Second.Symbol)))
            throw new InvalidDataException("The water progression supplement requires source review.");
        var hashes = new Dictionary<string, string>(data.SourceHashes);
        foreach (var pair in water.SourceHashes)
        {
            if (hashes.TryGetValue(pair.Key, out string? previous) &&
                !string.Equals(previous, pair.Value, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Water and land progression source hashes disagree.");
            hashes[pair.Key] = pair.Value;
        }
        data = data with
        {
            Species = [.. data.Species, .. water.Species],
            SourceHashes = hashes
        };
        if (data.Schema != 1 || data.Generation != 9 || data.ScalingFactors.Length <= 210 || data.SourcePlanSha256.Length != 64
           || data.Species.Any(row => row.Effort.Length != 6 || row.Effort.Any(v => v > 3) || row.Moves.Length == 0 || row.Moves.Any(m => m.Level > 100) || !data.SourceHashes.TryGetValue(row.SourcePath, out var hash) || !string.Equals(hash, row.SourceSha256, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Unreviewed source progression profile.");
        return data;
    }
    private static IReadOnlyDictionary<SpeciesId, MoveRow[]> LoadStarters()
    {
        using var stream = BattleResources.Open("hoenn-starter-learnsets.json");
        var data = JsonSerializer.Deserialize<StarterDocument>(stream) ?? throw new InvalidDataException("Empty Emerald starter learnsets.");
        if (data.Schema != 1 || data.Generation != 3 || data.SourceHashes.Count != 2 || data.SourceHashes.Values.Any(h => h.Length != 64) ||
            !data.Learnsets.Keys.Order().SequenceEqual(new[] { SpeciesId.Treecko, SpeciesId.Torchic, SpeciesId.Mudkip }) ||
            data.Learnsets.Values.Any(rows => rows.Length == 0 || rows[0].Level != 1 || rows.Any(m => m.Level is < 1 or > 100) ||
                !rows.Select(m => m.Level).SequenceEqual(rows.Select(m => m.Level).Order())))
            throw new InvalidDataException("Invalid Emerald starter learnset projection.");
        return data.Learnsets;
    }
    public static IReadOnlyList<LevelUpMove> Learnset(SpeciesId species)
    {
        if (StarterLearnsets.TryGetValue(species, out var starter))
            return starter.Select(move => new LevelUpMove(move.Level, (MoveId)move.Id)).ToArray();
        if (EvolutionRules.Learnset(species) is { } evolution)
            return evolution.Select(move => new LevelUpMove((byte)move.Level, (MoveId)move.MoveId)).ToArray();
        return Species[species].Moves.Select(move => new LevelUpMove(move.Level, (MoveId)move.Id)).ToArray();
    }
    public static IReadOnlyList<MoveId> InitialMoves(SpeciesId species, byte level)
    {
        if (level is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(level));
        var moves = Learnset(species).Where(move => move.Level <= level).Select(move => move.Move).Distinct().TakeLast(4).ToArray();
        if (moves.Length == 0)
            throw new NotSupportedException("No source moves available for " + species);
        foreach (var move in moves)
        {
            _ = MoveCatalog.Get(move);
            _ = BattleSourceRules.Priority(move);
            _ = SourceCriticalRules.Move(move);
        }
        return moves;
    }
    public static PartyPokemon CreateOrdinaryWild(SpeciesId species, byte level, ref Sfc32Random random)
        => CreateSourceRandom(species, level, ref random, false);
    /// <summary>CreateMaleMon source route: filter personality before the IV
    /// draw. This is generation only, with no encounter or acquisition effects.</summary>
    public static PartyPokemon CreateMaleRandom(SpeciesId species, byte level, ref Sfc32Random random)
        => CreateSourceRandom(species, level, ref random, true);
    private static PartyPokemon CreateSourceRandom(SpeciesId species, byte level, ref Sfc32Random random, bool maleOnly)
    {
        var data = SpeciesCatalog.Get(species);
        var moves = InitialMoves(species, level);
        if (data.PerfectIVCount != 0)
            throw new NotSupportedException("Guaranteed perfect wild IVs are not supported.");
        if (maleOnly && data.GenderRatio >= 254)
            throw new NotSupportedException("The species cannot satisfy the source male personality requirement.");
        uint personality;
        do
        {
            personality = random.Next32();
        } while (maleOnly && (personality & 255) < data.GenderRatio);
        uint ivs = random.Next32();
        var values = new IndividualValues((byte)(ivs & 31), (byte)(ivs >> 5 & 31), (byte)(ivs >> 10 & 31), (byte)(ivs >> 16 & 31), (byte)(ivs >> 21 & 31), (byte)(ivs >> 26 & 31));
        int abilityIndex = data.Abilities[1] != 0 ? (int)(personality & 1) : 0;
        var pokemon = new PersistentPokemon(species, level, ExperienceTables.For(data.GrowthRate, level), (NatureId)(personality % 25), values, new(), checked((ushort)data.Abilities[abilityIndex]));
        return PartyPokemon.Create(personality, pokemon, moves.Select(move => new MoveState((int)move, MoveCatalog.Get(move).Pp, MoveCatalog.Get(move).Pp)))
            with
        {
            AbilitySlot105 = checked((byte)abilityIndex)
        };
    }
    public static EffortValues Yield(SpeciesId species)
    {
        if (EvolutionRules.EffortYield(species) is { } evolution)
            return evolution;
        var v = Species[species].Effort;
        return new(v[0], v[1], v[2], v[3], v[4], v[5]);
    }
    public static uint Experience(PersistentPokemon defeated, PersistentPokemon recipient, bool sharedOnly = false)
    {
        if (recipient.Level >= 100)
            return 0;
        ulong value = (uint)(SpeciesCatalog.Get(defeated.Species).ExperienceYield * defeated.Level / 5);
        // GEN_LATEST split rules grant the held item recipient half the base
        // amount before applying level scaling. A participant already gets full EXP.
        if (sharedOnly)
            value = Math.Max(1, value / 2);
        int evolution = EvolutionRules.UnevolvedBonusLevel(recipient.Species) ??
            Species[recipient.Species].UnevolvedBonusLevel;
        if (evolution > 0 && recipient.Level >= evolution)
            value = value * 4915 / 4096;
        value = value * Data.ScalingFactors[defeated.Level * 2 + 10] / Data.ScalingFactors[defeated.Level + recipient.Level + 10] + 1;
        uint maximum = ExperienceTables.For(SpeciesCatalog.Get(recipient.Species).GrowthRate, 100);
        return (uint)Math.Min(value, maximum > recipient.Experience ? maximum - recipient.Experience : 0u);
    }
    public static EffortValues YieldFor(SpeciesId defeated, PartyPokemon recipient)
    {
        var value = Yield(defeated);
        int multiplier = PokerusRules.ExplicitEffortMultiplier(recipient.Pokerus);
        return new((ushort)(value.Hp * multiplier), (ushort)(value.Attack * multiplier), (ushort)(value.Defense * multiplier),
            (ushort)(value.Speed * multiplier), (ushort)(value.SpecialAttack * multiplier), (ushort)(value.SpecialDefense * multiplier));
    }
    public static EffortValues AddEffort(EffortValues current, EffortValues yield, int perStatCap = 252)
    {
        ushort[] values = [current.Hp, current.Attack, current.Defense, current.Speed, current.SpecialAttack, current.SpecialDefense];
        ushort[] add = [yield.Hp, yield.Attack, yield.Defense, yield.Speed, yield.SpecialAttack, yield.SpecialDefense];
        int total = values.Sum(v => (int)v);
        for (int i = 0; i < 6; i++)
        {
            int gain = Math.Max(0, Math.Min(add[i], Math.Min(perStatCap - values[i], 510 - total)));
            values[i] += (ushort)gain;
            total += gain;
        }
        return new(values[0], values[1], values[2], values[3], values[4], values[5]);
    }
    public static IEnumerable<int> Recipients(PartyState party, IReadOnlySet<int> participants)
    {
        for (int slot = 0; slot < party.Slots.Count; slot++)
            if (participants.Contains(slot) && party.Slots[slot] is { IsFainted: false })
                yield return slot;
        for (int slot = 0; slot < party.Slots.Count; slot++)
            if (!participants.Contains(slot) && party.Slots[slot] is { IsFainted: false, HeldItem: ItemId.ExpShare })
                yield return slot;
    }
    public static PartyExperienceProgressionResult Preview(PartyPokemon member, PersistentPokemon defeated,
        IEnumerable<LevelUpMove>? levelUpLearnset = null, bool sharedOnly = false)
    {
        if (member.IsFainted)
            throw new InvalidOperationException("Fainted recipients cannot receive ordinary battle EXP.");
        uint reward = Experience(defeated, member.Pokemon, sharedOnly);
        var withEffort = member with
        {
            Pokemon = member.Pokemon with
            {
                EVs = AddEffort(member.Pokemon.EVs, YieldFor(defeated.Species, member))
            }
        };
        var learnset = (levelUpLearnset ?? Learnset(member.Pokemon.Species)).ToArray();
        var preview = ExperienceProgression.ApplyToPartyMember(withEffort, reward, learnset);
        // Full movesets defer replacement. Validate every newly eligible move now,
        // before either active or inactive owners commit EXP/EV or a pending choice.
        foreach (var move in learnset.Where(m => m.Level > preview.OldLevel && m.Level <= preview.NewLevel))
            _ = MoveCatalog.Get(move.Move);
        return preview;
    }
}

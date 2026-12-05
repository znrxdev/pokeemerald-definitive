namespace Emerald.Core;

public enum NatureId : byte
{
    Hardy, Lonely, Brave, Adamant, Naughty, Bold, Docile, Relaxed, Impish, Lax,
    Timid, Hasty, Serious, Jolly, Naive, Modest, Mild, Quiet, Bashful, Rash,
    Calm, Gentle, Sassy, Careful, Quirky
}

public readonly record struct IndividualValues(byte Hp, byte Attack, byte Defense, byte Speed, byte SpecialAttack, byte SpecialDefense)
{
    public static IndividualValues Max => new(31, 31, 31, 31, 31, 31);
    public IndividualValues Validate() => this with
    {
        Hp = Validate(Hp), Attack = Validate(Attack), Defense = Validate(Defense), Speed = Validate(Speed),
        SpecialAttack = Validate(SpecialAttack), SpecialDefense = Validate(SpecialDefense)
    };
    private static byte Validate(byte value) => value <= 31 ? value : throw new ArgumentOutOfRangeException(nameof(value));
}

public readonly record struct EffortValues(ushort Hp, ushort Attack, ushort Defense, ushort Speed, ushort SpecialAttack, ushort SpecialDefense)
{
    public EffortValues Validate()
    {
        if (Hp > 255 || Attack > 255 || Defense > 255 || Speed > 255 || SpecialAttack > 255 || SpecialDefense > 255)
            throw new ArgumentOutOfRangeException(nameof(EffortValues));
        if ((uint)Hp + Attack + Defense + Speed + SpecialAttack + SpecialDefense > 510)
            throw new ArgumentOutOfRangeException(nameof(EffortValues), "Expansion MAX_TOTAL_EVS is 510.");
        return this;
    }
}

public readonly record struct DerivedStats(ushort Hp, ushort Attack, ushort Defense, ushort Speed, ushort SpecialAttack, ushort SpecialDefense);

public sealed record PersistentPokemon(
    SpeciesId Species, byte Level, uint Experience, NatureId Nature,
    IndividualValues IVs, EffortValues EVs, ushort AbilityId)
{
    private SpeciesData? BattleFormData { get; init; }
    internal bool HasBattleForm => BattleFormData is not null;

    public SpeciesData GetSpeciesFacts() => BattleFormData ?? SpeciesCatalog.Get(Species);

    internal PersistentPokemon ProjectBattleForm(SpeciesData data, ushort ability) =>
        this with { Species = data.Id, AbilityId = ability, BattleFormData = data };

    public DerivedStats CalculateStats()
    {
        if (Level is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(Level));
        var species = GetSpeciesFacts();
        IVs.Validate(); EVs.Validate();
        static ushort NonHp(byte b, byte iv, ushort ev, byte level) => (ushort)((((2 * b + iv + ev / 4) * level) / 100) + 5);
        var hp = (ushort)((((2 * species.BaseStats.Hp + IVs.Hp + EVs.Hp / 4) * Level) / 100) + Level + 10);
        var atk = NatureRules.Apply(Nature, Stat.Attack, NonHp(species.BaseStats.Attack, IVs.Attack, EVs.Attack, Level));
        var def = NatureRules.Apply(Nature, Stat.Defense, NonHp(species.BaseStats.Defense, IVs.Defense, EVs.Defense, Level));
        var spe = NatureRules.Apply(Nature, Stat.Speed, NonHp(species.BaseStats.Speed, IVs.Speed, EVs.Speed, Level));
        var spa = NatureRules.Apply(Nature, Stat.SpecialAttack, NonHp(species.BaseStats.SpecialAttack, IVs.SpecialAttack, EVs.SpecialAttack, Level));
        var spd = NatureRules.Apply(Nature, Stat.SpecialDefense, NonHp(species.BaseStats.SpecialDefense, IVs.SpecialDefense, EVs.SpecialDefense, Level));
        return new(hp, atk, def, spe, spa, spd);
    }
}

public enum Stat : byte { Hp, Attack, Defense, Speed, SpecialAttack, SpecialDefense }

public static class NatureRules
{
    private static readonly (Stat Up, Stat Down)[] Table =
    [
        (Stat.Attack,Stat.Attack),(Stat.Attack,Stat.Defense),(Stat.Attack,Stat.Speed),(Stat.Attack,Stat.SpecialAttack),(Stat.Attack,Stat.SpecialDefense),
        (Stat.Defense,Stat.Attack),(Stat.Defense,Stat.Defense),(Stat.Defense,Stat.Speed),(Stat.Defense,Stat.SpecialAttack),(Stat.Defense,Stat.SpecialDefense),
        (Stat.Speed,Stat.Attack),(Stat.Speed,Stat.Defense),(Stat.Speed,Stat.Speed),(Stat.Speed,Stat.SpecialAttack),(Stat.Speed,Stat.SpecialDefense),
        (Stat.SpecialAttack,Stat.Attack),(Stat.SpecialAttack,Stat.Defense),(Stat.SpecialAttack,Stat.Speed),(Stat.SpecialAttack,Stat.SpecialAttack),(Stat.SpecialAttack,Stat.SpecialDefense),
        (Stat.SpecialDefense,Stat.Attack),(Stat.SpecialDefense,Stat.Defense),(Stat.SpecialDefense,Stat.Speed),(Stat.SpecialDefense,Stat.SpecialAttack),(Stat.SpecialDefense,Stat.SpecialDefense)
    ];
    public static ushort Apply(NatureId nature, Stat stat, ushort value)
    {
        var (up, down) = Table[(int)nature];
        if (up == down || stat == Stat.Hp) return value;
        if (stat == up) return (ushort)(value * 110 / 100);
        if (stat == down) return (ushort)(value * 90 / 100);
        return value;
    }
}

public static class ExperienceTables
{
    public static uint MediumFast(uint level)
    {
        if (level > 100) throw new ArgumentOutOfRangeException(nameof(level));
        var n = (long)level;
        return (uint)(n * n * n);
    }
    public static uint MediumSlow(uint level)
    {
        if (level > 100) throw new ArgumentOutOfRangeException(nameof(level));
        if (level == 0) return 0;
        if (level == 1) return 1; // Expansion table explicitly defines level 1 as 1.
        var n = (long)level;
        return (uint)Math.Max(0, 6 * n * n * n / 5 - 15 * n * n + 100 * n - 140);
    }

    public static uint Slow(uint level) => level > 100 ? throw new ArgumentOutOfRangeException(nameof(level)) : checked((uint)(5L * level * level * level / 4));
    public static uint Fast(uint level) => level > 100 ? throw new ArgumentOutOfRangeException(nameof(level)) : checked((uint)(4L * level * level * level / 5));
    public static uint Erratic(uint level)
    {
        if (level > 100) throw new ArgumentOutOfRangeException(nameof(level));
        var n = (long)level;
        return checked((uint)(level <= 50 ? (100 - n) * n * n * n / 50
            : level <= 68 ? (150 - n) * n * n * n / 100
            : level <= 98 ? ((1911 - 10 * n) / 3) * n * n * n / 500
            : (160 - n) * n * n * n / 100));
    }
    public static uint Fluctuating(uint level)
    {
        if (level > 100) throw new ArgumentOutOfRangeException(nameof(level));
        var n = (long)level;
        return checked((uint)(level <= 15 ? ((n + 1) / 3 + 24) * n * n * n / 50
            : level <= 36 ? (n + 14) * n * n * n / 50
            : (n / 2 + 32) * n * n * n / 50));
    }

    public static uint For(GrowthRate growthRate, uint level) => growthRate switch
    {
        GrowthRate.MediumFast => MediumFast(level),
        GrowthRate.MediumSlow => MediumSlow(level),
        GrowthRate.Slow => Slow(level),
        GrowthRate.Fast => Fast(level),
        GrowthRate.Erratic => Erratic(level),
        GrowthRate.Fluctuating => Fluctuating(level),
        _ => throw new ArgumentOutOfRangeException(nameof(growthRate)),
    };

    public static byte GetLevel(uint experience)
    {
        for (byte level = 1; level <= 100; level++) if (MediumSlow(level) > experience) return (byte)(level - 1);
        return 100;
    }

    public static byte GetLevel(uint experience, GrowthRate growthRate)
    {
        for (byte level = 1; level <= 100; level++) if (For(growthRate, level) > experience) return (byte)(level - 1);
        return 100;
    }
}

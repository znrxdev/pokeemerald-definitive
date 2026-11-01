using Emerald.Core;

namespace Emerald.Battle;

/// <summary>Gen-3/Expansion stat-stage ratios from src/pokemon.c (stages -6..+6).</summary>
public static class BattleStages
{
    private static readonly (byte Numerator, byte Denominator)[] Ratios =
    [
        (10,40),(10,35),(10,30),(10,25),(10,20),(10,15),(10,10),
        (15,10),(20,10),(25,10),(30,10),(35,10),(40,10)
    ];
    public static byte Default => 6;
    public static byte Min => 0;
    public static byte Max => 12;
    public static byte Clamp(int stage) => (byte)Math.Clamp(stage, Min, Max);
    public static ushort Apply(ushort value, byte stage)
    {
        var ratio = Ratios[Clamp(stage)];
        return (ushort)(value * ratio.Numerator / ratio.Denominator);
    }
    public static byte Change(byte stage, int delta) => Clamp(stage + delta);
    public static byte CountPositive(IEnumerable<byte> combat,IEnumerable<byte>? accuracy=null)
        =>checked((byte)(combat.Sum(stage=>Math.Max(0,stage-Default))+(accuracy?.Sum(stage=>Math.Max(0,stage-Default))??0)));
}

public readonly record struct StatStageChange(Stat Stat, sbyte Delta, byte ResultingStage);

public enum AccuracyStat : byte { Accuracy, Evasion }

public static class ExperienceReward
{
    /// <summary>Expansion's pre-Gen-6 split wild reward: exp yield * defeated level / 7.</summary>
    public static uint For(PersistentPokemon defeated) => Math.Max(1u,
        (uint)(SpeciesCatalog.Get(defeated.Species).ExperienceYield * defeated.Level / 7));

    /// <summary>
    /// Active Expansion configuration: B_SCALED_EXP is GEN_LATEST, therefore
    /// the base reward uses /5; B_TRAINER_EXP_MULTIPLIER is GEN_LATEST, so no
    /// pre-Gen-7 1.5x trainer multiplier is applied. B_SPLIT_EXP is GEN_LATEST,
    /// so each participating sent-in Pokémon receives the full per-faint value.
    /// </summary>
    public static uint ForTrainer(PersistentPokemon defeated) => Math.Max(1u,
        (uint)(SpeciesCatalog.Get(defeated.Species).ExperienceYield * defeated.Level / 5));
}

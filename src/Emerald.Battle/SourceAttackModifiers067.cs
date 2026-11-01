using Emerald.Core;
using System.Text.Json;

namespace Emerald.Battle;

/// <summary>Reviewed user-owned ability phase after selecting and staging the offensive stat.</summary>
public static class SourceAttackModifiers067
{
    private sealed record Profile(int Schema, int Generation, ushort HugePower, ushort PurePower, ushort Guts,
        uint PowerMultiplier, uint GutsMultiplier, int Shift, uint HalfDownBias, string ModifierOwner,
        bool PhysicalOnly, string[] Statuses, string Phase);
    private static readonly Profile Data = Load();

    private static Profile Load()
    {
        using var stream = typeof(SourceAttackModifiers067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.attack-modifiers-067.json")!;
        var data = JsonSerializer.Deserialize<Profile>(stream)!;
        if (data.Schema != 1 || data.Generation != 9 || data.HugePower != 37 || data.PurePower != 74 || data.Guts != 62
            || data.PowerMultiplier != 8192 || data.GutsMultiplier != 6144 || data.Shift != 12 || data.HalfDownBias != 2047
            || data.ModifierOwner != "User" || !data.PhysicalOnly || data.Phase != "AfterSelectedStatStages"
            || !data.Statuses.Order().SequenceEqual(new[] { "Sleep", "Poison", "Burn", "Freeze", "Paralysis", "ToxicPoison" }.Order()))
            throw new InvalidDataException("Unreviewed offensive ability profile.");
        return data;
    }

    public static ushort Apply(ushort attack, MoveData move, DamageInput input)
    {
        // Fixed HP damage bypasses CalcAttackStat. Foul Play/Body Press change
        // the selected stat, never the owner of this ability or primary status.
        if (move.Category != MoveCategory.Physical || move.FixedHpDamage != 0) return attack;
        ushort ability = input.Attacker.AbilityId;
        uint modifier;
        if (ability == Data.HugePower || ability == Data.PurePower) modifier = Data.PowerMultiplier;
        else if (ability == Data.Guts && (input.AttackerStatus != PrimaryStatusCondition.None || input.Burned)) modifier = Data.GutsMultiplier;
        else return attack;
        return checked((ushort)(((uint)attack * modifier + Data.HalfDownBias) >> Data.Shift));
    }
}

using Emerald.Core;
using System.Text.Json;

namespace Emerald.Battle;

/// <summary>Reviewed offensive stat ability phase after selecting and staging the offensive stat.</summary>
public static class SourceAttackModifiers067
{
    private sealed record Profile(int Schema, int Generation, ushort HugePower, ushort PurePower, ushort Guts,
        uint PowerMultiplier, uint GutsMultiplier, int Shift, uint HalfDownBias, string ModifierOwner,
        bool PhysicalOnly, string[] Statuses, string Phase,
        ushort ThickFat, uint ThickFatMultiplier, uint StarterMultiplier);
    private static readonly Profile Data = Load();

    private static Profile Load()
    {
        using var stream = typeof(SourceAttackModifiers067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.attack-modifiers-067.json")!;
        var data = JsonSerializer.Deserialize<Profile>(stream)!;
        if (data.Schema != 1 || data.Generation != 9 || data.HugePower != 37 || data.PurePower != 74 || data.Guts != 62
            || data.PowerMultiplier != 8192 || data.GutsMultiplier != 6144 || data.Shift != 12 || data.HalfDownBias != 2047
            || data.ThickFat != 47 || data.ThickFatMultiplier != 2048 || data.StarterMultiplier != 6144
            || data.ModifierOwner != "User" || !data.PhysicalOnly || data.Phase != "AfterSelectedStatStages"
            || !data.Statuses.Order().SequenceEqual(new[] { "Sleep", "Poison", "Burn", "Freeze", "Paralysis", "ToxicPoison" }.Order()))
            throw new InvalidDataException("Unreviewed offensive ability profile.");
        return data;
    }

    internal static ushort ThickFat => Data.ThickFat;

    internal static bool ThickFatApplies(MoveData move, ushort defenderAbility) =>
        defenderAbility == ThickFat && move.Category != MoveCategory.Status && move.FixedHpDamage == 0
            && move.Type is PokemonType.Fire or PokemonType.Ice;

    internal static bool AbilityBypassRequiresReview(ushort attackerAbility) =>
        attackerAbility is 104 or 163 or 164;

    public static ushort Apply(ushort attack, MoveData move, DamageInput input)
    {
        // Fixed damage and confusion self-hits bypass these stat modifiers.
        if (move.FixedHpDamage != 0) return attack;
        ushort ability = input.Attacker.AbilityId;
        uint modifier = 1u << Data.Shift;
        bool lowHpBoost = CampaignBattleRules066.HasStarterAttackBoost(input.Attacker, move.Type, input.CurrentHp)
            || ability == SourceSpeciesAbilityRules110.Swarm && move.Type == PokemonType.Bug
            && input.CurrentHp is { } hp && hp <= input.Attacker.CalculateStats().Hp / 3;
        if (lowHpBoost)
            modifier = Data.StarterMultiplier;
        else if (move.Category == MoveCategory.Physical)
        {
            // Foul Play/Body Press can select a different stat. The attacker
            // still owns its offensive ability and primary status.
            if (ability == Data.HugePower || ability == Data.PurePower)
                modifier = Data.PowerMultiplier;
            else if (ability == Data.Guts && (input.AttackerStatus != PrimaryStatusCondition.None || input.Burned))
                modifier = Data.GutsMultiplier;
        }
        bool thickFat = ThickFatApplies(move, input.Defender.AbilityId);
        if (thickFat)
        {
            if (AbilityBypassRequiresReview(ability))
                throw new NotSupportedException("Thick Fat with ability bypass requires source review.");
            modifier = (modifier * Data.ThickFatMultiplier + Data.HalfDownBias) >> Data.Shift;
        }
        uint adjusted = ((uint)attack * modifier + Data.HalfDownBias) >> Data.Shift;
        return checked((ushort)(lowHpBoost && !thickFat ? Math.Max(1u, adjusted) : adjusted));
    }
}

using Emerald.Core;

namespace Emerald.Battle;

/// <summary>Attack, accuracy and field ability IDs used by the evolved opening species.</summary>
public static class SourceSpeciesAbilityRules110
{
    public const ushort CompoundEyes = 14;
    public const ushort Swarm = 68;
    public const ushort Rivalry = 79;
    public const ushort QuickFeet = 95;
    public const ushort Moxie = 153;

    internal static uint RivalryPower(DamageInput input)
    {
        const uint neutral = 4096;
        if (input.Attacker.AbilityId != Rivalry) return neutral;
        bool? attackerFemale = Female(input.Attacker.GetSpeciesFacts().GenderRatio, input.AttackerPersonality);
        bool? defenderFemale = Female(input.Defender.GetSpeciesFacts().GenderRatio, input.DefenderPersonality);
        if (attackerFemale is null || defenderFemale is null) return neutral;
        return attackerFemale == defenderFemale ? 5120u : 3072u;
    }

    private static bool? Female(byte genderRatio, uint? personality) => genderRatio switch
    {
        255 => null,
        254 => true,
        0 => false,
        var ratio when personality is { } pid => (pid & 0xff) < ratio,
        _ => null
    };
}

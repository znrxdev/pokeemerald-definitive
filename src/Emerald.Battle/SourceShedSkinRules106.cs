using System.Text.Json;
using Emerald.Core;

namespace Emerald.Battle;

public sealed record EndTurnStatusCheck106(PersistentStatus Before, PersistentStatus After,
    ushort? Roll16, bool Cured, Sfc32State RandomBefore, Sfc32State RandomAfter);
public sealed record EndTurnAbility106(int Actor, ushort Ability, EndTurnStatusCheck106 Check);

/// <summary>Effective Expansion GEN9 cure phase. Rendering never calls this rule.</summary>
public static class SourceShedSkinRules106
{
    private sealed record Profile(int Schema, int Generation, ushort Ability, uint Numerator,
        uint Denominator, string Ordering, Dictionary<string, string> Messages);
    private static readonly Profile Data = Load();
    public static ushort Ability => Data.Ability;

    public static bool Activates(ushort roll16) => (Data.Denominator * roll16 >> 16)
        >= Data.Denominator - Data.Numerator;

    public static EndTurnStatusCheck106? Check(ushort hp, ushort effectiveAbility, PersistentStatus status,
        ref Sfc32Random random)
    {
        if (hp == 0 || effectiveAbility != Ability || status.Condition == PrimaryStatusCondition.None) return null;
        var before = random.Capture();
        ushort roll = random.Next16();
        bool cured = Activates(roll);
        return new(status, cured ? new(PrimaryStatusCondition.None, 0, 0) : status,
            roll, cured, before, random.Capture());
    }

    public static string CureMessage(PrimaryStatusCondition status, string prefixedName) =>
        Data.Messages.TryGetValue(status.ToString(), out var text)
            ? text.Replace("{NAME}", prefixedName, StringComparison.Ordinal)
            : throw new ArgumentOutOfRangeException(nameof(status));

    private static Profile Load()
    {
        using var stream = typeof(SourceShedSkinRules106).Assembly.GetManifestResourceStream(
            "Emerald.Battle.Data.end-turn-abilities-106.json")
            ?? throw new InvalidDataException("Missing end-turn ability source data.");
        var data = JsonSerializer.Deserialize<Profile>(stream)
            ?? throw new InvalidDataException("Empty end-turn ability source data.");
        if (data.Schema != 1 || data.Generation != 9 || data.Ability != 61 ||
            data.Numerator != 1 || data.Denominator != 3 || data.Ordering != "SpeedDescendingStableBattlerId" ||
            data.Messages.Count != 6)
            throw new InvalidDataException("Unreviewed Shed Skin configuration.");
        return data;
    }
}

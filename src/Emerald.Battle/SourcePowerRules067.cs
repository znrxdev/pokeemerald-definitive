using Emerald.Core;
using System.Text.Json;

namespace Emerald.Battle;

/// <summary>Reviewed base-power abilities. Fields and unreviewed item or
/// suppression combinations remain separate contracts.</summary>
public static class SourcePowerRules067
{
    private sealed record Profile(int Schema, int Generation, ushort Reckless,
        ushort[] RecklessMoves, ushort IronFist, ushort[] PunchingMoves,
        uint Scale, uint Modifier, uint HalfDownOffset, ushort Technician,
        ushort[] TechnicianMoves, ushort[] TechnicianBlockedMoves,
        ushort TechnicianThreshold, uint TechnicianModifier,
        ushort MegaLauncher, uint PulseModifier);

    private static readonly Profile Data = Load();
    private static readonly HashSet<MoveId> RecoilMoves = Data.RecklessMoves.Select(id => (MoveId)id).ToHashSet();
    private static readonly HashSet<MoveId> PunchMoves = Data.PunchingMoves.Select(id => (MoveId)id).ToHashSet();

    private static readonly HashSet<MoveId> PulseMoves = SourceDirectMoveCatalog067.Rows
        .Where(row => row.InteractionFlags.Contains("pulseMove")).Select(row => (MoveId)row.Id).ToHashSet();
    private static readonly HashSet<MoveId> TechnicianMoves = Data.TechnicianMoves.Select(id => (MoveId)id).ToHashSet();
    private static readonly HashSet<MoveId> UnreviewedTechnicianMoves = Data.TechnicianBlockedMoves.Select(id => (MoveId)id).ToHashSet();

    private static Profile Load()
    {
        using var stream = typeof(SourcePowerRules067).Assembly
            .GetManifestResourceStream("Emerald.Battle.Data.power-067.json")!;
        var data = JsonSerializer.Deserialize<Profile>(stream)!;
        if (data.Schema != 1 || data.Generation != 9 || data.Reckless != 120
            || data.IronFist != 89 || data.RecklessMoves.Distinct().Count() != 12
            || data.PunchingMoves.Distinct().Count() != 18 || data.Scale != 4096
            || data.Modifier != 4915 || data.HalfDownOffset != 2047
            || data.Technician != 101 || data.TechnicianThreshold != 60
            || data.TechnicianModifier != 6144 || data.TechnicianMoves.Distinct().Count() != 124
            || data.TechnicianBlockedMoves.Distinct().Count() != 7
            || data.MegaLauncher != 178 || data.PulseModifier != 6144)
            throw new InvalidDataException("Unreviewed base-power modifier profile.");
        return data;
    }

    public static bool IsReckless(ushort ability) => ability == Data.Reckless;
    public static bool AppliesTo(MoveId move, ushort ability)
        => (IsReckless(ability) && RecoilMoves.Contains(move))
            || (ability == Data.IronFist && PunchMoves.Contains(move))
            || (ability == Data.Technician && TechnicianMoves.Contains(move))
            || (ability == Data.MegaLauncher && PulseMoves.Contains(move));

    public static ushort BoostPower(ushort power) => ApplyModifier(power, Data.Modifier);

    private static ushort ApplyModifier(ushort power, uint modifier)
        => checked((ushort)(((uint)power * modifier + Data.HalfDownOffset) / Data.Scale));

    public static bool IsUnreviewed(MoveId move, ushort ability)
        => ability == Data.Technician && UnreviewedTechnicianMoves.Contains(move);

    public static MoveData Apply(MoveData move, ushort ability,uint moveModifier=4096)
    {
        uint modifier=moveModifier;
        if(AppliesTo(move.Id,ability))
        {
            uint abilityModifier = Data.Modifier;
            if (ability == Data.Technician)
                abilityModifier = move.Power <= Data.TechnicianThreshold ? Data.TechnicianModifier : Data.Scale;
            else if (ability == Data.MegaLauncher)
                abilityModifier = Data.PulseModifier;
            modifier=checked((uint)(((ulong)modifier*abilityModifier+Data.Scale/2)/Data.Scale));
        }
        return modifier==Data.Scale?move:move with{Power=ApplyModifier(move.Power,modifier)};
    }
}

public sealed partial class BattleState
{
    private void PreflightPower067(int actor, MoveId move)
    {
        var user = _participants[actor];
        if (SourcePowerRules067.IsUnreviewed(move, user.Pokemon.AbilityId))
            throw new NotSupportedException("Technician intrinsic-power or target contract requires review; no command committed.");
        if (!SourcePowerRules067.AppliesTo(move, user.Pokemon.AbilityId)) return;
        if (user.HeldItem is not null&&!SourceConditionalPower067.ReviewedPowerItem(move,user.HeldItem)
            || _participants.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == SourceRecoilRules067.Gas)
            || _doublesReserves.SelectMany(side => side)
                .Any(p => !p.IsFainted && p.Pokemon.AbilityId == SourceRecoilRules067.Gas))
            throw new NotSupportedException("Power ability with held items or suppression requires a separate contract; no command committed.");
    }
}

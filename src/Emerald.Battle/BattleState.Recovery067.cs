using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public sealed record MoveRecovery067(int Actor,ushort HpBefore,ushort HpAfter,ushort Requested,ushort Restored,string Reason);
public static class SourceRecoveryRules067
{
    private sealed record Profile(int Schema,int Generation,int HealDivisor,int MinimumHeal,Dictionary<string,ushort> UnsupportedOrderAbilities,int AquaRingDivisor);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceRecoveryRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.recovery-067.json")!;
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||d.HealDivisor!=2||d.MinimumHeal!=1||d.AquaRingDivisor!=16||d.UnsupportedOrderAbilities.Count!=4)throw new InvalidDataException("Unreviewed recovery profile.");return d;
    }
    public static ushort Amount(ushort maximum)=>(ushort)Math.Max(Data.MinimumHeal,maximum/Data.HealDivisor);
    internal static ushort Amount(MoveId move, ushort maximum, bool activeRain) =>
        activeRain && move is MoveId.MorningSun or MoveId.Synthesis or MoveId.Moonlight
            ? (ushort)Math.Max(Data.MinimumHeal, maximum / 4) : Amount(maximum);
    internal static ushort TargetedAmount(ushort maximum, bool megaLauncher)
        // Half HP rounds up. The boosted three-quarters amount rounds half down.
        => (ushort)Math.Max(Data.MinimumHeal, megaLauncher ? (maximum * 3 + 1) / 4 : (maximum + 1) / 2);
    internal static ushort AquaRingAmount(ushort maximum, bool bigRoot)
    {
        int amount = maximum / Data.AquaRingDivisor;
        if (bigRoot) amount = amount * 1300 / 1000;
        return (ushort)Math.Max(Data.MinimumHeal, amount);
    }
    public static bool UnsupportedOrder(ushort ability)=>Data.UnsupportedOrderAbilities.Values.Contains(ability);
}
public sealed partial class BattleState
{
    private void PreflightRecovery067(int actor,MoveId move)
    {
        if(SourceDirectMoveCatalog067.IsHpRecovery(move)&&SourceRecoveryRules067.UnsupportedOrder(_participants[actor].Pokemon.AbilityId))
            throw new NotSupportedException("Recovery priority/order ability requires source review; no turn committed.");
    }
    private static void PreflightAquaRing067(int actor, MoveId move, IReadOnlyList<BattleParticipant067> members)
    {
        const ushort triage = 205;
        // Aqua Ring has no healingMove flag. Triage leaves its priority alone.
        ushort ability = members[actor].Pokemon.AbilityId;
        if (move == MoveId.AquaRing && ability != triage && SourceRecoveryRules067.UnsupportedOrder(ability))
            throw new NotSupportedException("Aqua Ring priority/order ability requires source review; no turn committed.");
        if (members.Any(p => p.Hp > 0 && p.HeldItem == ItemId.BigRoot && !SourceEntryItemRules067.Active(p.Pokemon.AbilityId)
                && (p.Volatile.AquaRing || (p == members[actor] && move == MoveId.AquaRing)))
            && members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == SourceRecoilRules067.Gas))
            throw new NotSupportedException("Aqua Ring with Big Root under Klutz suppression requires source review; no turn committed.");
    }

    private ActionResult ExecuteAquaRing067(int actor)
    {
        var participant = _participants[actor];
        bool started = participant.Volatile.TryApplyAquaRing();
        LastMessage = started
            ? $"{participant.Pokemon.GetSpeciesFacts().Name} surrounded itself with a veil of water!"
            : "But it failed!";
        return new(true, started, MoveId.AquaRing, null, null, AquaRingStarted: started);
    }

    private IReadOnlyList<MoveRecovery067>? ApplyEndTurnAquaRing067(IReadOnlyList<int> order)
    {
        List<MoveRecovery067>? recoveries = null;
        foreach (int actor in order)
        {
            var participant = _participants[actor];
            if (participant.Hp == 0 || !participant.Volatile.AquaRing) continue;
            ushort before = participant.Hp, maximum = participant.Pokemon.CalculateStats().Hp;
            if (before == maximum) continue;
            bool bigRoot = participant.HeldItem == ItemId.BigRoot && SourceEntryItemRules067.Active(participant.Pokemon.AbilityId);
            ushort amount = SourceRecoveryRules067.AquaRingAmount(maximum, bigRoot);
            participant.Hp = (ushort)Math.Min(maximum, before + amount);
            (recoveries ??= []).Add(new(actor, before, participant.Hp, amount, (ushort)(participant.Hp - before), "AquaRing"));
        }
        return recoveries?.AsReadOnly();
    }

    private ActionResult ExecuteRecovery067(int actor, int recipient, MoveId move)
    {
        var participant = _participants[recipient];
        ushort before = participant.Hp, maximum = participant.Pokemon.CalculateStats().Hp;
        bool targeted = SourceDirectMoveCatalog067.IsTargetedHpRecovery(move);
        ushort amount = targeted
            ? SourceRecoveryRules067.TargetedAmount(maximum, SourcePowerRules067.MegaLauncherApplies(move, _participants[actor].Pokemon.AbilityId))
            : SourceRecoveryRules067.Amount(move, maximum, RainAffectsBattle067);
        participant.Hp = (ushort)Math.Min(maximum, before + amount);
        ushort restored = (ushort)(participant.Hp - before);
        var result = new MoveRecovery067(recipient, before, participant.Hp, amount, restored, restored == 0 ? "AlreadyAtFullHp" : "Recovered");
        LastMessage = restored == 0 ? "HP is already full" : $"{participant.Pokemon.Species} recovered {restored} HP";
        return new(true, !targeted || restored > 0, move, null, null, Recovery: result);
    }
}

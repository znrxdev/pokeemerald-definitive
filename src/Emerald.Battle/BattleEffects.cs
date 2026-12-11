using Emerald.Core;

namespace Emerald.Battle;

public enum SecondaryEffectFailure : byte
{
    None = 0,
    ChanceMiss,
    AlreadyAffected,
    TypeImmune,
    StageAtLimit,
    TargetAlreadyActed,
    Unsupported,
    AbilityBlocked,
    ItemBlocked,
    RecipientFainted,
}

public readonly record struct SecondaryEffectResult(
    SecondaryEffectKind Kind,
    bool Applied,
    byte Chance,
    byte Roll,
    SecondaryEffectFailure Failure,
    Stat? Stat,
    sbyte Delta,
    byte ResultingStage,
    IReadOnlyList<SecondaryStatResult>? Changes=null,
    IReadOnlyList<StatReaction067>? Reactions=null);
public sealed record SecondaryStatResult(Stat? Stat,AccuracyStat? Accuracy,sbyte Delta,byte Before,byte After,SecondaryEffectFailure Failure=SecondaryEffectFailure.None);

/// <summary>Battle-local volatile effects. These are never serialized into a save.</summary>
public sealed class BattleVolatileState
{
    public bool FocusEnergy {get;private set;}
    public bool AquaRing { get; private set; }
    internal (int Binder, MoveId Move, byte Turns)? Binding { get; set; }
    internal bool DefenseCurl { get; set; }
    internal bool Soaked { get; set; }
    internal MoveId? ChargedMove { get; set; }
    internal MoveId? RechargeMove { get; set; }
    internal bool LoafsOnNextMove { get; set; }
    internal byte YawnTurns { get; set; }
    internal BideCharge? Bide { get; set; }
    internal byte RolloutHits { get; set; }
    internal byte FuryCutterHits { get; set; }
    internal byte Stockpiles { get; set; }
    internal byte StockpileDefense { get; set; }
    internal byte StockpileSpecialDefense { get; set; }
    internal bool TryApplyAquaRing()
    {
        if (AquaRing) return false;
        AquaRing = true;
        return true;
    }
    public bool TryApplyFocusEnergy(){if(FocusEnergy)return false;FocusEnergy=true;return true;}
    public byte ConfusionTurns {get;private set;}
    public bool TryApplyConfusion(byte turns){if(turns is <2 or >5)throw new ArgumentOutOfRangeException(nameof(turns));if(ConfusionTurns>0)return false;ConfusionTurns=turns;return true;}
    public bool AdvanceConfusion(){if(ConfusionTurns>0)ConfusionTurns--;return ConfusionTurns>0;}
    public bool Flinched { get; private set; }
    public bool Protected {get;private set;}
    public bool Endured {get;private set;}
    public byte ConsecutiveProtectUses {get;private set;}
    public void CompleteProtection(bool success,bool protectSelf=true,bool endure=false){Protected=success&&protectSelf;Endured=success&&endure;ConsecutiveProtectUses=success?(byte)Math.Min(255,ConsecutiveProtectUses+1):(byte)0;}
    public void ResetProtectionChain()=>ConsecutiveProtectUses=0;
    public byte TauntTurns { get; private set; }
    public MoveId? LastMove { get; private set; }
    public MoveId? DisabledMove { get; private set; }
    public byte DisableTurns { get; private set; }
    public bool Tormented { get; private set; }
    public MoveId? EncoredMove { get; private set; }
    public byte EncoreTurns { get; private set; }
    private int _encoreSlot;
    public bool TryApplyEncore(IReadOnlyDictionary<MoveId,byte> moves,IReadOnlyList<MoveId> order,bool targetHasActed)
    {
        if(EncoredMove is not null||LastMove is not {} last||SourcePpRules067.EncoreBanned(last)||!moves.TryGetValue(last,out var pp)||pp==0)return false;
        EncoredMove=last;_encoreSlot=order.ToList().IndexOf(last);EncoreTurns=(byte)(targetHasActed?4:3);return true;
    }
    public void RecordMove(MoveId move)=>LastMove=move;
    public bool TryApplyDisable(IReadOnlyDictionary<MoveId,byte> moves)
    {
        if(DisabledMove is not null||LastMove is not {} last||!moves.TryGetValue(last,out var pp)||pp==0)return false;
        DisabledMove=last;DisableTurns=4;return true;
    }
    public bool TryApplyTorment()
    {
        if(Tormented)return false;
        Tormented=true;return true;
    }
    public bool TryApplyTaunt(bool targetHasActed)
    {
        if(TauntTurns!=0)return false;
        TauntTurns=(byte)(targetHasActed?4:3);return true;
    }
    public void Reset(){FocusEnergy=false;AquaRing=false;Binding=null;DefenseCurl=false;Soaked=false;ChargedMove=null;RechargeMove=null;LoafsOnNextMove=false;YawnTurns=0;Bide=null;RolloutHits=0;FuryCutterHits=0;Stockpiles=0;StockpileDefense=0;StockpileSpecialDefense=0;ConfusionTurns=0;Protected=false;Endured=false;ConsecutiveProtectUses=0;Flinched=false;TauntTurns=0;LastMove=null;DisabledMove=null;DisableTurns=0;Tormented=false;EncoredMove=null;EncoreTurns=0;_encoreSlot=0;}

    public bool TryApplyFlinch(bool targetHasActed)
    {
        if (targetHasActed || Flinched)
            return false;
        Flinched = true;
        return true;
    }

    public bool ConsumeFlinch()
    {
        if (!Flinched)
            return false;
        Flinched = false;
        return true;
    }

    public void ClearTurnEnd(IEnumerable<MoveId>? knownMoves=null,IReadOnlyDictionary<MoveId,byte>? pp=null)
    {
        Flinched=false;Protected=false;Endured=false;
        if(TauntTurns>0)TauntTurns--;
        if(DisableTurns>0)
        {
            if(knownMoves is not null&&!knownMoves.Contains(DisabledMove!.Value))DisableTurns=0;
            else DisableTurns--;
            if(DisableTurns==0)DisabledMove=null;
        }
        if(EncoreTurns>0)
        {
            EncoreTurns--;
            if(EncoreTurns==0||(knownMoves is not null&&knownMoves.ElementAtOrDefault(_encoreSlot)!=EncoredMove)||(pp is not null&&(!pp.TryGetValue(EncoredMove!.Value,out var remaining)||remaining==0)))
            {
                EncoredMove=null;EncoreTurns=0;_encoreSlot=0;
            }
        }
    }
}

/// <summary>
/// Source-backed subset of Expansion's ADDITIONAL_EFFECTS/RandomPercentage path.
/// A chance of zero is the production convention for a guaranteed primary effect;
/// Probabilities below100 consume one weighted roll; the successful bucket is last.
/// </summary>
public static class SecondaryEffectRules
{
    public static byte RollPercent(ref Sfc32Random random) => (byte)((100u * random.Next16()) >> 16);

    public static bool ChancePasses(int chance, ref Sfc32Random random, out byte roll)
    {
        if (chance == 0 || chance >= 100)
        {
            roll = 0;
            return true;
        }

        roll = RollPercent(ref random);
        return roll >= 100-chance;
    }

    public static PrimaryStatusCondition? ToPrimaryStatus(SecondaryEffectKind kind) => kind switch
    {
        SecondaryEffectKind.Burn => PrimaryStatusCondition.Burn,
        SecondaryEffectKind.Poison => PrimaryStatusCondition.Poison,
        SecondaryEffectKind.Paralysis => PrimaryStatusCondition.Paralysis,
        SecondaryEffectKind.Freeze => PrimaryStatusCondition.Freeze,
        SecondaryEffectKind.Toxic => PrimaryStatusCondition.ToxicPoison,
        _ => null,
    };
}

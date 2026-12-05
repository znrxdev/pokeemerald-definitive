using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

/// <summary>Reviewed native intrinsic-power and later move-modifier phases.</summary>
public static class SourceConditionalPower067
{
    private sealed record Row(ushort Id,string Rule);
    private sealed record HpThreshold(int InclusiveUpper,ushort Power);
    private sealed record Profile(int Schema,int Generation,Row[] Moves,ushort Comatose,ushort Gas,bool BurnFacadeExempt,bool Frostbite,int PositiveStageStep,int PunishmentBase,int PunishmentCap,ushort[] SpeedRatioPowers,int GyroNumerator,int GyroCap,int GyroZeroPower,int HpFractionScale,int HpMinimumPower,HpThreshold[] FlailThresholds);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceConditionalPower067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.conditional-power-067.json")!;
        var data=JsonSerializer.Deserialize<Profile>(stream)!;
        if(data.Schema!=1||data.Generation!=9||data.Moves.Length!=18||data.Comatose!=213||data.Gas!=256||!data.BurnFacadeExempt||data.Frostbite||data.PositiveStageStep!=20||data.PunishmentBase!=60||data.PunishmentCap!=200||!data.SpeedRatioPowers.SequenceEqual(new ushort[]{40,60,80,120,150})||data.GyroNumerator!=25||data.GyroCap!=150||data.GyroZeroPower!=1||data.HpFractionScale!=48||data.HpMinimumPower!=1||!data.FlailThresholds.SequenceEqual(new[]{new HpThreshold(1,200),new(4,150),new(9,100),new(16,80),new(32,40),new(48,20)})||!data.Moves.Select(r=>r.Rule).Order().SequenceEqual(new[]{"Brine","Facade","Flail","Flail","GyroBall","NoItem","Punishment","SpeedRatio","StoredPower","StoredPower","TargetHp","TargetHp","TargetHp","TargetPoison","TargetStatus","UserHp","UserHp","UserHp"}))throw new InvalidDataException("Unreviewed conditional power profile.");return data;
    }
    private static string? Rule(MoveId move) => move switch
    {
        MoveId.BarbBarrage => "TargetPoison",
        MoveId.InfernalParade => "TargetStatus",
        _ => Data.Moves.SingleOrDefault(row => row.Id == (ushort)move)?.Rule
    };
    public static bool Contains(MoveId move)=>Rule(move) is not null;
    internal static bool NeedsNonzeroTargetSpeed(MoveId move)=>Rule(move)=="SpeedRatio";
    public static bool IgnoresBurn(MoveId move)=>Rule(move)=="Facade";
    private static bool Poisoned(PrimaryStatusCondition status)=>status is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison;
    public static MoveData Intrinsic(MoveData move,DamageInput input)
    {
        if(Rule(move.Id)=="TargetHp")
        {
            int maximum=input.Defender.CalculateStats().Hp,current=input.DefenderHp??maximum;
            if(current>maximum)throw new ArgumentOutOfRangeException(nameof(input),"Target current HP exceeds owned maximum.");
            return move with{Power=checked((ushort)Math.Max(Data.HpMinimumPower,current*move.Power/maximum))};
        }
        if(Rule(move.Id) is "UserHp" or "Flail")
        {
            int maximum=input.Attacker.CalculateStats().Hp,current=input.CurrentHp??maximum;
            if(current>maximum)throw new ArgumentOutOfRangeException(nameof(input),"Current HP exceeds owned maximum.");
            if(Rule(move.Id)=="UserHp")return move with{Power=checked((ushort)Math.Max(Data.HpMinimumPower,current*move.Power/maximum))};
            int fraction=current*Data.HpFractionScale/maximum;
            if(fraction==0&&current>0)fraction=1;
            return move with{Power=Data.FlailThresholds.First(row=>fraction<=row.InclusiveUpper).Power};
        }
        if(Rule(move.Id) is "SpeedRatio" or "GyroBall")
        {
            ushort user=input.AttackerSpeed??ActionOrderResolver.EffectiveSpeed(input.Attacker.CalculateStats().Speed,BattleStages.Default,input.AttackerStatus,input.Attacker.AbilityId);
            ushort target=input.DefenderSpeed??ActionOrderResolver.EffectiveSpeed(input.Defender.CalculateStats().Speed,BattleStages.Default,input.DefenderStatus,input.Defender.AbilityId);
            if(Rule(move.Id)=="SpeedRatio")
            {
                if(target==0)throw new NotSupportedException("Native Electro Ball target-zero division requires review.");
                return move with{Power=Data.SpeedRatioPowers[Math.Min(user/target,Data.SpeedRatioPowers.Length-1)]};
            }
            return move with{Power=checked((ushort)(user==0?Data.GyroZeroPower:Math.Min(Data.GyroCap,Data.GyroNumerator*target/user+1)))};
        }
        if(Rule(move.Id)=="StoredPower")return move with{Power=checked((ushort)(move.Power+Data.PositiveStageStep*input.AttackerPositiveStages))};
        if(Rule(move.Id)=="Punishment")return move with{Power=checked((ushort)Math.Min(Data.PunishmentCap,Data.PunishmentBase+Data.PositiveStageStep*input.DefenderPositiveCombatStages))};
        bool doubled=Rule(move.Id) switch
        {
            "NoItem"=>input.HeldItem is null,
            "TargetStatus"=>input.DefenderStatus!=PrimaryStatusCondition.None||input.Defender.AbilityId==Data.Comatose,
            "TargetPoison"=>Poisoned(input.DefenderStatus),
            _=>false
        };
        return doubled?move with{Power=checked((ushort)(move.Power*2))}:move;
    }
    public static uint Modifier(MoveId move,DamageInput input)
    {
        var status=input.AttackerStatus==PrimaryStatusCondition.None&&input.Burned?PrimaryStatusCondition.Burn:input.AttackerStatus;
        bool doubled=Rule(move) switch
        {
            "Facade"=>status is PrimaryStatusCondition.Burn or PrimaryStatusCondition.Paralysis||Poisoned(status),
            "Brine"=>(input.DefenderHp??input.Defender.CalculateStats().Hp)<=input.Defender.CalculateStats().Hp/2,
            _=>false
        };
        return doubled?8192u:4096u;
    }
    internal static bool ReviewedPowerItem(MoveId move,ItemId? item)
        =>Rule(move)=="NoItem"&&item is ItemId.BigRoot or ItemId.ProtectivePads or ItemId.WhiteHerb
            ||Rule(move)=="TargetHp"&&item==ItemId.ProtectivePads;
}

public sealed partial class BattleState
{
    private static readonly HashSet<ushort> ConditionalUserAbilities067=[0,10,11,26,37,62,74,65,66,67,89,98,101,103,203];
    private static readonly HashSet<ushort> ConditionalTargetAbilities067=[0,10,11,26,37,62,74,4,5,9,19,24,28,38,46,49,64,65,66,67,75,98,101,103,133,160,192,213];
    private void PreflightConditionalPower067(int actor,MoveId move)
    {
        // Both intrinsic-power and mixed defending-stat rows need the same
        // bounded role/item/field context before their shared damage commits.
        if(!SourceConditionalPower067.Contains(move)&&!SourceDirectMoveCatalog067.HasMixedDefendingStat(move)&&!SourceDirectMoveCatalog067.HasNonstandardAttackingStat(move))return;
        // A base speed >=8 stays nonzero even at -6 stages and GEN9 paralysis.
        // Guard every potential target, including before earlier actions can lower speed.
        if(SourceConditionalPower067.NeedsNonzeroTargetSpeed(move)&&(_participants.Where((p,id)=>id!=actor&&p.Hp>0).Any(p=>p.Pokemon.CalculateStats().Speed<8)
            ||_doublesReserves.SelectMany(side=>side).Any(p=>!p.IsFainted&&p.Pokemon.CalculateStats().Speed<8)))
            throw new NotSupportedException("Electro Ball potential low-speed target requires native zero-divisor review; no command committed.");
        ushort userAbility = _participants[actor].Pokemon.AbilityId;
        if(!(ConditionalUserAbilities067.Contains(userAbility) || AdditionalEffectMoves.SheerForceApplies(move, userAbility))
            ||_participants[actor].HeldItem is{} item&&item is not(ItemId.BigRoot or ItemId.ProtectivePads or ItemId.WhiteHerb)
            ||_participants.Where((p,id)=>id!=actor&&p.Hp>0).Any(p=>!ConditionalTargetAbilities067.Contains(p.Pokemon.AbilityId)
                ||p.HeldItem is{} held&&held is not(ItemId.WhiteHerb or ItemId.CovertCloak or ItemId.ProtectivePads))
            ||_doublesReserves.SelectMany(side=>side).Any(p=>!p.IsFainted&&p.Pokemon.AbilityId==SourceRecoilRules067.Gas))
            throw new NotSupportedException("Conditional power ability/item/suppression context requires source review; no command committed.");
    }
}

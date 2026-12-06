using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

/// <summary>Native hectogram thresholds and ratios in the shared intrinsic-power phase.</summary>
public static class SourceWeightPower067
{
    private sealed record Row(ushort Id,string Rule);
    private sealed record Species(ushort Id,ushort WeightHectograms);
    private sealed record Threshold(uint ExclusiveUpper,ushort Power);
    private sealed record Parameters(Threshold[] Thresholds,ushort MaximumPower,ushort[] RatioPowers);
    private sealed record Profile(int Schema,int Generation,Row[] Moves,Species[] Species,ushort HeavyMetal,ushort LightMetal,Parameters Parameters);
    private static readonly Profile Data=Load();
    private static readonly IReadOnlyDictionary<SpeciesId,ushort> Weights=Data.Species.ToDictionary(r=>(SpeciesId)r.Id,r=>r.WeightHectograms);
    private static Profile Load()
    {
        using var stream=typeof(SourceWeightPower067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.weight-power-067.json")!;
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||d.Moves.Length!=4||d.HeavyMetal!=134||d.LightMetal!=135||d.Species.Any(r=>r.WeightHectograms==0)
            ||!d.Species.Select(r=>r.Id).Order().SequenceEqual(Enum.GetValues<SpeciesId>().Select(s=>(ushort)s).Order())||d.Parameters.Thresholds.Length!=5||d.Parameters.MaximumPower!=120||!d.Parameters.RatioPowers.SequenceEqual(new ushort[]{40,40,60,80,100,120}))throw new InvalidDataException("Unreviewed weight power profile.");return d;
    }
    public static bool Contains(MoveId move)=>Data.Moves.Any(r=>r.Id==(ushort)move);
    public static uint EffectiveWeight(SpeciesId species,ushort ability)
    {
        uint weight=Weights[species];
        if(ability==Data.HeavyMetal)weight*=2;
        else if(ability==Data.LightMetal)weight/=2;
        return Math.Max(1u,weight);
    }
    public static ushort Power(MoveId move,uint attackerWeight,uint targetWeight)
    {
        targetWeight=Math.Max(1u,targetWeight);attackerWeight=Math.Max(1u,attackerWeight);
        var rule=Data.Moves.Single(r=>r.Id==(ushort)move).Rule;
        if(rule=="TargetWeight")return Data.Parameters.Thresholds.FirstOrDefault(r=>targetWeight<r.ExclusiveUpper)?.Power??Data.Parameters.MaximumPower;
        if(rule!="WeightRatio")throw new InvalidDataException("Unknown weight power rule.");
        return Data.Parameters.RatioPowers[(int)Math.Min(attackerWeight/targetWeight,(uint)Data.Parameters.RatioPowers.Length-1)];
    }
    internal static MoveData Intrinsic(MoveData move,DamageInput input)=>Contains(move.Id)
        ?move with{Power=Power(move.Id,EffectiveWeight(input.Attacker.Species,input.Attacker.AbilityId),EffectiveWeight(input.Defender.Species,input.Defender.AbilityId))}:move;
}

public sealed partial class BattleState
{
    private static readonly HashSet<ushort> WeightUserAbilities067=[0,65,66,67,89,98,101,103,134,135,203,
        SourceSpeciesAbilityRules110.CompoundEyes,SourceTruantRules.Truant,SourceTruantRules.VitalSpirit];
    private static readonly HashSet<ushort> WeightTargetAbilities067=[0,4,5,9,19,24,28,38,46,49,64,65,66,67,75,98,103,133,134,135,160,192,
        SourceSpeciesAbilityRules110.CompoundEyes,SourceTruantRules.Truant,SourceTruantRules.VitalSpirit];
    private void PreflightWeightPower067(int actor,MoveId move)
    {
        if(!SourceWeightPower067.Contains(move))return;
        if(!WeightUserAbilities067.Contains(_participants[actor].Pokemon.AbilityId)
            ||_participants[actor].HeldItem is{} item&&item is not(ItemId.BigRoot or ItemId.ProtectivePads or ItemId.WhiteHerb)
            ||_participants.Where((p,id)=>id!=actor&&p.Hp>0).Any(p=>!WeightTargetAbilities067.Contains(p.Pokemon.AbilityId)
                ||p.HeldItem is{} held&&held is not(ItemId.WhiteHerb or ItemId.CovertCloak or ItemId.ProtectivePads))
            ||_doublesReserves.SelectMany(side=>side).Any(p=>!p.IsFainted&&p.Pokemon.AbilityId==SourceRecoilRules067.Gas))
            throw new NotSupportedException("Weight power item/ability/field/suppression context requires source review; no command committed.");
    }
}

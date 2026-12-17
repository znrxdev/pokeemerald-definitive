using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

/// <summary>Ordinary unsuppressed target phases, projected from native target-failure code.</summary>
public static class SourceTargetAbilityRules
{
    private sealed record Profile(int Schema,ushort Levitate,ushort VoltAbsorb,ushort WaterAbsorb,int HealDivisor,string Phase,bool GroundStatusImmune,bool AbsorbStatus);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=BattleResources.Open("target-abilities.json");
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Levitate!=26||d.VoltAbsorb!=10||d.WaterAbsorb!=11||d.HealDivisor!=4||d.Phase!="AfterProtectBeforeAccuracy"||d.GroundStatusImmune||!d.AbsorbStatus)throw new InvalidDataException("Unreviewed target ability profile.");return d;
    }
    public static bool Absorbs(MoveData move,ushort ability)=>ability==Data.VoltAbsorb&&move.Type==PokemonType.Electric||ability==Data.WaterAbsorb&&move.Type==PokemonType.Water;
    public static bool Levitates(MoveData move,ushort ability)=>ability==Data.Levitate&&move.Type==PokemonType.Ground&&move.Category!=MoveCategory.Status;
    // Soundproof is a target failure before accuracy, with no heal or draw.
    public static bool Blocks(MoveData move,ushort ability)=>Absorbs(move,ability)||Levitates(move,ability)||move.SoundBased&&ability==43
        ||ability==171&&SourceMoveSupplement.Flag(move.Id,"ballisticMove")||move.Id==MoveId.Soak&&ability==283;
    public static ushort HealAmount(ushort maximum)=>checked((ushort)(maximum/Data.HealDivisor));
}
public sealed record TargetAbilityBlock(int Actor,int Target,ushort Ability,ushort HpBefore,ushort HpAfter,bool Absorbed);
public sealed partial class BattleState
{
    private TargetAbilityBlock? ResolveTargetAbility(int actor,int target,MoveData data)
    {
        if(actor==target)return null;
        var p=_participants[target];if(!SourceTargetAbilityRules.Blocks(data,p.Pokemon.AbilityId))return null;
        ushort before=p.Hp;bool absorbed=SourceTargetAbilityRules.Absorbs(data,p.Pokemon.AbilityId);
        if(absorbed)p.Hp=checked((ushort)Math.Min(p.Pokemon.CalculateStats().Hp,p.Hp+SourceTargetAbilityRules.HealAmount(p.Pokemon.CalculateStats().Hp)));
        return new(actor,target,p.Pokemon.AbilityId,before,p.Hp,absorbed);
    }
}

using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public sealed record DamageSurvival067(uint Requested,uint Adjusted,ushort Sample,byte Roll,bool Sturdy,Sfc32State Before,Sfc32State After,bool Endured=false,bool MovePreventedKo=false);

/// <summary>Reviewed ordinary damage boundaries. Native affection state, other
/// survival items, Substitute and ability suppression are separate incomplete contracts.</summary>
public static class SourceDamagePhaseRules067
{
    private sealed record Profile(int Schema,int Generation,int SpreadGeneration,int SturdyGeneration,uint SpreadModifierQ12,uint Scale,uint HalfDownOffset,ushort SturdyAbility);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceDamagePhaseRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.damage-phases-067.json")!;
        var data=JsonSerializer.Deserialize<Profile>(stream)!;
        if(data.Schema!=1||data.Generation!=9||data.SpreadGeneration<4||data.SturdyGeneration<5||data.Scale!=4096||data.SpreadModifierQ12!=3072||data.HalfDownOffset!=2047)throw new InvalidDataException("Unreviewed source damage phases.");return data;
    }
    public static uint ApplyTargetModifier(uint damage,int targets)
        =>targets>1?checked((uint)(((ulong)damage*Data.SpreadModifierQ12+Data.HalfDownOffset)/Data.Scale)):damage;
    public static DamageSurvival067? AdjustLethal(uint damage,ushort hp,ushort maxHp,ushort ability,ref Sfc32Random random,bool endured=false,bool movePreventsKo=false)
    {
        if(hp>damage)return null;
        var before=random.Capture();ushort sample=random.Next16();
        bool byMove=!endured&&movePreventsKo;
        bool sturdy=!endured&&!byMove&&hp==maxHp&&ability==Data.SturdyAbility;
        return new(damage,endured||byMove||sturdy?(uint)(hp-1):damage,sample,(byte)(sample%100),sturdy,before,random.Capture(),endured,byMove);
    }
}

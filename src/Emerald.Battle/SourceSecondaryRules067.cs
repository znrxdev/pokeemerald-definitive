using System.Text.Json;
using Emerald.Core;
namespace Emerald.Battle;

/// <summary>Explicit source phases for modeled additional effects. No generic ability callback dispatch.</summary>
public static class SourceSecondaryRules067
{
    private sealed record Profile(int Schema,Dictionary<string,ushort> Abilities,ushort CovertCloak,Dictionary<string,ushort[]>? StatusImmunities=null,ushort[]? AllStatusImmunities=null);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceSecondaryRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.secondary-rules-067.json")??throw new InvalidDataException("Secondary rules missing.");
        var data=JsonSerializer.Deserialize<Profile>(stream)??throw new InvalidDataException("Empty secondary rules.");
        if(data.Schema!=1)throw new InvalidDataException("Unknown secondary profile.");return data;
    }
    public static int Chance(byte chance,ushort attackerAbility)=>attackerAbility==Data.Abilities["ABILITY_SERENE_GRACE"]?chance*2:chance;
    public static bool ShieldDust(ushort ability)=>ability==Data.Abilities["ABILITY_SHIELD_DUST"];
    public static bool InnerFocus(ushort ability)=>ability==Data.Abilities["ABILITY_INNER_FOCUS"];
    public static bool CovertCloak(ItemId? item)=>item is{} held&&(ushort)held==Data.CovertCloak;
    public static ushort Corrosion=>Data.Abilities["ABILITY_CORROSION"];
    public static bool BypassesPoisonType(ushort ability,PrimaryStatusCondition status)=>ability==Corrosion&&status is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison;
    public static bool StatusImmune(PrimaryStatusCondition status,ushort ability)
        =>Data.AllStatusImmunities?.Contains(ability)==true||Data.StatusImmunities?.GetValueOrDefault(status.ToString())?.Contains(ability)==true;
}

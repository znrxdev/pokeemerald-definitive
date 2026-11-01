using System.Text.Json;
namespace Emerald.Battle;

public static class BattleConfiguration067
{
    private sealed record Document(int Schema,int Generation,int RegionalDexCount,int[] BadgeLevels,Dictionary<string,ushort> Abilities,int NormalCaptureChecks,int CriticalCaptureChecks,int PotionHp,Dictionary<string,string> SourceHashes,string SourcePlanSha256);
    private static readonly Document Data=Load();
    private static Document Load()
    {
        using var stream=typeof(BattleConfiguration067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.battle-context-067.json")??throw new InvalidDataException("Missing source battle context.");
        var value=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty source battle context.");
        if(value.Schema!=1||value.Generation!=9||value.RegionalDexCount<202||value.BadgeLevels.Length!=9||!value.BadgeLevels.SequenceEqual(value.BadgeLevels.Order())||value.NormalCaptureChecks!=4||value.CriticalCaptureChecks!=1||value.PotionHp!=20||value.SourcePlanSha256.Length!=64||value.SourceHashes.Any(h=>h.Value.Length!=64))
            throw new InvalidDataException("Unreviewed source battle context.");
        return value;
    }
    public static int RegionalDexCount=>Data.RegionalDexCount;
    public static IReadOnlyList<int> BadgeLevels=>Data.BadgeLevels;
    public static byte NormalCaptureChecks=>(byte)Data.NormalCaptureChecks;
    public static byte CriticalCaptureChecks=>(byte)Data.CriticalCaptureChecks;
    public static ushort PotionHp=>(ushort)Data.PotionHp;
    public static ushort Ability(string name)=>Data.Abilities[name];
}

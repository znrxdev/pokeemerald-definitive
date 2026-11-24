using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;
public static class BattleSourceRules
{
    private sealed record Document(int[][] TieOrders,int Schema,int Generation,int CriticalNumerator,int CriticalDenominator,string[] TypeNames,int[][] TypeQuarterRows,Dictionary<string,int> MovePriorities,Dictionary<string,string> MoveTargets,Dictionary<string,string> SourceHashes,string SourcePlanSha256);
    private static readonly Document Data=Load();
    private static readonly IReadOnlyDictionary<PokemonType,int> TypeIndex=Data.TypeNames.Select((name,index)=>(Type:SourcePokemonData.ParseType(name),index)).ToDictionary(p=>p.Type,p=>p.index);
    public static int Generation=>Data.Generation;
    public static string SourcePlanSha256=>Data.SourcePlanSha256;
    public static IReadOnlyDictionary<string,string> SourceHashes=>Data.SourceHashes;
    private static Document Load()
    {
        using var stream=typeof(BattleSourceRules).Assembly.GetManifestResourceStream("Emerald.Battle.Data.battle-rules-065.json")??throw new InvalidDataException("Original battle rules missing.");
        var doc=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty original battle rules.");
        if(doc.Schema!=1||doc.Generation!=9||doc.CriticalNumerator!=3||doc.CriticalDenominator!=2||doc.TypeNames.Length!=21||doc.TypeQuarterRows.Length!=21||doc.TypeQuarterRows.Any(r=>r.Length!=21||r.Any(v=>v is not(0 or 2 or 4 or 8)))||doc.TieOrders.Length!=24||doc.TieOrders.Any(r=>r.Length!=4||!r.Order().SequenceEqual(new[]{0,1,2,3}))||doc.SourcePlanSha256.Length!=64||doc.SourceHashes.Any(r=>r.Value.Length!=64))throw new InvalidDataException("Unreviewed source battle configuration/table.");
        return doc;
    }
    public static bool PlayerFirstOnTie(int index)
    {if(index is <0 or >=24)throw new ArgumentOutOfRangeException(nameof(index));return Data.TieOrders[index][0]<Data.TieOrders[index][1];}
    public static int TieRank(int index,int battler)=>Data.TieOrders[index][battler];
    public static sbyte Priority(MoveId move)=>Data.MovePriorities.TryGetValue(((ushort)move).ToString(System.Globalization.CultureInfo.InvariantCulture),out var value)?checked((sbyte)value):SourceMoveSupplement107.Find(move) is { } row?checked((sbyte)row.Priority):throw new NotSupportedException("Move priority not source-validated: "+move);
    public static string Target(MoveId move)=>Data.MoveTargets.GetValueOrDefault(((ushort)move).ToString(System.Globalization.CultureInfo.InvariantCulture))??SourceMoveSupplement107.Find(move)?.Target??throw new NotSupportedException("Move target not source-validated: "+move);
    public static double BaseTypeFactor(PokemonType attack,PokemonType defense)=>Data.TypeQuarterRows[TypeIndex[attack]][TypeIndex[defense]]/4.0;
    public static uint ApplyConfiguredCritical(uint damage,bool critical)=>critical?checked((uint)((ulong)damage*(uint)Data.CriticalNumerator/(uint)Data.CriticalDenominator)):damage;
}

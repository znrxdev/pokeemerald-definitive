using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Emerald.Core;

/// <summary>Mandatory verified supplement for the explicit executable species set. The complete
/// Pokédex remains metadata-only; no forms or learnsets are enabled by this supplement.</summary>
public static class SourceSpeciesFacts
{
 public const string ResourceName="Emerald.Core.Data.species-facts-065.json";
 public static IReadOnlyDictionary<SpeciesId,SpeciesData> Entries {get;}=Load();
 private static IReadOnlyDictionary<SpeciesId,SpeciesData> Load()
 {
  using var stream=typeof(SourceSpeciesFacts).Assembly.GetManifestResourceStream(ResourceName)
   ??throw new InvalidDataException("Missing mandatory source species facts.");
  using var reader=new StreamReader(stream);return Parse(reader.ReadToEnd());
 }
 public static IReadOnlyDictionary<SpeciesId,SpeciesData> Parse(string json)
 {
  var document=JsonSerializer.Deserialize<Document>(json)??throw new InvalidDataException("Empty species facts.");
  if(document.Schema!=1||!Hash(document.SourcePlanSha256)||document.Species is null||document.SourceHashes is null)
   throw new InvalidDataException("Invalid source facts provenance/schema.");
  var entries=new Dictionary<SpeciesId,SpeciesData>();
  foreach(var row in document.Species)
  {
   var id=(SpeciesId)row.Id;
   if(!Enum.IsDefined(id)||row.Identifier!=id.ToString().ToUpperInvariant()||row.Symbol!="SPECIES_"+row.Identifier
    ||string.IsNullOrWhiteSpace(row.Name)||row.Types is null||row.Types.Length is <1 or >2
    ||row.AbilityIds is null||row.AbilityIds.Length!=3||row.CatchRate==0||row.ExperienceYield==0||row.PerfectIVCount>6
    ||!Hash(row.SourceSha256)||!document.SourceHashes.TryGetValue(row.SourcePath,out var hash)
    ||!hash.Equals(row.SourceSha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid source species identity/fields: "+row.Identifier);
   var types=row.Types.Select(SourcePokemonData.ParseType).Distinct().ToArray();
   var stats=row.BaseStats;
   if(stats.Hp==0||stats.Attack==0||stats.Defense==0||stats.Speed==0||stats.SpecialAttack==0||stats.SpecialDefense==0)
    throw new InvalidDataException("Zero base stat: "+row.Identifier);
   var data=new SpeciesData(id,row.Name,new(stats.Hp,stats.Attack,stats.Defense,stats.Speed,stats.SpecialAttack,stats.SpecialDefense),types[0],row.CatchRate,row.ExperienceYield,SourcePokemonData.ParseGrowth(row.GrowthRate),Array.AsReadOnly(row.AbilityIds.Select(a=>(int)a).ToArray()))
   {Types=Array.AsReadOnly(types),Identifier=row.Identifier,GenderRatio=row.GenderRatio,Friendship=row.Friendship,PerfectIVCount=row.PerfectIVCount,
    Source=$"{row.SourcePath} sha256:{row.SourceSha256}; Forge plan:{document.SourcePlanSha256}"};
   if(!entries.TryAdd(id,data))throw new InvalidDataException("Duplicate source species: "+row.Identifier);
  }
  if(Enum.GetValues<SpeciesId>().Any(id=>!entries.ContainsKey(id)&&!SourceEvolutionRules105.TryGetMetadata((ushort)id,out _)))
   throw new InvalidDataException("Incomplete executable source species set.");
  return new ReadOnlyDictionary<SpeciesId,SpeciesData>(entries);
 }
 private static bool Hash(string value)=>value is not null&&Regex.IsMatch(value,@"\A[0-9a-fA-F]{64}\z");
 private sealed class Document
 {
  public required int Schema {get;init;}
  public required string SourcePlanSha256 {get;init;}
  public required Dictionary<string,string> SourceHashes {get;init;}
  public required Row[] Species {get;init;}
 }
 private sealed class Row
 {
  public required ushort Id {get;init;}
  public required string Identifier {get;init;}
  public required string Symbol {get;init;}
  public required string Name {get;init;}
  public required Stats BaseStats {get;init;}
  public required string[] Types {get;init;}
  public required byte CatchRate {get;init;}
  public required ushort ExperienceYield {get;init;}
  public required string GrowthRate {get;init;}
  public required ushort[] AbilityIds {get;init;}
  public required byte GenderRatio {get;init;}
  public required byte Friendship {get;init;}
  public required byte PerfectIVCount {get;init;}
  public required string SourcePath {get;init;}
  public required string SourceSha256 {get;init;}
 }
 private sealed class Stats
 {
  public required byte Hp {get;init;}
  public required byte Attack {get;init;}
  public required byte Defense {get;init;}
  public required byte Speed {get;init;}
  public required byte SpecialAttack {get;init;}
  public required byte SpecialDefense {get;init;}
 }
}

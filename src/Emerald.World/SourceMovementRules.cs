using System.Text.Json;
namespace Emerald.World;
public static class SourceMovementRules
{
 private sealed record Document(int Schema,int NormalJumpTicks,int NormalJumpTiles,int[] NormalJumpOffsetsY,Dictionary<string,string> SourceHashes,string SourcePlanSha256);
 private static readonly Document Data=Load();
 private static Document Load()
 {
  using var stream=typeof(SourceMovementRules).Assembly.GetManifestResourceStream("Emerald.World.Data.movement-rules-065.json")??throw new InvalidDataException("Missing original movement rules.");
  var data=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty movement rules.");
  if(data.Schema!=1||data.NormalJumpTicks!=16||data.NormalJumpTiles!=1||data.NormalJumpOffsetsY.Length!=16||data.NormalJumpOffsetsY.Any(v=>v is >0 or <-16)||data.NormalJumpOffsetsY[^1]!=0||data.SourcePlanSha256.Length!=64||data.SourceHashes.Count!=2||data.SourceHashes.Any(h=>h.Value.Length!=64))throw new InvalidDataException("Unreviewed jump source rules.");
  return data;
 }
 public static int NormalJumpTicks=>Data.NormalJumpTicks;
 public static int NormalJumpOffsetY(int elapsed)=>elapsed is >=1 and <=16?Data.NormalJumpOffsetsY[elapsed-1]:throw new ArgumentOutOfRangeException(nameof(elapsed));
}

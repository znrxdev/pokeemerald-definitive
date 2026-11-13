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
 // event_object_movement.c10855 high arc; FAR32ticks maps timer>>1 and forces y2=0 on finish.
 private static readonly int[] FarHigh=[-4,-6,-8,-10,-11,-12,-12,-12,-11,-10,-9,-8,-6,-4,0,0];
 public static int FarJumpOffsetY(int elapsed)=>elapsed is >=1 and <=32?elapsed==32?0:FarHigh[(elapsed-1)/2]:throw new ArgumentOutOfRangeException(nameof(elapsed));
 // DoJumpSpecialSpriteMovement steps on even source timer values. The
 // ordinary-distance jump covers one tile in 32 updates.
 public static int SpecialJumpPixels(int elapsed)
 {
  if(elapsed is <0 or >32)throw new ArgumentOutOfRangeException(nameof(elapsed));
  return (elapsed+1)/2;
 }
 // DoJumpSpriteMovement: distance IN_PLACE consumes16ticks, high arc with no
 // horizontal Step1. Reuse the exact high table already required by FAR.
 public static int InPlaceJumpOffsetY008(int elapsed)=>elapsed is >=1 and <=16?FarHigh[elapsed-1]:throw new ArgumentOutOfRangeException(nameof(elapsed));
 public static int NormalJumpTicks=>Data.NormalJumpTicks;
 public static int NormalJumpOffsetY(int elapsed)=>elapsed is >=1 and <=16?Data.NormalJumpOffsetsY[elapsed-1]:throw new ArgumentOutOfRangeException(nameof(elapsed));
}

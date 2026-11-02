using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class SemanticTrainerSeedTests
{
 [Theory][InlineData(0)][InlineData(1)][InlineData(2)][InlineData(3)][InlineData(4)][InlineData(5)]
 public void SemanticBytesCrcPidAndOwnedDrawsMatchIndependentPythonVectors(int index)
 {
  using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus","semantic-trainers-v1.json")));
  var v=doc.RootElement.GetProperty("Vectors")[index];string symbol=v.GetProperty("Symbol").GetString()!;
  Assert.Equal(v.GetProperty("Hex").GetString(),Convert.ToHexString(TrainerSeedContractV1.SerializeProfile(symbol)).ToLowerInvariant());
  var r=new Sfc32Random(1);var (party,t)=TrainerSeedContractV1.Generate(symbol,v.GetProperty("PlayerOtid").GetUInt32(),ref r);
  Assert.Equal(v.GetProperty("Crc32").GetUInt32(),t.ProfileCrc32);Assert.Equal(v.GetProperty("Seed").GetUInt32(),t.LocalSeed);
  Assert.Equal(v.GetProperty("Sha256").GetString(),t.ProfileSha256);Assert.Equal("eed-trainer-semantic-v1",t.Contract);
  Assert.Equal(v.GetProperty("Personality").EnumerateArray().Select(x=>x.GetUInt32()),party.Party.Slots.Where(x=>x is not null).Select(x=>x!.Personality));
  Assert.Equal(v.GetProperty("EnemyOtids").EnumerateArray().Select(x=>x.GetUInt32()),t.EnemyOtidDraws);
  Assert.Equal(v.GetProperty("WorldAfter").Deserialize<Sfc32State>(),r.Capture());Assert.Equal(v.GetProperty("LocalAfter").Deserialize<Sfc32State>(),party.LocalAfter);
  Assert.Equal(v.GetProperty("NextWorld").GetUInt32(),r.Next32());
 }
 [Fact]public void WrongProfileOrStreamRejectsWithoutRngMutationAndPlayerIdChangesOnlyLocalSeed()
 {
  var r=new Sfc32Random(1);var before=r.Capture();Assert.Throws<NotSupportedException>(()=>TrainerSeedContractV1.Generate("TRAINER_NOT_IMPORTED",1,ref r));Assert.Equal(before,r.Capture());
  r=new(1,7);before=r.Capture();Assert.Throws<ArgumentException>(()=>TrainerSeedContractV1.Generate("TRAINER_RICK",1,ref r));Assert.Equal(before,r.Capture());
  r=new(1);var a=TrainerSeedContractV1.Generate("TRAINER_RICK",0,ref r);r=new(1);var b=TrainerSeedContractV1.Generate("TRAINER_RICK",1,ref r);
  Assert.Equal(a.Trace.ProfileCrc32,b.Trace.ProfileCrc32);Assert.Equal(a.Trace.LocalSeed^1,b.Trace.LocalSeed);Assert.Equal(a.Trace.WorldAfter,b.Trace.WorldAfter);
 }
}

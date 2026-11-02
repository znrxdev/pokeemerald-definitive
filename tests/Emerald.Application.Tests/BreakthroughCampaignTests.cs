using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using System.Text.Json;
using Xunit;
namespace Emerald.Application.Tests;
public sealed class BreakthroughCampaignTests
{
 private static string Corpus(string name)=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus",name));
 private static string Fresh(){string p=Path.Combine(Path.GetTempPath(),"Breakthrough001",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(p);return p;}
 private static TraversalSession Create(int x=25,int y=16,bool identity=true)
 {
  var state=TrainerDevelopmentStart.Read(Corpus("win.json")).CreateState();if(identity){state.BeginNewGamePlayerIdentity(1);state.CompleteNewGamePlayerIdentity();}
  var map=JsonSerializer.Deserialize<ImportedMap>(Corpus("route102.json"))!;
  var events=new EventContentCatalog(JsonSerializer.Deserialize<SourceEventBundle>(Corpus("breakthrough-trainers.json"),EventContentCatalog.JsonOptions)!,trainerBattlesEnabled:true);
  return new(new([ImportedWorldAdapter.Adapt(map)]),"MAP_ROUTE102",(ushort)x,(ushort)y,Facing.Up,eventContent:events,gameState:state,trainers:TrainerCampaignConfiguration098.SemanticV1());
 }
 private static void Confirm(TraversalSession s){var d=s.Events!.Snapshot.Dialogue!;Assert.True(s.Events.Confirm(d.ExecutionId,d.Revision).Accepted);}
 [Theory][InlineData(25,16,"TRAINER_RICK",64)][InlineData(19,5,"TRAINER_ALLEN",48)][InlineData(8,8,"TRAINER_TIANA",64)]
 public void OriginalNpcSemanticTeamVictoryAndV2ReloadNeverDuplicateReward(int x,int y,string symbol,uint money)
 {
  var s=Create(x,y);Assert.True(s.Interact().Accepted);Assert.Equal(symbol,s.Events!.TrainerBattles!.Request!.TrainerSymbol);
  Assert.Equal(TrainerSeedContractV1.Contract,s.Events.TrainerBattles.GenerationTrace!.Contract);while(s.Events.TrainerBattles.Phase==TrainerCampaignPhase098.Intro)Confirm(s);
  int turns=0;while(s.Events.TrainerBattles.Phase==TrainerCampaignPhase098.Active&&turns++<10)Assert.NotNull(s.Events.SubmitTrainerMove098(s.Events.Snapshot.ExecutionId!,MoveId.QuickAttack));
  Assert.Equal(TrainerCampaignPhase098.DefeatText,s.Events.TrainerBattles.Phase);Confirm(s);while(s.Events.Snapshot.Dialogue is not null)Confirm(s);
  Assert.False(s.Events.IsActive);Assert.Equal(money,s.GameState.Wallet.Money);var before=s.GameState.RandomState;
  var store=new GameSaveStore(Fresh());Assert.True(store.Save("v2.json",s).Success);var loaded=store.Load("v2.json",Create(x,y));Assert.True(loaded.Success,loaded.Reason);s=loaded.Candidate!;
  Assert.Equal(3863703230u,s.GameState.PlayerIdentity!.OriginalTrainerId);Assert.True(s.Interact().Accepted);Assert.Null(s.Events!.TrainerBattles!.ActiveSession);
  while(s.Events.Snapshot.Dialogue is not null)Confirm(s);Assert.Equal(money,s.GameState.Wallet.Money);Assert.Equal(before,s.GameState.RandomState);
 }
 [Fact]public void MissingLegacyIdentityRejectsWithoutPartialCreationAndCancelRestoresCreationDraws()
 {
  var s=Create(identity:false);var before=s.GameState.RandomState;Assert.False(s.Interact().Accepted);Assert.Equal(before,s.GameState.RandomState);Assert.Null(s.Events!.TrainerBattles!.ActiveSession);
  s=Create();before=s.GameState.RandomState;Assert.True(s.Interact().Accepted);Assert.NotEqual(before,s.GameState.RandomState);
  string owner=s.Events!.Snapshot.ExecutionId!;s.Events.TrainerBattles!.Cancel(owner);Assert.Equal(before,s.GameState.RandomState);Assert.Equal(3863703230u,s.GameState.PlayerIdentity!.OriginalTrainerId);
 }
 [Fact]public void AutocloseLowersAcknowledgementCloseReleaseWithoutInventingAnotherLock()
 {
  var ops=new List<EventOperation>();var unsupported=new List<string>();SourceMessageLowering.Lower("Text, MSGBOX_AUTOCLOSE",ops,unsupported);
  Assert.Empty(unsupported);Assert.Equal(new[]{EventOpCode.Message,EventOpCode.CloseMessage,EventOpCode.ReleaseAll},ops.Select(o=>o.Code));
 }
 [Fact]public void SharedTrainerDialogueComesFromItsActualFileAndRetainsProvenance()
 {
  string root=Fresh();Directory.CreateDirectory(Path.Combine(root,"data/maps/LittlerootTown"));File.WriteAllText(Path.Combine(root,"data/maps/LittlerootTown/scripts.inc"),"unused:\n");
  Directory.CreateDirectory(Path.Combine(root,"data/text"));File.WriteAllText(Path.Combine(root,"data/text/trainers.inc"),"Trainer_Intro:\n\t.string \"Real shared trainer text!$\"\n");
  var entry=SourceDialogueImporter.Import("Trainer_Intro",root);Assert.Equal("data/text/trainers.inc",entry.SourcePath);Assert.Equal("Real shared trainer text!",entry.DisplayText);Assert.Equal(64,entry.SourceSha256.Length);
 }
 [Fact]public void ReusedIndexedFrameConversionKeepsPaletteColorsAndRejectsMissingPixels()
 {
  var image=new IndexedImage(2,2,new byte[]{0,1,2,3});ushort[] palette=[0,0x001f,0x03e0,0x7c00];
  Assert.Equal(new byte[]{255,0,0,255,0,0,255,255},PngCodec.FrameRgba(image,palette,1,0,1,2));
  Assert.Equal(new byte[]{0,0,0,0},PngCodec.FrameRgba(image,palette,0,0,1,1));
  Assert.Throws<InvalidDataException>(()=>PngCodec.FrameRgba(image,palette,1,0,2,1));
  Assert.Throws<InvalidDataException>(()=>PngCodec.FrameRgba(image,new ushort[]{0},1,0,1,1));
 }
}

using System.Text.Json;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceTrainerIntroduction002Tests
{
    [Theory]
    [InlineData("TRAINER_RICK","BUG CATCHER RICK","trainer-rick")]
    [InlineData("TRAINER_CALVIN_1","YOUNGSTER CALVIN","trainer-allen")]
    [InlineData("TRAINER_ALLEN","YOUNGSTER ALLEN","trainer-allen")]
    [InlineData("TRAINER_TIANA","LASS TIANA","trainer-tiana")]
    [InlineData("TRAINER_MAY_ROUTE_103_TREECKO","\uE053\uE054 TRAINER MAY","player-may-front")]
    [InlineData("TRAINER_BRENDAN_ROUTE_103_TORCHIC","\uE053\uE054 TRAINER BRENDAN","player-brendan-front")]
    public void SourceIdentityUsesTheActualNameClassAndExistingPicture(string symbol,string display,string sprite)
    {
        var identity=SourceTrainerIntroduction.For(symbol)!;
        Assert.Equal(display,identity.DisplayName);
        Assert.Equal("You are challenged by "+display+"!",identity.Challenge);
        Assert.Equal(display+" sent out WURMPLE!",identity.SendOut("WURMPLE"));
        Assert.Equal("res://BattleAnimations003/"+sprite+".png",identity.FrontResource);
        Assert.Null(SourceTrainerIntroduction.For("TRAINER_NOT_IMPORTED"));
    }

    [Fact]
    public void IndependentSpriteCallbacksIncludeFastConfirmationAndAllSixSlots()
    {
        using var document=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,
            "Corpus","trainer-summary-source-vectors002.json")));
        foreach(var source in document.RootElement.GetProperty("Cases").EnumerateArray())
        {
            bool player=source.GetProperty("Player").GetBoolean();
            int[] icons=source.GetProperty("Icons").EnumerateArray().Select(value=>value.GetInt32()).ToArray();
            foreach(var sample in source.GetProperty("Samples").EnumerateArray())
            {
                int tick=sample.GetProperty("Tick").GetInt32();
                int? exit=sample.GetProperty("ExitTick").ValueKind==JsonValueKind.Null?null:
                    sample.GetProperty("ExitTick").GetInt32();
                var expected=JsonSerializer.Deserialize<PartySummaryFrame>(sample.GetRawText())!;
                var actual=SourcePartySummary.At(new(player,tick,exit,icons));
                Assert.Equal(expected.BarX,actual.BarX);
                Assert.Equal(expected.BarY,actual.BarY);
                Assert.Equal(expected.Blend,actual.Blend);
                Assert.Equal(expected.Exiting,actual.Exiting);
                Assert.Equal(expected.Balls,actual.Balls);
            }
        }
        Assert.Equal((318,-62),SourcePartySummary.TrainerCenters(0));
        Assert.Equal((82,174),SourcePartySummary.TrainerCenters(118));
        Assert.Equal((80,176),SourcePartySummary.TrainerCenters(119));
    }

    [Fact]
    public void TeamOrderCompactsEmptySlotsAndPreservesFaintedAndStatusWithNoMutation()
    {
        var party=new PartyState();
        foreach(var slot in new[] {0,2,5})
            party.SetSlot(slot,PartyPokemon.Create((uint)(100+slot),
                new PersistentPokemon(SpeciesId.Treecko,5,135,
                    NatureId.Hardy,new(10,10,10,10,10,10),default,0),[new(1,10,10)],
                slot==2?new(PrimaryStatusCondition.Poison):default,currentHp:slot==5?(ushort)0:null));
        string before=JsonSerializer.Serialize(party.Snapshot());
        Assert.Equal(new[]{0,2,3,1,1,1},SourcePartySummary.Icons(party,true));
        Assert.Equal(new[]{1,1,1,3,2,0},SourcePartySummary.Icons(party,false));
        Assert.Equal(before,JsonSerializer.Serialize(party.Snapshot()));
    }

    [Fact]
    public void ALongDialogueWaitKeepsTheSettledTrayAndNeverReplaysArrivalSounds()
    {
        foreach(bool player in new[]{true,false})
        {
            int[] icons=[0,2,3,1,1,1];
            var settled=SourcePartySummary.At(new(player,90,null,icons));
            var waiting=SourcePartySummary.At(new(player,60000,null,icons));
            Assert.Equal(settled.BarX,waiting.BarX);
            Assert.Equal(settled.Balls,waiting.Balls);
            Assert.All(waiting.Balls,ball=>Assert.Null(ball.Sound));
        }
    }

    [Fact]
    public void SummaryKeepsMovingWhileChallengeWaitsAndCancellationRetiresItsLifetime()
    {
        var raw=new CampaignBattleSnapshot("intro",1,"Actions",0,true,0,0,"",SpeciesId.Treecko,SpeciesId.Wurmple,
            5,4,20,20,18,18,[],null,new(1,2,3,4,1))
            {TrainerSummary=new(new[]{0,1,1,1,1,1},new[]{1,1,1,1,0,0})};
        string original=JsonSerializer.Serialize(raw);
        var playback=new BattleVisualPlayback();
        playback.Observe(raw,true,"TRAINER_RICK",0);
        while(!playback.WaitingForConfirmation) playback.Advance();
        Assert.Equal("TrainerChallenge",playback.Sample.Event!.MessageTag);
        var summary=playback.Sample.PartySummary!;
        playback.AdvanceSceneClock(70);
        playback.Advance();
        Assert.True(playback.WaitingForConfirmation);
        Assert.True(playback.Sample.PartySummary![0].Tick>summary[0].Tick);
        Assert.All(playback.Sample.PartySummary,view=>Assert.Null(view.ExitTick));
        Assert.True(playback.ConfirmMessage());
        Assert.Equal(0,playback.Sample.PartySummary!.Single(row=>!row.Player).ExitTick);
        Assert.Null(playback.Sample.PartySummary!.Single(row=>row.Player).ExitTick);
        playback.CompleteForTest();
        Assert.Null(playback.Sample.PartySummary);
        playback.Cancel();
        Assert.Null(playback.Sample.PartySummary);
        Assert.Equal(original,JsonSerializer.Serialize(raw));
    }
}

using Emerald.Core;
using Emerald.Battle;
using Emerald.World;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class Route103LossAcceptance001Tests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Theory]
    [InlineData(PlayerAvatar.Brendan,0,false)][InlineData(PlayerAvatar.Brendan,1,false)][InlineData(PlayerAvatar.Brendan,2,false)]
    [InlineData(PlayerAvatar.May,0,false)][InlineData(PlayerAvatar.May,1,false)][InlineData(PlayerAvatar.May,2,false)]
    [InlineData(PlayerAvatar.May,1,true)]
    [InlineData(PlayerAvatar.Brendan,0,true)]
    public void LegalRivalLossRecoversAtTheLastSourceHealLocationAndNeverCommitsVictory(PlayerAvatar avatar,int starter,bool visitCenter)
    {
        var s=visitCenter?OpeningAcceptance001Tests.New(avatar):LegalNewGameTests.New(avatar);
        var plan=new CampaignRoute103AcceptanceReplay002(avatar,starter);var menu=new TrainerBattleMenu098(s.Events!);
        bool lost=false, visitedCenter=false;uint? initialPid=null;uint beforeLoss=0;
        string? beforeLossFile=null;
        const string center = "MAP_OLDALE_TOWN_POKEMON_CENTER_1F";
        const string healLocation = "HEAL_LOCATION_OLDALE_TOWN";
        for(int tick=0;tick<160000;tick++)
        {
            var e = s.Events!;
            StoryReplayDecision d;
            if (visitCenter && !lost && s.Snapshot.Map == center)
            {
                visitedCenter |= s.Respawn == healLocation;
                d = s.SaveBlockedReason is null ? OpeningAcceptanceReplay001.ToWarp(s, "MAP_OLDALE_TOWN") : new();
            }
            else if (visitCenter && !visitedCenter && s.Snapshot.Map == "MAP_OLDALE_TOWN" &&
                s.SaveBlockedReason is null)
                d = OpeningAcceptanceReplay001.ToWarp(s, center);
            else d = plan.Decide(s, menu.Snapshot);
            if(d.SourceAnswer is{} answer&&e.Choice is{} choice)e.SelectChoice(choice.ExecutionId,choice.Revision,answer);
            else if(d.CancelNickname&&e.Nickname is{} n)e.SubmitNickname(n.ExecutionId,null);
            else if(d.BattleCommand is{} command)
            {
                if(menu.Snapshot is{} rival)
                {
                    beforeLoss=beforeLoss==0?s.GameState.Wallet.Money:beforeLoss;
                    if(rival.Phase=="Moves")
                    {
                        int status=Enumerable.Range(0,rival.Moves.Count).First(i=>MoveCatalog.Get(rival.Moves[i].Id).Category==MoveCategory.Status&&rival.Moves[i].Pp>0);
                        command=BattleMenuGrid001.Toward(rival.MoveSelection,status);
                    }
                    Assert.True(menu.Handle(rival.ExecutionId,rival.Revision,command));
                    lost|=e.TrainerBattles!.Phase==TrainerCampaignPhase098.Lost;
                }
                else if(s.WildMenu?.Snapshot is{} wild)Assert.True(s.SubmitWildCommand(wild.ExecutionId,wild.Revision,command));
                else if(e.StarterBattle?.Snapshot is{} first)e.SubmitStarterCommand(first.ExecutionId,first.Revision,command);
            }
            else if(d.Confirm&&e.Clock.Snapshot is not null)e.Clock.Confirm();
            else if(d.Confirm||d.Interact)
            {
                if(beforeLossFile is null&&visitCenter&&avatar==PlayerAvatar.Brendan&&starter==0&&
                    d.Interact&&s.Snapshot.Map=="MAP_ROUTE103"&&s.Snapshot.X==10&&s.Snapshot.Y==4)
                {
                    string proofFolder=Path.Combine(Path.GetTempPath(),"Route103Loss001",Guid.NewGuid().ToString("N"));
                    Assert.True(new GameSaveStore(proofFolder).Save("before-loss.json",s).Success);
                    beforeLossFile=Path.Combine(proofFolder,"before-loss.json");
                }
                EventProductCommands.Activate(s);
            }
            s.Tick(d.Direction);if(s.Party.Active is{} mon){initialPid??=mon.Personality;Assert.Equal(initialPid,mon.Personality);}
            Assert.Null(s.WildFailure);
            if(lost&&s.Whiteout is{Phase:"Completed"}&&s.SaveBlockedReason is null)break;
        }
        Assert.True(lost);Assert.Equal("Completed",s.Whiteout?.Phase);Assert.Null(s.SaveBlockedReason);
        Assert.Equal(visitCenter, visitedCenter);
        Assert.Equal(visitCenter ? center :
            "MAP_LITTLEROOT_TOWN_" + (avatar == PlayerAvatar.Brendan ? "BRENDANS" : "MAYS") + "_HOUSE_1F", s.Snapshot.Map);
        if (visitCenter)
        {
            Assert.Equal(healLocation, s.Respawn);
            Assert.Contains(s.Events!.Sounds!.Requests, cue => cue.Identity == "SE_BALL");
            Assert.Equal("MUS_HEAL", s.Events.Fanfare!.Snapshot?.Identity);
        }
        Assert.DoesNotContain("FLAG_DEFEATED_RIVAL_ROUTE103",s.WorldSnapshot.Flags);Assert.Equal(3,s.WorldSnapshot.Vars["VAR_BIRCH_LAB_STATE"]);Assert.Equal(0,s.WorldSnapshot.Vars.GetValueOrDefault("VAR_OLDALE_RIVAL_STATE"));
        Assert.True(s.GameState.Wallet.Money<beforeLoss);Assert.Equal(s.Party.Active!.MaxHp,s.Party.Active.CurrentHp);Assert.All(s.Party.Active.Moves,m=>Assert.Equal(m.MaxPp,m.CurrentPp));
        Assert.Equal(s.GameState.PlayerIdentity!.OriginalTrainerId,s.Party.Active.OriginalTrainerId);
        string folder=Path.Combine(Path.GetTempPath(),"Route103Loss001",Guid.NewGuid().ToString("N"));
        var store=new GameSaveStore(folder);Assert.True(store.Save("loss.json",s).Success);var load=store.Load("loss.json",s);Assert.True(load.Success,load.Reason);
        Assert.Equal(JsonSerializer.Serialize(s.CaptureGameSave()),JsonSerializer.Serialize(load.Candidate!.CaptureGameSave()));
        if (visitCenter)
        {
            // Resume the same controller after a real loss without jumping to the rival.
            for (int tick=0; tick<1200 && s.Snapshot.Map!= "MAP_OLDALE_TOWN"; tick++)
                s.Tick(plan.Decide(s,menu.Snapshot).Direction);
            Assert.Equal("MAP_OLDALE_TOWN",s.Snapshot.Map);
            Assert.False(plan.Complete(s));
            Assert.Equal(s.Party.Active.Personality,load.Candidate!.Party.Active!.Personality);
        }
        if(visitCenter&&avatar==PlayerAvatar.Brendan&&starter==0)
        {
            output.WriteLine("RIVAL_RETRY_PRIVATE_SAVE="+Path.Combine(folder,"loss.json"));
            Assert.NotNull(beforeLossFile);
            output.WriteLine("RIVAL_BEFORE_LOSS_PRIVATE_SAVE="+beforeLossFile);
            string lostExecution=s.Events!.TrainerBattles!.Request!.ExecutionId;
            uint afterLoss=s.GameState.Wallet.Money;
            var additionalLosses=new Dictionary<string,uint>();
            var retry=new CampaignRoute103AcceptanceReplay002(avatar,starter,resumeHealed:true);
            for(int tick=0;tick<40000&&!retry.Complete(s);tick++)
            {
                var events=s.Events!;
                var decision=retry.Decide(s,menu.Snapshot);
                if(decision.SourceAnswer is {} answer&&events.Choice is {} choice)
                    events.SelectChoice(choice.ExecutionId,choice.Revision,answer);
                else if(decision.BattleCommand is {} command)
                {
                    if(s.WildMenu?.Snapshot is {} wild) Assert.True(s.SubmitWildCommand(wild.ExecutionId,wild.Revision,command));
                    else if(menu.Snapshot is {} rival) Assert.True(menu.Handle(rival.ExecutionId,rival.Revision,command));
                }
                else if(decision.Confirm||decision.Interact) EventProductCommands.Activate(s);
                s.Tick(decision.Direction);
                if(s.Whiteout is {} recovery&&recovery.Owner!=lostExecution)
                    additionalLosses.TryAdd(recovery.Owner,recovery.MoneyLost);
                Assert.Null(s.WildFailure);
            }
            Assert.True(retry.Complete(s));
            Assert.NotEqual(lostExecution,s.Events.TrainerBattles.Request!.ExecutionId);
            Assert.Equal("TRAINER_MAY_ROUTE_103_TREECKO",s.Events.TrainerBattles.Request.TrainerSymbol);
            Assert.Equal(afterLoss+300u-(uint)additionalLosses.Values.Sum(value=>(long)value),s.GameState.Wallet.Money);
            Assert.Equal(1,s.WorldSnapshot.Vars["VAR_OLDALE_RIVAL_STATE"]);
            Assert.Equal(initialPid,s.Party.Active!.Personality);
        }
    }
}

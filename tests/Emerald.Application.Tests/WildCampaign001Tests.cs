using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using System.Text.Json;
using Xunit;
namespace Emerald.Application.Tests;
public sealed class WildCampaign001Tests
{
    static Sfc32State State(JsonElement e)=>new(e[0].GetUInt32(),e[1].GetUInt32(),e[2].GetUInt32(),e[3].GetUInt32(),e[4].GetUInt32());
    static (uint,Sfc32State) Step(Sfc32State s){unchecked{uint v=s.A+s.B+s.Counter;return(v,new(s.B^(s.B>>9),s.C+(s.C<<3),((s.C<<21)|(s.C>>11))+v,s.Counter+s.Stream,s.Stream));}}
    [Fact]public void RetainsNinetySixIndependentEncounterPrefixesAndAddsOneSourceItemDraw()
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus/route101-oracle-067.json")));
        int checkedVectors=0,encounters=0;var leadRng=new Sfc32Random(1);var lead=CampaignBattleRules066.Create(SpeciesId.Mudkip,5,ref leadRng);
        foreach(var vector in doc.RootElement.GetProperty("vectors").EnumerateArray())
        {
            var state=new ApplicationGameState(new(),new Sfc32Random(vector.GetProperty("seed").GetUInt32()).Capture());var engine=new LandWildEncounter067(state);
            foreach(var expected in vector.GetProperty("steps").EnumerateArray())
            {
                var actual=engine.Step("MAP_ROUTE101",expected.GetProperty("behavior").GetInt32(),lead);Assert.Equal(expected.GetProperty("status").GetString(),actual.Status.ToString());Assert.Equal(State(expected.GetProperty("before")),actual.Before);
                var after=State(expected.GetProperty("after"));
                if(actual.Opponent is {} mon)
                {
                    var wild=expected.GetProperty("wild");Assert.Equal(wild.GetProperty("species").GetUInt16(),(ushort)mon.Pokemon.Species);Assert.Equal(wild.GetProperty("level").GetByte(),mon.Pokemon.Level);
                    Assert.Equal(wild.GetProperty("personality").GetUInt32(),mon.Personality);Assert.Equal((NatureId)(mon.Personality%25),mon.Pokemon.Nature);
                    var iv=wild.GetProperty("ivs").EnumerateArray().Select(x=>x.GetByte()).ToArray();var actualIv=mon.Pokemon.IVs;Assert.Equal(iv,new[]{actualIv.Hp,actualIv.Attack,actualIv.Defense,actualIv.Speed,actualIv.SpecialAttack,actualIv.SpecialDefense});
                    var (draw,next)=Step(after);Assert.Equal(next,actual.After);int roll=(int)((draw>>16)%100);ItemId? item=roll<45?null:mon.Pokemon.Species switch{SpeciesId.Zigzagoon=>roll<95?ItemId.Potion:ItemId.Revive,SpeciesId.Wurmple=>roll<95?ItemId.PechaBerry:ItemId.BrightPowder,_=>null};Assert.Equal(item,mon.HeldItem);encounters++;break;
                }
                Assert.Equal(after,actual.After);
            }
            checkedVectors++;
        }
        Assert.Equal(96,checkedVectors);Assert.True(encounters>50);
    }
    [Fact]public void UnsupportedModifierIsAtomicAndMapEntryResetsFourTransientChecksWithoutRng()
    {
        var r=new Sfc32Random(4);var lead=CampaignBattleRules066.Create(SpeciesId.Mudkip,5,ref r);var state=ApplicationGameState.Empty(1);var field=new LandWildEncounter067(state);var before=state.RandomState;
        Assert.Equal(WildStepStatus.Unsupported,field.Step("MAP_ROUTE101",2,lead with{HeldItem=ItemId.WhiteHerb}).Status);Assert.Equal(before,state.RandomState);
        for(int i=0;i<4;i++)Assert.Equal(WildStepStatus.Immunity,field.Step("MAP_ROUTE101",0,lead).Status);
        Assert.Equal(before,state.RandomState);field.ResetOnEntry();for(int i=0;i<4;i++)Assert.Equal(WildStepStatus.Immunity,field.Step("MAP_ROUTE103",2,lead).Status);Assert.Equal(before,state.RandomState);
    }
    [Theory][InlineData(false)][InlineData(true)]public void FullNormalStoryThenWalkingStartsAndResolvesWildBattleWithoutTrainerRewards(bool lose)
    {
        var s=LegalNewGameTests.New();var plan=new OpeningStoryAcceptanceReplay002(PlayerAvatar.Brendan,true,true,2);
        for(int tick=0;tick<18000&&!plan.Complete(s);tick++)
        {
            var d=plan.Decide(s);var e=s.Events!;
            if(d.SourceAnswer is {} a&&e.Choice is {} c)e.SelectChoice(c.ExecutionId,c.Revision,a);
            else if(d.CancelNickname&&e.Nickname is {} n)e.SubmitNickname(n.ExecutionId,null);
            else if(d.BattleCommand is {} b&&e.StarterBattle?.Snapshot is {} v)e.SubmitStarterCommand(v.ExecutionId,v.Revision,b);
            else if(d.Confirm&&e.Clock.Snapshot is not null)e.Clock.Confirm();else if(d.Confirm||d.Interact)EventProductCommands.Activate(s);
            s.Tick(d.Direction);
        }
        Assert.True(plan.Complete(s));uint money=s.GameState.Wallet.Money,otid=s.GameState.PlayerIdentity!.OriginalTrainerId;var original=s.Party.Active!;bool right=false,seen=false,homeCovered=false;string? encounter=null;
        for(int tick=0;tick<12000;tick++)
        {
            if(s.Whiteout is {Phase:"Warping"} && s.Snapshot.Map=="MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_1F")
            {
                Assert.Equal(1,s.Events!.SceneDarkness);
                homeCovered=true;
            }
            if(s.WildMenu is {} menu)
            {
                seen=true;var b=s.WildBattle!;encounter=b.Id;Assert.False(b.CaptureAllowed);Assert.NotNull(s.SaveBlockedReason);Assert.False(s.TryCommand(Facing.Up));var v=menu.Snapshot;
                var cmd=CampaignBattleCommand.Confirm;if(v.Phase=="Moves"&&v.MoveSelection!=(lose?1:0))cmd=BattleMenuGrid001.Toward(v.MoveSelection,lose?1:0);
                Assert.True(s.SubmitWildCommand(v.ExecutionId,v.Revision,cmd));s.Tick(null);continue;
            }
            if(seen&&s.SaveBlockedReason is null)break;
            if(s.Events!.Snapshot.Dialogue is not null){EventProductCommands.Activate(s);s.Tick(null);continue;}
            if(s.RecoveryOwnsInput||s.Events.IsActive||s.Snapshot.Phase!="Idle"||s.WarpSnapshot.InputLocked||s.WarpSnapshot.RequiresNeutralInput||s.Events.RequiresNeutralInput){s.Tick(null);continue;}
            Facing? direction=s.Snapshot.Map switch
            {
                "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB"=>StoryReplay066.Toward(s,6,12),
                "MAP_LITTLEROOT_TOWN"=>s.Snapshot.Y==0&&s.Snapshot.X==11?Facing.Up:StoryReplay066.Toward(s,11,0),
                "MAP_ROUTE101"=>StoryReplay066.Toward(s,right?15:14,12),_=>throw new InvalidOperationException(s.Snapshot.Map)
            };
            if(s.Snapshot.Map=="MAP_ROUTE101"&&s.Snapshot.X==(right?15:14)&&s.Snapshot.Y==12){right=!right;direction=right?Facing.Right:Facing.Left;}
            s.Tick(direction);
        }
        Assert.True(seen,s.WildFailure);Assert.Null(s.WildBattle);Assert.Null(s.SaveBlockedReason);Assert.Equal(lose?money-40:money,s.GameState.Wallet.Money);Assert.Equal(otid,s.Party.Active!.OriginalTrainerId);Assert.Equal(original.Personality,s.Party.Active.Personality);Assert.Contains(s.LastWildResults,r=>r.Outcome==(lose?EncounterOutcome.Lost:EncounterOutcome.Won));
        if(lose){Assert.True(homeCovered);Assert.Equal("Completed",s.Whiteout?.Phase);Assert.Equal(s.Party.Active.MaxHp,s.Party.Active.CurrentHp);Assert.All(s.Party.Active.Moves,m=>Assert.Equal(m.MaxPp,m.CurrentPp));Assert.Equal("MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_1F",s.Snapshot.Map);}
        else Assert.True(s.Party.Active.Pokemon.Experience>original.Pokemon.Experience);
        Assert.Contains(s.Signals,x=>x.Kind=="WildBattleStarted");Assert.NotEmpty(s.WildObservations);Assert.All(s.WildObservations.GroupBy(o=>o.Step),group=>Assert.Single(group));
        string dir=Path.Combine(Path.GetTempPath(),"Wild001",Guid.NewGuid().ToString("N"));var store=new GameSaveStore(dir);var saved=store.Save("a.json",s);Assert.True(saved.Success,saved.Reason);var loaded=store.Load("a.json",s);Assert.True(loaded.Success,loaded.Reason);Assert.Equal(s.GameState.RandomState,loaded.Candidate!.GameState.RandomState);Assert.Equal(JsonSerializer.Serialize(s.Party.Active),JsonSerializer.Serialize(loaded.Candidate.Party.Active));
    }
    [Fact]public void CaptureWithoutPersistentCampaignStorageIsRejectedBeforeAnyMutation()
    {
        var r=new Sfc32Random(1);var lead=CampaignBattleRules066.Create(SpeciesId.Mudkip,5,ref r);var party=new PartyState();party.Add(lead);party.SelectActive(0);var state=new ApplicationGameState(party,new Sfc32Random(12).Capture());state.Inventory.TryAdd(ItemId.PokeBall,1);var target=SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Wurmple,2,ref r);var before=state.RandomState;
        Assert.Throws<NotSupportedException>(()=>new EncounterBattleSession067("capture",state,target,new(0,0),captureAllowed:true));Assert.Equal(before,state.RandomState);Assert.Equal(1,state.Inventory.Count(ItemId.PokeBall));Assert.Equal(lead,state.Party.Active);
    }

}

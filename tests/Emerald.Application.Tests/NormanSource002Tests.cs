using System.Text.Json;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class NormanSource002Tests
{
    private const string Gym="MAP_PETALBURG_CITY_GYM",City="MAP_PETALBURG_CITY";
    private static string FileFor(string file)=>Path.Combine(AppContext.BaseDirectory,"Petalburg002",file);
    private static EventContentCatalog Content()
    {
        var bundles=new[]{"NormanEvents.json","GymEntryEvents.json","WallyEvents.json"}.Select(name=>
            JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(FileFor(name)),EventContentCatalog.JsonOptions)!).ToArray();
        return new(new(1,bundles.SelectMany(b=>b.Events).ToArray(),bundles.SelectMany(b=>b.Dialogues).GroupBy(d=>d.Id).Select(g=>g.First()).ToArray(),bundles[0].MacroSourceSha256),
            movementEnabled:true,sceneServicesEnabled:true,sourceObjectsEnabled:true);
    }
    private static TraversalSession Session(ushort x,ushort y,Facing facing,int gymState=0)
    {
        var maps=new[]{"Gym.json","City.json"}.Select(name=>ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(FileFor(name)))!));
        var scripts=JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(File.ReadAllText(FileFor("GymLifecycle.json")))!;
        return new(new(maps),Gym,x,y,facing,new Dictionary<string,int>{{"VAR_PETALBURG_GYM_STATE",gymState}},
            eventContent:Content(),mapScripts:scripts,doors:LegalNewGameTests.Content().Doors,
            startup:new(0,["FLAG_HIDE_PETALBURG_GYM_WALLY"],"component-fixture",[]),
            warpResources:_=>new(true,"Private component resource gate"),gameState:ApplicationGameState.Empty(45),options:new(TextSpeed.Instant));
    }
    private static void SettleEntry(TraversalSession session)
    {
        for(int tick=0;tick<16&&session.Lifecycle!.InputLocked;tick++)session.Tick(null);
        Assert.False(session.Lifecycle!.InputLocked,session.Lifecycle.BlockReason);
    }
    [Theory]
    [InlineData(4,106,Facing.Down,0)]
    [InlineData(4,108,Facing.Up,1)]
    [InlineData(5,107,Facing.Left,2)]
    [InlineData(3,107,Facing.Right,3)]
    public void FourOriginalNormanApproachesLeadThroughTheSourceEventToTheCityDoor(int x,int y,Facing facing,int branch)
    {
        var session=Session((ushort)x,(ushort)y,facing);SettleEntry(session);
        Assert.Contains(session.Actors,a=>a.LocalId=="LOCALID_PETALBURG_GYM_NORMAN"&&a.X==4&&a.Y==107);
        var before=session.GameState.RandomState;
        var result=session.Interact();Assert.True(result.Accepted,result.Reason);
        int messages=0;
        for(int tick=0;tick<2400&&session.Events!.IsActive;tick++)
        {
            var events=session.Events;
            if(events.CanConfirmDialogue&&events.Snapshot.Dialogue is {} d)
            {Assert.True(events.Confirm(d.ExecutionId,d.Revision).Accepted);messages++;}
            session.Tick(null);
        }
        Assert.Equal("EventCompleted",session.Events!.Snapshot.LastResult);
        Assert.Equal("Completed",session.Events.Snapshot.Phase);Assert.False(session.Events.IsActive);
        Assert.Equal((City,15,9),(session.Snapshot.Map,session.Snapshot.X,session.Snapshot.Y));
        Assert.Equal(2,session.WorldSnapshot.Vars["VAR_PETALBURG_CITY_STATE"]);
        Assert.Equal(1,session.WorldSnapshot.Vars["VAR_PETALBURG_GYM_STATE"]);
        Assert.Equal(branch,session.WorldSnapshot.Vars["VAR_0x8008"]);
        Assert.Contains("FLAG_HIDE_PETALBURG_CITY_WALLYS_MOM",session.WorldSnapshot.Flags);
        Assert.DoesNotContain("FLAG_HIDE_PETALBURG_CITY_WALLY",session.WorldSnapshot.Flags);
        Assert.True(messages>=4);Assert.Equal(before,session.GameState.RandomState);
        Assert.Empty(session.GameState.Inventory.Snapshot());Assert.Empty(session.Party.Slots.OfType<PartyPokemon>());
    }
    [Fact]
    public void PostTutorialNormanDialogueUsesTheSameSourceProgramWithoutStartingAGymBattle()
    {
        var session=Session(4,108,Facing.Up,2);SettleEntry(session);
        Assert.True(session.Interact().Accepted);
        var d=session.Events!.Snapshot.Dialogue!;
        Assert.Equal("PetalburgCity_Gym_Text_NormanGoToRustboro",d.MessageId);
        for(int tick=0;tick<100&&session.Events.IsActive;tick++)
        {
            if(session.Events.CanConfirmDialogue&&session.Events.Snapshot.Dialogue is {} text)session.Events.Confirm(text.ExecutionId,text.Revision);
            session.Tick(null);
        }
        Assert.Equal("EventCompleted",session.Events.Snapshot.LastResult);
        Assert.Equal((Gym,4,108),(session.Snapshot.Map,session.Snapshot.X,session.Snapshot.Y));
        Assert.Equal(2,session.WorldSnapshot.Vars["VAR_PETALBURG_GYM_STATE"]);
        Assert.Equal(TrainerCampaignPhase098.Idle,session.Events.TrainerBattles!.Phase);
        Assert.Null(session.Events.TrainerBattles.ActiveSession);Assert.Null(session.Events.TrainerBattles.GenerationTrace);
    }
    [Theory][InlineData(4)][InlineData(5)]
    public void OriginalGymExitArrowCanBeEnteredFromItsElevationZeroFloor(int column)
    {
        var session=Session((ushort)column,108,Facing.Down,2);SettleEntry(session);
        Assert.Equal((byte)0,session.EffectiveCell(column,110)!.Elevation);
        Assert.Equal((byte)3,session.EffectiveCell(column,111)!.Elevation);
        Assert.Equal(0x65,session.EffectiveCell(column,111)!.Behavior);
        Assert.Equal(Facing.Down,StoryReplay066.Toward(session,column,111));
        var random=session.GameState.RandomState;
        for(int tick=0;tick<220&&session.Snapshot.Map==Gym;tick++)session.Tick(Facing.Down);
        for(int tick=0;tick<100&&session.WarpSnapshot.InputLocked;tick++)session.Tick(null);
        Assert.Equal((City,15,9),(session.Snapshot.Map,session.Snapshot.X,session.Snapshot.Y));
        Assert.Equal(random,session.GameState.RandomState);
    }
}

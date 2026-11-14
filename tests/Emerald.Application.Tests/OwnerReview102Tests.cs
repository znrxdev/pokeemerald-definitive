using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OwnerReview102Tests
{
    private static WorldMapCatalogue CityMaps()=>new([
        ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory,"Petalburg002","City.json")))!)] );
    [Theory]
    [InlineData(PlayerAvatar.Brendan)]
    [InlineData(PlayerAvatar.May)]
    public void OneHeldDirectionCrossesTruckSetupAndReachesExit(PlayerAvatar avatar)
    {
        var session=LegalNewGameTests.New(avatar);
        LegalNewGameTests.SettleTruck(session);
        for(int i=0;i<100&&session.Snapshot.Map=="MAP_INSIDE_OF_TRUCK";i++)session.Tick(Facing.Right);
        Assert.True(session.Snapshot.Map=="MAP_LITTLEROOT_TOWN",JsonSerializer.Serialize(new{
            World=session.Snapshot,Warp=session.WarpSnapshot,Event=session.Events!.Snapshot,
            session.Events.RequiresNeutralInput,session.Lifecycle,session.DynamicWarp}));
        Assert.NotNull(session.DynamicWarp);
        Assert.Equal(avatar==PlayerAvatar.Brendan?3:12,session.DynamicWarp!.Value.X);
        Assert.Equal(3000u,session.GameState.Wallet.Money);
        Assert.Empty(session.Party.Slots.OfType<PartyPokemon>());
    }

    [Theory]
    [InlineData(10,19,"general","SE_DOOR")]
    [InlineData(7,5,"general","SE_DOOR")]
    [InlineData(20,24,"general","SE_DOOR")]
    [InlineData(15,8,"gym","SE_SLIDING_DOOR")]
    [InlineData(20,16,"poke_center","SE_SLIDING_DOOR")]
    [InlineData(25,12,"poke_mart","SE_SLIDING_DOOR")]
    public void PetalburgDoorsHaveOriginalFramesAndSound(ushort x,ushort y,string name,string sound)
    {
        var content=LegalNewGameTests.Content();
        var world=new WorldState("MAP_PETALBURG_CITY",x,(ushort)(y+1),Facing.Up,CityMaps());
        var service=new SourceDoorService(world,content.Doors);
        service.Start("door",x,y,true);
        var pose=Assert.Single(service.Poses);
        Assert.Equal(name,pose.Definition.Id);
        Assert.Equal(sound,pose.Definition.Sound);
        for(int t=1;t<=20;t++)
        {
            service.AdvanceClock("door",t);
            Assert.Equal(new[]{-1,0,256,512}[(t-1)/5],Assert.Single(service.Poses).FrameOffset);
        }
        Assert.False(service.IsActive);
        Assert.True(service.AllowsPassage(new(world.CurrentMap,x,y)));
        service.ClearExecution("door");
        service.Start("return",x,y,false);
        for(int t=21;t<=40;t++)service.AdvanceClock("return",t);
        Assert.Equal(-1,Assert.Single(service.Poses).FrameOffset);
    }

    [Theory]
    [InlineData("MOVEMENT_TYPE_WANDER_AROUND")]
    [InlineData("MOVEMENT_TYPE_WANDER_UP_AND_DOWN")]
    [InlineData("MOVEMENT_TYPE_WANDER_LEFT_AND_RIGHT")]
    public void SharedWanderRespectsSourceRange(string type)
    {
        var maps=CityMaps();
        var world=new WorldState("MAP_PETALBURG_CITY",12,18,Facing.Down,maps);
        var definition=new SourceObjectEvent(world.CurrentMap,"walker","OBJ_EVENT_GFX_WOMAN_4",16,18,
            Facing.Down,type,"","", "", "0",1,1);
        var actor=new NativeNpcState(definition);
        world.SetDynamicObjectPosition("MAP_PETALBURG_CITY:walker",world.CurrentMap,16,18);
        var visited=new HashSet<(ushort,ushort)>();
        for(int tick=0;tick<3000;tick++)
        {
            actor.Tick(world);
            visited.Add((actor.X,actor.Y));
            Assert.InRange(actor.X,15,17);Assert.InRange(actor.Y,17,19);
            if(type.EndsWith("UP_AND_DOWN",StringComparison.Ordinal))Assert.Equal(16,actor.X);
            if(type.EndsWith("LEFT_AND_RIGHT",StringComparison.Ordinal))Assert.Equal(18,actor.Y);
        }
        Assert.True(visited.Count>1);
    }
}

using System.Text.Json;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class FieldRegionMap008Tests
{
    [Theory]
    [InlineData("MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_2F",2,2,44,108,"LITTLEROOT TOWN","ROUTE 101")]
    [InlineData("MAP_LITTLEROOT_TOWN_MAYS_HOUSE_2F",6,2,44,108,"LITTLEROOT TOWN","ROUTE 101")]
    [InlineData("MAP_OLDALE_TOWN_POKEMON_CENTER_1F",11,2,44,92,"OLDALE TOWN","ROUTE 103")]
    [InlineData("MAP_OLDALE_TOWN_POKEMON_CENTER_1F",12,2,44,92,"OLDALE TOWN","ROUTE 103")]
    [InlineData("MAP_PETALBURG_CITY_POKEMON_CENTER_1F",12,2,20,92,"PETALBURG CITY","")]
    public void SourceWallMapLocksWorldAndReturnsWithoutMutatingSaveOrRng(string map,int x,int y,int originX,int originY,string originName,string nextName)
    {
        var content=LegalNewGameTests.Content();
        var maps=content.Maps;
        if(map=="MAP_PETALBURG_CITY_POKEMON_CENTER_1F")
            maps=new([ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(
                Path.Combine(AppContext.BaseDirectory,"Petalburg002/Center.json")))!)]);
        var s=new TraversalSession(maps,map,(ushort)x,(ushort)y,Facing.Up,eventContent:content.Events);
        Assert.Equal(0x85,s.EffectiveCell(x,y-1)!.Behavior);
        var before=JsonSerializer.Serialize(s.CaptureGameSave());
        var events=s.Events!;
        Assert.True(EventProductCommands.Activate(s).Accepted);
        Assert.Equal("EventScript_RegionMap",events.Snapshot.EventId);
        Assert.Contains("HOENN region map.",events.Snapshot.Dialogue!.Text);
        for(int i=0;i<180&&events.FieldRegionMap008 is null;i++)
        {
            if(events.Snapshot.Dialogue is not null)Assert.True(EventProductCommands.Activate(s).Accepted);
            s.Tick(null);
        }
        var entering=Assert.IsType<FieldRegionMapSnapshot008>(events.FieldRegionMap008);
        Assert.Equal("Entering",entering.Phase);Assert.Equal(16,entering.BackgroundFade);Assert.Equal(16,entering.SpriteFade);
        Assert.Equal((originX,originY),(entering.PlayerX,entering.PlayerY));Assert.Equal(originName,entering.SectionName);
        Assert.NotNull(s.SaveBlockedReason);Assert.False(s.TryCommand(Facing.Up));Assert.False(events.CloseFieldRegionMap008());
        for(int i=0;i<22;i++)s.Tick(null);
        Assert.Equal("Ready",events.FieldRegionMap008!.Phase);

        events.SetRegionMapHeld008(Facing.Up,true);
        s.Tick(null);
        events.SetRegionMapHeld008(Facing.Up,false);
        Assert.False(events.CloseFieldRegionMap008());
        for(int pixels=2;pixels<=8;pixels+=2)
        {
            var moving=events.FieldRegionMap008!;
            Assert.Equal(originY-pixels,moving.CursorY);Assert.Equal(originY,moving.PlayerY);
            Assert.Equal(originName,moving.SectionName);Assert.Equal("Moving",moving.Phase);
            s.Tick(null);
        }
        Assert.Equal(nextName,events.FieldRegionMap008!.SectionName);
        Assert.True(events.CloseFieldRegionMap008());
        for(int i=0;i<90&&(events.IsActive||events.RequiresNeutralInput);i++)s.Tick(null);
        Assert.Null(events.FieldRegionMap008);Assert.False(events.IsActive);Assert.Null(s.SaveBlockedReason);
        Assert.Equal(before,JsonSerializer.Serialize(s.CaptureGameSave()));
    }
}

using System.Text.Json;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;
using MapPosition=Emerald.World.MapPosition;

namespace Emerald.Application.Tests;

public sealed class SurfTerrain002Tests
{
    private static WorldMap Original(string name)=>ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
        File.ReadAllText(Path.Combine(LegalNewGameTests.Root,"Maps",name+".json")))!);

    [Theory]
    [InlineData("Route102",39,2,Facing.Right,40,2)]
    [InlineData("Route102",40,7,Facing.Up,40,6)]
    [InlineData("Route103",44,7,Facing.Down,44,8)]
    [InlineData("Route103",44,7,Facing.Left,43,7)]
    [InlineData("Route103",21,8,Facing.Right,22,8)]
    [InlineData("Route103",22,12,Facing.Up,22,11)]
    public void OriginalShoreRequiresExplicitEntryAndDismountsAtTheSameSourceLandCell(
        string name,ushort x,ushort y,Facing direction,ushort waterX,ushort waterY)
    {
        var map=Original(name);
        var world=new WorldState(map.Id,x,y,direction,new WorldMapCatalogue([map]));
        var origin=world.Position;
        Assert.Equal(3,world.Elevation);
        Assert.False(world.IsSurfing002);
        Assert.Equal(WorldMovementResult.BlockedByBoundary,world.Move(direction));
        Assert.Equal(origin,world.Position);
        Assert.Equal(WorldMovementBlockReason.Elevation,world.LastMovementBlockReason);
        Assert.Equal(WorldMovementResult.Moved,world.Move(direction,WorldTravelMode002.EnteringSurf));
        Assert.Equal(new MapPosition(map.Id,waterX,waterY),world.Position);
        Assert.True(world.IsSurfing002);
        Assert.Equal(1,world.Elevation);
        var checkpoint=world.CapturePersistentState();
        var copy=new WorldState(map.Id,x,y,direction,new WorldMapCatalogue([map]));
        copy.RestorePersistentState(checkpoint);
        Assert.True(copy.IsSurfing002);
        Assert.Equal(world.Position,copy.Position);
        Assert.Equal(WorldMovementResult.Moved,copy.Move(TerrainRules.Opposite(direction),WorldTravelMode002.Surfing));
        Assert.Equal(origin,copy.Position);
        Assert.False(copy.IsSurfing002);
        Assert.Equal(3,copy.Elevation);
    }

    private static WorldCell Cell(int behavior,byte collision=0,byte elevation=1)=>
        new(0,0,0,0,collision,elevation,behavior,(ushort)behavior);

    [Fact]
    public void SharedCollisionAndMetadataStillRejectInvalidWaterBeforeModeSpecificNormalization()
    {
        var land=Cell(0,elevation:3);
        var water=Cell(0x10);
        Assert.Equal(WorldMovementBlockReason.Terrain,SourceSurfRules002.Check(land,water with{Collision=1},Facing.Right,3,WorldTravelMode002.EnteringSurf));
        Assert.Equal(WorldMovementBlockReason.UnsupportedMetadata,SourceSurfRules002.Check(land,water with{Elevation=16},Facing.Right,3,WorldTravelMode002.EnteringSurf));
        Assert.Equal(WorldMovementBlockReason.Directional,SourceSurfRules002.Check(Cell(0x30,elevation:3),water,Facing.Right,3,WorldTravelMode002.EnteringSurf));
        Assert.Equal(WorldMovementBlockReason.UnsupportedMode,SourceSurfRules002.Check(land,Cell(0x50),Facing.Right,3,WorldTravelMode002.EnteringSurf));
        Assert.Equal(WorldMovementBlockReason.Elevation,SourceSurfRules002.Check(water,Cell(0,elevation:5),Facing.Left,1,WorldTravelMode002.Surfing));
        Assert.Equal(WorldMovementBlockReason.None,SourceSurfRules002.Check(water,Cell(0x15),Facing.Right,1,WorldTravelMode002.Surfing));
        Assert.Equal(WorldMovementBlockReason.UnsupportedMode,SourceSurfRules002.Check(land,land,Facing.Right,3,WorldTravelMode002.EnteringSurf));
        Assert.Equal((57,"FLAG_BADGE05_GET",8,32),
            ((int)SourceSurfRules002.Move,SourceSurfRules002.Badge,SourceSurfRules002.StepTicks,SourceSurfRules002.JumpTicks));
    }

    [Fact]
    public void OccupiedWaterCannotBeEnteredAndDoesNotMoveThePlayer()
    {
        var map=Original("Route103");
        var world=new WorldState(map.Id,21,8,Facing.Right,new WorldMapCatalogue([map]));
        var before=world.Position;
        world.SetDynamicObjectPosition("independent-water-occupant",map.Id,22,8);
        Assert.Equal(WorldMovementResult.BlockedByBoundary,world.Move(Facing.Right,WorldTravelMode002.EnteringSurf));
        Assert.Equal(WorldMovementBlockReason.Object,world.LastMovementBlockReason);
        Assert.Equal(before,world.Position);
        Assert.False(world.IsSurfing002);
    }

    private static PartyPokemon Surfer(bool fainted=false)
    {
        var pokemon=new PersistentPokemon(SpeciesId.Mudkip,20,ExperienceTables.MediumSlow(20),
            NatureId.Hardy,IndividualValues.Max,new(),67);
        var member=PartyPokemon.Create(123,pokemon,[new MoveState(57,0,15)]);
        return fainted?member with{CurrentHp=0}:member;
    }

    [Theory]
    [InlineData(false,false,false)]
    [InlineData(false,true,false)]
    [InlineData(true,false,false)]
    [InlineData(true,true,true)]
    public void SourceBadgeAndLearnedMoveAreBothRequiredWithoutAnHmInventoryCondition(bool badge,bool move,bool allowed)
    {
        var map=Original("Route103");
        var world=new WorldState(map.Id,21,8,Facing.Right,new WorldMapCatalogue([map]));
        if(badge) world.SetFlag("FLAG_BADGE05_GET");
        var owner=ApplicationGameState.Empty(7);
        if(move) owner.Party.SetSlot(0,Surfer());
        var random=owner.RandomState;
        var before=JsonSerializer.Serialize(world.CapturePersistentState());
        var member=owner.Party.Slots[0];
        var result=SourceSurfEligibility002.Inspect(world,owner.Party);
        Assert.Equal(allowed,result.Allowed);
        Assert.Equal(allowed?0:6,result.PartySlot);
        Assert.Empty(owner.Inventory.Snapshot());
        Assert.Equal(random,owner.RandomState);
        Assert.Same(member,owner.Party.Slots[0]);
        Assert.Equal(before,JsonSerializer.Serialize(world.CapturePersistentState()));
    }

    [Fact]
    public void SourceMemberSearchDoesNotCheckHpOrPpAndStopsAtTheFirstEmptyPartySlot()
    {
        var map=Original("Route103");
        var world=new WorldState(map.Id,21,8,Facing.Right,new WorldMapCatalogue([map]));
        world.SetFlag("FLAG_BADGE05_GET");
        var party=new PartyState();
        party.SetSlot(0,Surfer(fainted:true));
        Assert.Equal(0,SourceSurfEligibility002.Inspect(world,party).PartySlot);
        party.SetSlot(0,null);
        party.SetSlot(1,Surfer());
        Assert.Equal(6,SourceSurfEligibility002.FindMember(party));
        Assert.False(SourceSurfEligibility002.Inspect(world,party).Allowed);
    }
}

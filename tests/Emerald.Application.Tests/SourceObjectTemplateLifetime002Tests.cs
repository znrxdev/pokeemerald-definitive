using System.Text.Json;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceObjectTemplateLifetime002Tests
{
    private static (WorldState World, SourceObjectEvent Guide, WorldMap City, WorldMap Gym) Setup()
    {
        WorldMap Map(string name) => ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Petalburg002",name+".json")))!);
        var city = Map("City");
        var gym = Map("Gym");
        var original = city.Objects.Single(actor => actor.LocalId == "LOCALID_GYM_BOY");
        Assert.Equal((12,15), ((int)original.X,(int)original.Y));
        Assert.Equal("MOVEMENT_TYPE_LOOK_AROUND", original.MovementType);
        using var raw = JsonDocument.Parse(original.RawJson);
        var guide = new SourceObjectEvent(city.Id,original.LocalId,original.GraphicsId,original.X,original.Y,
            Facing.Down,original.MovementType,raw.RootElement.GetProperty("script").GetString()!,"",
            "data/maps/PetalburgCity/map.json",original.Flag);
        return (new WorldState(city.Id,15,10,Facing.Down,new WorldMapCatalogue([city,gym])),guide,city,gym);
    }

    private static void Relocate(NativeObjectRegistry objects, WorldState world, SourceObjectEvent guide)
    {
        Assert.True(objects.SetObjectPermanentPosition(world,guide.LocalId,5,11));
        Assert.True(objects.SetObjectMovementType(world,guide.LocalId,"MOVEMENT_TYPE_FACE_UP"));
        var modified = objects.Find(guide.LocalId)!;
        Assert.Equal((5,11),((int)modified.X,(int)modified.Y));
    }

    [Fact]
    public void LeavingAndReturningReloadsSourceTemplateInsteadOfKeepingTheOldGymBlocker()
    {
        var (world,guide,city,gym) = Setup();
        var objects = new NativeObjectRegistry();
        objects.EnterMap(city.Id,world,[guide]);
        Relocate(objects,world,guide);
        world.SetPosition(gym.Id,4,108);
        objects.EnterMap(gym.Id,world,[]);
        world.SetPosition(city.Id,15,9);
        objects.EnterMap(city.Id,world,[guide]);
        var returned = objects.Find(guide.LocalId)!;
        Assert.Equal((12,15),((int)returned.X,(int)returned.Y));
        Assert.Equal("MOVEMENT_TYPE_LOOK_AROUND",returned.MovementType);
        Assert.DoesNotContain(world.DynamicObjects, actor => actor.Map == city.Id && actor.X == 5 && actor.Y == 11);
    }

    [Fact]
    public void StableSaveRestorePreservesItsCurrentMapTemplateUntilAnActualMapChange()
    {
        var (world,guide,city,gym) = Setup();
        var objects = new NativeObjectRegistry();
        objects.EnterMap(city.Id,world,[guide]);
        Relocate(objects,world,guide);
        var saved = objects.CapturePersistentState();
        var restored = new NativeObjectRegistry();
        restored.EnterMap(city.Id,world,[guide]);
        restored.RestorePersistentState(saved);
        var actor = restored.Find(guide.LocalId)!;
        Assert.Equal((5,11),((int)actor.X,(int)actor.Y));
        Assert.Equal("MOVEMENT_TYPE_FACE_UP",actor.MovementType);
        Assert.Equal(JsonSerializer.Serialize(saved),JsonSerializer.Serialize(restored.CapturePersistentState()));
    }

    [Fact]
    public void ConnectedMovementRetainsItsLiveActorAndHardMapEntryStillReloadsDefaults()
    {
        var (world,guide,city,gym) = Setup();
        var objects = new NativeObjectRegistry();
        objects.EnterMap(city.Id,world,[guide]);
        Relocate(objects,world,guide);
        var live = objects.Find(guide.LocalId);
        world.SetPosition(gym.Id,4,108);
        objects.EnterConnectedMap002(gym.Id,world,[],[guide.LocalId]);
        Assert.Same(live,objects.FindScoped002(city.Id,guide.LocalId));
        Assert.Equal("MOVEMENT_TYPE_FACE_UP",live!.MovementType);
        world.SetPosition(city.Id,15,9);
        objects.EnterMap(city.Id,world,[guide]);
        var reloaded = objects.Find(guide.LocalId)!;
        Assert.NotSame(live,reloaded);
        Assert.Equal((12,15),((int)reloaded.X,(int)reloaded.Y));
        Assert.Equal("MOVEMENT_TYPE_LOOK_AROUND",reloaded.MovementType);
    }
}

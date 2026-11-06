using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OpeningReviewR10Tests
{
    [Theory]
    [InlineData("MOVEMENT_TYPE_FACE_UP",Facing.Up)]
    [InlineData("MOVEMENT_TYPE_FACE_LEFT",Facing.Left)]
    [InlineData("MOVEMENT_TYPE_FACE_RIGHT",Facing.Right)]
    [InlineData("MOVEMENT_TYPE_FACE_DOWN",Facing.Down)]
    public void OriginalDirectionRestoresCurrentMovementTypeAfterFacingThePlayer(string type,Facing expected)
    {
        var maps=LegalNewGameTests.Content().Maps;
        var world=new WorldState("MAP_LITTLEROOT_TOWN",7,2,Facing.Down,maps);
        var definition=new SourceObjectEvent(world.CurrentMap,"TWIN","OBJ_EVENT_GFX_TWIN",10,1,
            Facing.Down,"MOVEMENT_TYPE_WANDER_AROUND","0","","source","0");
        var registry=new NativeObjectRegistry();registry.EnterMap(world.CurrentMap,world,[definition]);
        Assert.True(registry.SetObjectMovementType(world,"TWIN",type));
        var npc=registry.Find("TWIN")!;npc.SetFacing(Facing.Down);
        var scheduler=new NativeMovementScheduler(world,registry);
        var program=new TimedMovementProgram("ORIGINAL","data/scripts/movement.inc",new('0',64),
            [NativeSourceMovementCompiler.DecodeTimed("face_original_direction")]);
        var request=scheduler.ApplyProgram("face","TWIN",program);
        scheduler.AdvanceClock("face",1);
        Assert.True(scheduler.IsComplete("face",request.Token));
        Assert.Equal(expected,npc.Facing);
        Assert.Equal((ushort)10,npc.X);Assert.Equal((ushort)1,npc.Y);
    }

    [Theory]
    [InlineData(0,"MAP_LITTLEROOT_TOWN_MAYS_HOUSE_2F",true)]
    [InlineData(1,"MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_2F",true)]
    [InlineData(1,"MAP_LITTLEROOT_TOWN_MAYS_HOUSE_2F",false)]
    [InlineData(0,"MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_2F",false)]
    public void DecorativeBallChoiceDoesNotUnhideThePlayersBedroomOrOtherItems(int gender,string map,bool visible)
    {
        var world=new WorldState(map,5,5,maps:LegalNewGameTests.Content().Maps);
        world.SetPlayerIdentity("HOENN",gender);
        string room=map.Contains("MAYS_")?"MAYS":"BRENDANS";
        string flag=$"FLAG_HIDE_LITTLEROOT_TOWN_{room}_HOUSE_2F_POKE_BALL";
        var ball=new SourceObjectEvent(map,"BALL","OBJ_EVENT_GFX_ITEM_BALL",4,3,Facing.Down,
            "MOVEMENT_TYPE_LOOK_AROUND",$"LittlerootTown_{(room=="MAYS"?"Mays":"Brendans")}House_2F_EventScript_RivalsPokeBall","","source",flag);
        world.SetFlag(flag);
        Assert.False(SourceObjectVisibilityPolicy.EvaluateVisibility(ball,world).IsVisible);
        world.SetVar("VAR_LITTLEROOT_RIVAL_STATE",3);
        Assert.Equal(visible,SourceObjectVisibilityPolicy.EvaluateVisibility(ball,world).IsVisible);
        Assert.True(world.HasFlag(flag)); // Native scene flag is preserved.
        Assert.False(SourceObjectVisibilityPolicy.EvaluateVisibility(ball with{ScriptSymbol="EventScript_CollectItem"},world).IsVisible);
    }
}

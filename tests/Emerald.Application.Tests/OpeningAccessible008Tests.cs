using System.Text.Json;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OpeningAccessible008Tests
{
    [Theory]
    [InlineData(19,10,Facing.Right,"Route103_EventScript_Boy","My POKéMON is staggeringly tired…\nI should have brought a POTION…")]
    [InlineData(11,10,Facing.Up,"Route103_EventScript_RouteSign","ROUTE 103\n↓ OLDALE TOWN")]
    public void ActualSourceObjectAndSignUseOrdinaryInteractionAndReturnControls(int x,int y,Facing facing,string script,string text)
    {
        var bundle=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(
            Path.Combine(LegalNewGameTests.Root,"Events/opening-accessible008.json")),EventContentCatalog.JsonOptions)!;
        var content=new EventContentCatalog(bundle,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        var s=new TraversalSession(LegalNewGameTests.Content().Maps,"MAP_ROUTE103",checked((ushort)x),checked((ushort)y),facing,eventContent:content);
        var random=s.GameState.RandomState;
        var activated=EventProductCommands.Activate(s);
        Assert.True(activated.Accepted,JsonSerializer.Serialize(activated));
        Assert.Equal(script,s.Events!.Snapshot.EventId);
        Assert.Equal(text,s.Events.Snapshot.Dialogue!.Text);
        for(int tick=0;s.Events.IsActive&&tick<100;tick++)
        {
            if(s.Events.Snapshot.Dialogue is not null)EventProductCommands.Activate(s);
            s.Tick(null);
        }
        Assert.False(s.Events.IsActive);
        Assert.False(s.Events.Snapshot.InputLocked);
        Assert.False(s.Events.Snapshot.LastResult.StartsWith("EventFailed"));
        Assert.Equal(random,s.GameState.RandomState);
        Assert.Empty(s.GameState.Inventory.Snapshot());
        Assert.Equal(0,s.WorldSnapshot.Vars.GetValueOrDefault("VAR_BIRCH_LAB_STATE"));
    }

    [Fact]
    public void NativeArrowTokensAreGlyphsAndNamesAreNeverInterpretedRecursively()
    {
        Assert.Equal("↑↓←→ {DOWN_ARROW}",SourceTextVariables.Expand(
            "{UP_ARROW}{DOWN_ARROW}{LEFT_ARROW}{RIGHT_ARROW} {PLAYER}",
            new Dictionary<string,string>{{"PLAYER","{DOWN_ARROW}"},{"DOWN_ARROW","wrong"}}));
        Assert.Equal(new[]{0x79,0x7A,0x7B,0x7C},"↑↓←→".Select(SourceTextGlyphs008.Index));
        Assert.Throws<NotSupportedException>(()=>SourceTextVariables.Expand("{UNKNOWN_ARROW}",new Dictionary<string,string>()));
    }
}

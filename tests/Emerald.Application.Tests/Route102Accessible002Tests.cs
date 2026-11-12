using System.Text.Json;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class Route102Accessible002Tests
{
    [Theory]
    [InlineData(18,12,Facing.Up,"Route102_EventScript_LittleBoy",
        "I'm…not very tall, so I sink right\ninto tall grass.\fThe grass goes up my nose and…\nFwafwafwafwafwa…\fFwatchoo!")]
    [InlineData(37,5,Facing.Up,"Route102_EventScript_Boy","I'm going to catch a whole bunch of\nPOKéMON!")]
    [InlineData(17,3,Facing.Up,"Route102_EventScript_RouteSignPetalburg","ROUTE 102\n← PETALBURG CITY")]
    [InlineData(40,10,Facing.Up,"Route102_EventScript_RouteSignOldale","ROUTE 102\n→ OLDALE TOWN")]
    public void OriginalMapInteractionExecutesItsRealTextAndReleasesControl(
        ushort x, ushort y, Facing facing, string script, string text)
    {
        var map=ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory,"Corpus/route102.json")))!);
        var bundle=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory,"Corpus/route102-accessible002.json")),EventContentCatalog.JsonOptions)!;
        var content=new EventContentCatalog(bundle,movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        var session=new TraversalSession(new([map]),map.Id,x,y,facing,eventContent:content,options:new(TextSpeed.Instant));
        uint initialMoney=session.GameState.Wallet.Money;
        Assert.True(EventProductCommands.Activate(session).Accepted);
        var events=session.Events!;
        Assert.Equal(script,events.Snapshot.EventId);
        var pages=new Dictionary<int,string>();
        string[] expectedPages=text.Split('\f');
        Assert.Equal(expectedPages[0],events.Snapshot.Dialogue!.Text);
        int completedPages=0;
        for(int tick=0;tick<180&&events.IsActive;tick++)
        {
            if(events.Snapshot.Dialogue is { TextComplete:true } dialogue && events.CanConfirmDialogue)
            {
                pages.TryAdd(dialogue.Page,Assert.IsType<string>(dialogue.VisibleText));
                Assert.True(EventProductCommands.Activate(session).Accepted);
                completedPages++;
            }
            session.Tick(null);
        }
        Assert.Equal(script.EndsWith("LittleBoy",StringComparison.Ordinal)?3:1,completedPages);
        Assert.Equal(expectedPages,pages.OrderBy(pair=>pair.Key).Select(pair=>pair.Value));
        Assert.False(events.IsActive);
        Assert.False(events.Snapshot.InputLocked);
        Assert.Equal("EventCompleted",events.Snapshot.LastResult);
        Assert.Equal(events.Snapshot.LockCount,events.Snapshot.ReleaseCount);
        Assert.Empty(session.GameState.Inventory.Snapshot());
        Assert.Empty(session.Party.Slots.OfType<Emerald.Core.PartyPokemon>());
        Assert.Equal(initialMoney,session.GameState.Wallet.Money);
        Assert.DoesNotContain("FLAG_ITEM_ROUTE_102_POTION",session.WorldSnapshot.Flags);
    }
}

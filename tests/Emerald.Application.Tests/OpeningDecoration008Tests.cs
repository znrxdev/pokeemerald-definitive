using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OpeningDecoration008Tests
{
    [Theory]
    [InlineData(0,"There are no decorations.")]
    [InlineData(1,"There are no decorations in use.")]
    [InlineData(2,"There are no decorations.")]
    public void EmptyBedroomDecorationHasNativeActionsDescriptionsAndReturnSelection(int selection,string message)
    {
        var session=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(session);
        var state=session.GameState;
        var before=JsonSerializer.Serialize(new{state.RandomState,Items=state.Inventory.CaptureCheckpoint104(),
            Pc=state.PcItems001.Snapshot(),Party=state.Party.Snapshot()});
        var menu=new CampaignMenuSession001(state,()=>false);
        void Press(CampaignMenuCommand001 c=CampaignMenuCommand001.Confirm)=>Assert.True(menu.Handle(menu.Snapshot.Revision,c));
        Assert.False(menu.Execute("source-bedroom","BedroomPC"));
        Press(CampaignMenuCommand001.Down);Press(CampaignMenuCommand001.Down);Press();
        Assert.Equal("Decoration",menu.Page);
        Assert.Equal(new[]{"DECORATE","PUT AWAY","TOSS","CANCEL"},menu.Snapshot.Entries);
        for(int index=0;index<selection;index++)Press(CampaignMenuCommand001.Down);
        Assert.False(string.IsNullOrEmpty(menu.Snapshot.SourcePcMessage));
        Press();Assert.Equal("PcNotice",menu.Page);
        Assert.Equal(message,menu.Snapshot.SourcePcMessage);
        Assert.Equal(selection,menu.Snapshot.PcBackgroundSelection008);
        Press(CampaignMenuCommand001.Cancel);
        Assert.Equal("Decoration",menu.Page);Assert.Equal(selection,menu.Snapshot.Selection);
        Press(CampaignMenuCommand001.Cancel);
        Assert.Equal("BedroomPC",menu.Page);Assert.Equal(2,menu.Snapshot.Selection);
        Press(CampaignMenuCommand001.Cancel);
        Assert.True(menu.Execute("source-bedroom","BedroomPC"));
        Assert.Equal(before,JsonSerializer.Serialize(new{state.RandomState,Items=state.Inventory.CaptureCheckpoint104(),
            Pc=state.PcItems001.Snapshot(),Party=state.Party.Snapshot()}));
    }
}

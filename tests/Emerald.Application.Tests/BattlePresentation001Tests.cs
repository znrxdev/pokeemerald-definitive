using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class BattlePresentation001Tests
{
    [Fact]
    public void RegionsReserveBattlersHudAndCommandsAtTheExistingResolution()
    {
        Assert.Equal(new BattleRect(0,112,240,48),BattleLayout.Commands);
        foreach(var r in new[]{BattleLayout.PlayerArea,BattleLayout.OpponentArea,BattleLayout.PlayerHud,BattleLayout.OpponentHud})
        {Assert.True(BattleLayout.Screen.Contains(r));Assert.False(r.Intersects(BattleLayout.Commands));}
        Assert.False(BattleLayout.PlayerArea.Intersects(BattleLayout.PlayerHud));
        Assert.False(BattleLayout.PlayerArea.Intersects(BattleLayout.OpponentHud));
        Assert.False(BattleLayout.OpponentArea.Intersects(BattleLayout.PlayerHud));
        Assert.False(BattleLayout.OpponentArea.Intersects(BattleLayout.OpponentHud));
        Assert.True(BattleLayout.PlayerPlatform.Contains(new(72,117,1,1)));
        Assert.True(BattleLayout.OpponentPlatform.Contains(new(182,66,1,1)));
    }
    [Theory]
    [InlineData(9,11,48,45,true,48,69)] // original Treecko back; foreground is now native y112
    [InlineData(13,12,36,40,false,158,24)] // native grass platform center176,64
    [InlineData(2,3,58,58,true,43,56)] // tallest original back: Marshtomp
    [InlineData(1,9,62,45,true,41,69)] // widest original back: Carvanha
    [InlineData(2,12,58,41,false,147,23)] // wider opponent: Wingull
    [InlineData(11,11,41,45,false,156,19)] // original Treecko front
    [InlineData(6,17,53,38,true,46,76)] // unusually large transparent upper margin
    public void IndependentlyMeasuredInkHasExpectedPlacementAndNativeDimensions(int x,int y,int width,int height,bool player,int expectedX,int expectedY)
    {
        var p=BattleLayout.Place(new(x,y,width,height),player);
        Assert.Equal(new BattleRect(expectedX,expectedY,width,height-(player?2:0)),p.Visible);
        Assert.Equal(new BattleRect(expectedX,expectedY,width,height),p.FullInk);
        Assert.Equal(expectedX-x,p.DrawX);Assert.Equal(expectedY-y,p.DrawY);
        Assert.Equal(player?114:64,p.SupportY);
        if(!player)Assert.Equal(BattleLayout.OpponentPlatform.X+BattleLayout.OpponentPlatform.Width/2,p.SupportX);
        Assert.Equal(player?2:0,p.HiddenBottomPixels);
        if(player)Assert.Equal(112,p.Visible.Bottom);
        Assert.False(p.Visible.Intersects(BattleLayout.Commands));
    }
    [Fact]
    public void AlphaPaddingNeverChangesTheVisibleSupportOrSilentlyScalesTheSprite()
    {
        var a=BattleLayout.Place(new(0,0,48,45),true);var b=BattleLayout.Place(new(9,11,48,45),true);
        Assert.Equal(a.Visible,b.Visible);Assert.Equal(a.SupportX,b.SupportX);Assert.Equal(a.SupportY,b.SupportY);
        Assert.Equal(a.DrawX-9,b.DrawX);Assert.Equal(a.DrawY-11,b.DrawY);
        Assert.Throws<NotSupportedException>(()=>BattleLayout.Place(new(0,0,110,70),true));
        Assert.Throws<ArgumentException>(()=>BattleLayout.Place(new(0,0,0,20),false));
    }

    [Fact]
    public void TallOpponentFrontUsesThePlatformWithoutClippingOrScaling()
    {
        var placement = BattleLayout.Place(new(7, 1, 49, 61), player: false);
        Assert.Equal(BattleLayout.OpponentArea.Y, placement.Visible.Y);
        Assert.Equal(61, placement.Visible.Height);
        Assert.True(BattleLayout.OpponentArea.Contains(placement.Visible));
        Assert.False(placement.Visible.Intersects(BattleLayout.PlayerHud));
    }
    [Theory]
    [InlineData(73,73,98)]
    [InlineData(36,73,48)]
    [InlineData(7,73,9)]
    [InlineData(0,73,0)]
    [InlineData(0,0,0)]
    [InlineData(1,333,1)] // source keeps one visible pixel for nonzero HP
    public void HpBarUsesLiteralIntegerGeometryWithoutChangingHealth(int hp,int maximum,int expected)
        =>Assert.Equal(expected,BattleLayout.HpFill((ushort)hp,(ushort)maximum,98));

    [Fact]
    public void LongTextUsesAnExplicitEllipsisInsteadOfRescalingOrOverflowing()
    {
        static int Monospace(string s)=>s.Length*6;
        Assert.Equal("Quick Attack",BattleLayout.Fit("Quick Attack",77,Monospace));
        Assert.Equal("Double Ir...",BattleLayout.Fit("Double Iron Bash",77,Monospace));
        Assert.Equal("",BattleLayout.Fit("Overflow",12,Monospace));
        Assert.Throws<ArgumentOutOfRangeException>(()=>BattleLayout.HpFill(74,73,98));
    }

    [Fact]
    public void ProductionMenuProjectsNicknameStatusTypesAndFourMovesWithoutSpendingRngOrPp()
    {
        string Corpus(string name)=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus",name));
        var start=TrainerDevelopmentStart.Read(Corpus("win.json")) with {Moves=[MoveId.Pound,MoveId.Leer,MoveId.QuickAttack,MoveId.Absorb]};
        var state=start.CreateState();state.Party.UpdateNickname(0,"WWWWWWWWWWWW");
        state.Party.UpdateSlot(0,p=>p with {Status=new(PrimaryStatusCondition.Paralysis)});
        var map=JsonSerializer.Deserialize<ImportedMap>(Corpus("route102.json"))!;
        var content=new EventContentCatalog(JsonSerializer.Deserialize<SourceEventBundle>(Corpus("trainer-events.json"),EventContentCatalog.JsonOptions)!,trainerBattlesEnabled:true);
        var session=new TraversalSession(new([ImportedWorldAdapter.Adapt(map)]),start.Map,start.X,start.Y,start.Facing,eventContent:content,gameState:state,trainers:start.Configuration());
        Assert.True(session.Interact().Accepted);var dialogue=session.Events!.Snapshot.Dialogue!;
        Assert.True(session.Events.Confirm(dialogue.ExecutionId,dialogue.Revision).Accepted);
        var menu=new TrainerBattleMenu(session.Events);string before=JsonSerializer.Serialize(session.Party.Snapshot());var rng=state.RandomState;
        var snapshot=menu.Snapshot!;Assert.Equal("WWWWWWWWWWWW",snapshot.PlayerName);Assert.Equal("Wurmple",snapshot.OpponentName);
        Assert.Equal(PrimaryStatusCondition.Paralysis,snapshot.PlayerStatus);Assert.Equal(PrimaryStatusCondition.None,snapshot.OpponentStatus);
        Assert.Equal(new[]{PokemonType.Normal,PokemonType.Normal,PokemonType.Normal,PokemonType.Grass},snapshot.Moves.Select(m=>m.Type!.Value));
        Assert.Equal(new byte[]{35,30,30,25},snapshot.Moves.Select(m=>m.Pp));
        Assert.True(menu.Handle(snapshot.ExecutionId,snapshot.Revision,CampaignBattleCommand.Confirm));
        int[] order=[0,1,3,2];CampaignBattleCommand[] directions=[CampaignBattleCommand.Right,CampaignBattleCommand.Down,CampaignBattleCommand.Left,CampaignBattleCommand.Up];
        for(int i=0;i<4;i++)
        {
            snapshot=menu.Snapshot!;Assert.Equal("Moves",snapshot.Phase);Assert.Equal(order[i],snapshot.MoveSelection);
            Assert.True(menu.Handle(snapshot.ExecutionId,snapshot.Revision,directions[i]));
        }
        snapshot=menu.Snapshot!;Assert.True(menu.Handle(snapshot.ExecutionId,snapshot.Revision,CampaignBattleCommand.Cancel));
        Assert.Equal("Actions",menu.Snapshot!.Phase);
        Assert.Equal(before,JsonSerializer.Serialize(session.Party.Snapshot()));Assert.Equal(rng,state.RandomState);
    }
    [Fact]public void ActionsHaveOriginalRightWindowAndStableTwoByTwoOrder()
    {
        var cells=Enumerable.Range(0,4).Select(BattleLayout.ActionLabel).ToArray();
        Assert.All(cells,c=>Assert.True(BattleLayout.ActionMenu.Contains(c)));Assert.Equal(cells[0].Y,cells[1].Y);Assert.Equal(cells[2].Y,cells[3].Y);Assert.Equal(cells[0].X,cells[2].X);Assert.Equal(cells[1].X,cells[3].X);Assert.True(cells[0].Right<=cells[1].X);Assert.Equal(112,BattleLayout.Commands.Y);
    }

}

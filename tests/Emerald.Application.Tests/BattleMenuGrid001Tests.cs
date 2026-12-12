using System.Text.Json;
using Emerald.Core;
using Emerald.Battle;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class BattleMenuGrid001Tests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void DirectedControlsReachEachOccupiedCellWithoutHittingAnEmptySlot(int count)
    {
        for (int start = 0; start < count; start++)
        {
            for (int target = 0; target < count; target++)
            {
                int selected = start;
                for (int step = 0; step < 2 && selected != target; step++)
                {
                    var command = BattleMenuGrid001.Toward(selected, target);
                    int next = BattleMenuGrid001.Navigate(selected, count, command);
                    Assert.NotEqual(selected, next);
                    selected = next;
                }

                Assert.Equal(target, selected);
                Assert.Equal(CampaignBattleCommand.Confirm, BattleMenuGrid001.Toward(selected, target));
            }
        }
    }

    [Theory]
    [InlineData(1, new[]{0,0,0,0})]
    [InlineData(2, new[]{0,1,0,0,0,1,1,1})]
    [InlineData(3, new[]{0,1,0,2,0,1,1,1,2,2,0,2})]
    [InlineData(4, new[]{0,1,0,2,0,1,1,3,2,3,0,2,2,3,1,3})]
    public void DirectionVectorsUseSourceRowColumnAndRejectAbsentCells(int count, int[] expected)
    {
        // Independently tabulated source predicates, order L/R/U/D for every cell.
        CampaignBattleCommand[] directions=[CampaignBattleCommand.Left,CampaignBattleCommand.Right,CampaignBattleCommand.Up,CampaignBattleCommand.Down];
        var actual=Enumerable.Range(0,count).SelectMany(i=>directions.Select(d=>BattleMenuGrid001.Navigate(i,count,d))).ToArray();
        Assert.Equal(expected,actual);
    }

    [Fact]
    public void RealWildMenuDownSelectsThirdMoveWithoutTouchingPartyPpOrRng()
    {
        var random=new Sfc32Random(17);
        var mon=CampaignBattleRules066.Create(SpeciesId.Mudkip,5,ref random) with
        {
            Moves=new[]{MoveId.Tackle,MoveId.Growl,MoveId.WaterGun,MoveId.RockSmash}.Select(id=>new MoveState((int)id,MoveCatalog.Get(id).Pp,MoveCatalog.Get(id).Pp)).ToArray()
        };
        var state=new ApplicationGameState(new([mon]),random.Capture());state.Party.SelectActive(0);
        var foe=CampaignBattleRules066.Create(SpeciesId.Zigzagoon,2,ref random);
        var encounter=new EncounterBattleSession067("grid-input",state,foe,new(0,0));var menu=new EncounterBattleMenu067(encounter);
        string before=JsonSerializer.Serialize(state.Party.Snapshot());var rng=state.RandomState;
        void Press(CampaignBattleCommand c){var v=menu.Snapshot;Assert.True(menu.Handle(v.ExecutionId,v.Revision,c));}
        Press(CampaignBattleCommand.Confirm);Assert.Equal("Moves",menu.Phase);
        Press(CampaignBattleCommand.Down);Assert.Equal(2,menu.Snapshot.MoveSelection);
        Press(CampaignBattleCommand.Right);Assert.Equal(3,menu.Snapshot.MoveSelection);
        Press(CampaignBattleCommand.Up);Assert.Equal(1,menu.Snapshot.MoveSelection);
        Press(CampaignBattleCommand.Left);Assert.Equal(0,menu.Snapshot.MoveSelection);
        Press(CampaignBattleCommand.Up);Assert.Equal(0,menu.Snapshot.MoveSelection);
        Assert.Equal(before,JsonSerializer.Serialize(state.Party.Snapshot()));Assert.Equal(rng,state.RandomState);Assert.Empty(menu.Results);
        var stale=menu.Snapshot;Press(CampaignBattleCommand.Down);
        Assert.False(menu.Handle(stale.ExecutionId,stale.Revision,CampaignBattleCommand.Confirm));Assert.Empty(menu.Results);
        Press(CampaignBattleCommand.Cancel);Assert.Equal("Actions",menu.Phase);
    }

    [Fact]
    public void FourLabelsShareRowsPaddingAndSeparateDetailRail()
    {
        var cells=Enumerable.Range(0,4).Select(BattleLayout001.MoveLabel).ToArray();
        Assert.Equal(new[]{120,120,136,136},cells.Select(c=>c.Y));
        Assert.Equal(new[]{15,101,15,101},cells.Select(c=>c.X));
        Assert.All(cells,c=>{Assert.True(BattleLayout001.Commands.Contains(c));Assert.False(c.Intersects(BattleLayout001.MoveDetails));});
        Assert.Equal(cells[0].Y,BattleLayout001.MoveDetails.Y);
        Assert.Equal(8,cells[0].Y-BattleLayout001.Commands.Y);
        Assert.Equal(8,BattleLayout001.Commands.Bottom-cells[3].Bottom);
    }
}

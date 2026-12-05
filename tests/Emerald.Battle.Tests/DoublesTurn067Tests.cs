using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;

public sealed class DoublesTurn067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.WorkUp,byte level=30,ushort? hp=null,ushort ability=0,SpeciesId species=SpeciesId.Mudkip,PersistentStatus status=default)
    {
        var data=MoveCatalog.Get(move);return PartyPokemon.Create(id,new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,data.Pp,data.Pp)],status,hp);
    }
    private static DoublesMoveChoice067[] SelfChoices()=>Enumerable.Range(0,4).Select(id=>new DoublesMoveChoice067(id,MoveId.WorkUp,id)).ToArray();
    [Fact]
    public void FourActualParticipantsShareOneTurnAndOwnTheirStagesPpAndIdentity()
    {
        var battle=new BattleState(Enumerable.Range(1,4).Select(id=>Mon((uint)id)).ToArray());var random=new Sfc32Random(35);var oracle=random;for(int i=0;i<6;i++)oracle.Next16();
        var turn=battle.ResolveDoublesTurn(SelfChoices(),ref random);
        Assert.Equal(4,turn.Actions.Count);Assert.Equal(BattleStatus.AwaitingAction,turn.Status);Assert.Equal(oracle.Capture(),turn.RandomState);
        Assert.Equal(4,turn.Participants.Select(p=>p.Member.Personality).Distinct().Count());Assert.All(turn.Participants,p=>{Assert.Equal(7,p.Stages[Stat.Attack]);Assert.Equal(7,p.Stages[Stat.SpecialAttack]);Assert.Equal(29,p.Member.Moves[0].CurrentPp);});
        var prior=turn.Participants;battle.ResolveDoublesTurn(SelfChoices(),ref random);
        Assert.All(prior,p=>Assert.Equal(7,p.Stages[Stat.Attack]));Assert.All(battle.ParticipantSnapshots(),p=>Assert.Equal(8,p.Stages[Stat.Attack]));
    }
    [Fact]
    public void All24SourceRankVectorsOrderTheFourActionsWithoutExtraTieDraws()
    {
        int[][] ranks=[[0,1,2,3],[0,1,3,2],[0,2,1,3],[0,2,3,1],[0,3,1,2],[0,3,2,1],
            [1,0,2,3],[1,0,3,2],[1,2,0,3],[1,2,3,0],[1,3,0,2],[1,3,2,0],
            [2,0,1,3],[2,0,3,1],[2,1,0,3],[2,1,3,0],[2,3,0,1],[2,3,1,0],
            [3,0,1,2],[3,0,2,1],[3,1,0,2],[3,1,2,0],[3,2,0,1],[3,2,1,0]];
        var seen=new HashSet<int>();
        for(uint seed=0;seed<512&&seen.Count<24;seed++)
        {
            var battle=new BattleState(Enumerable.Range(1,4).Select(id=>Mon((uint)id)).ToArray());var random=new Sfc32Random(seed);var oracle=random;int index=(int)(24u*oracle.Next16()>>16);for(int i=0;i<5;i++)oracle.Next16();
            var turn=battle.ResolveDoublesTurn(SelfChoices(),ref random);Assert.Equal(index,turn.TieIndex);
            Assert.Equal(Enumerable.Range(0,4).OrderBy(id=>ranks[index][id]),turn.Actions.Select(a=>a.Actor));Assert.Equal(oracle.Capture(),random.Capture());seen.Add(index);
        }
        Assert.Equal(24,seen.Count);
    }
    [Fact]
    public void FirstFoeKoDoesNotConcludeBattleAndSecondAttackRetargetsTheSurvivingPartner()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.ExtremeSpeed,30),Mon(2,MoveId.WorkUp,1,1),Mon(3,MoveId.QuickAttack,30),Mon(4,MoveId.WorkUp,1,1)});var random=new Sfc32Random(35);
        var turn=battle.ResolveDoublesTurn([new(0,MoveId.ExtremeSpeed,1),new(1,MoveId.WorkUp,1),new(2,MoveId.QuickAttack,1),new(3,MoveId.WorkUp,3)],ref random);
        Assert.Equal(BattleStatus.Won,turn.Status);Assert.Equal(new[]{0,2},turn.Actions.Select(a=>a.Actor));Assert.Equal(3,turn.Actions[1].ActualTarget);Assert.Equal(1,turn.Actions[1].SelectedTarget);
        Assert.Equal(0,turn.Participants[1].Member.CurrentHp);Assert.Equal(0,turn.Participants[3].Member.CurrentHp);Assert.All(turn.Participants.Where(p=>p.Side==0),p=>Assert.True(p.Member.CurrentHp>0));
        Assert.Equal(0u,battle.ExperienceGained);Assert.Null(turn.NextTieIndex);
    }
    [Fact]
    public void FaintedActorCannotConsumePpAndOtherThreeParticipantsStillExecute()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.ExtremeSpeed,30),Mon(2,MoveId.Tackle,1,1),Mon(3),Mon(4)});var random=new Sfc32Random(35);
        var turn=battle.ResolveDoublesTurn([new(0,MoveId.ExtremeSpeed,1),new(1,MoveId.Tackle,0),new(2,MoveId.WorkUp,2),new(3,MoveId.WorkUp,3)],ref random);
        Assert.Equal(BattleStatus.AwaitingAction,turn.Status);var fainted=turn.Actions.Single(a=>a.Actor==1);Assert.False(fainted.Result.Executed);Assert.Equal(35,turn.Participants[1].Member.Moves[0].CurrentPp);
        Assert.Equal(3,turn.Actions.Count(a=>a.Result.Executed));Assert.Equal(new[]{0,2,3},turn.Participants.Where(p=>p.Member.CurrentHp>0).Select(p=>p.Id));
        Assert.Throws<ArgumentException>(()=>battle.ResolveDoublesTurn(SelfChoices(),ref random));
    }
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void WholeTurnValidationRejectsDuplicateActorIllegalMoveOrTargetBeforeRngAndStateMutation(int kind)
    {
        var battle=new BattleState(Enumerable.Range(1,4).Select(id=>Mon((uint)id)).ToArray());var choices=SelfChoices();
        choices[3]=kind switch{0=>choices[0],1=>new(3,MoveId.Tackle,0),_=>new(3,MoveId.WorkUp,1)};
        string before=JsonSerializer.Serialize(battle.ParticipantSnapshots());var random=new Sfc32Random(35);var rng=random.Capture();
        Assert.ThrowsAny<Exception>(()=>battle.ResolveDoublesTurn(choices,ref random));Assert.Equal(rng,random.Capture());Assert.Equal(before,JsonSerializer.Serialize(battle.ParticipantSnapshots()));Assert.Equal(BattleStatus.AwaitingAction,battle.Status);
    }
    [Theory]
    [InlineData(MoveId.Encore)]
    public void UnsupportedSpreadGroupsRejectAtConstructionBeforeBecomingFakeSingles(MoveId move)
    {
        Assert.Throws<NotSupportedException>(()=>new BattleState(new[]{Mon(1,move),Mon(2),Mon(3),Mon(4)}));
    }
    [Fact]
    public void PressureUsesActualSelectedOrRetargetedFoeRatherThanAnyOtherParticipant()
    {
        foreach(int target in new[]{1,3})
        {
            var battle=new BattleState(new[]{Mon(1,MoveId.Tackle,30),Mon(2,ability:46),Mon(3),Mon(4)});var random=new Sfc32Random(35);
            var turn=battle.ResolveDoublesTurn([new(0,MoveId.Tackle,target),new(1,MoveId.WorkUp,1),new(2,MoveId.WorkUp,2),new(3,MoveId.WorkUp,3)],ref random);
            Assert.Equal(target==1?33:34,turn.Participants[0].Member.Moves[0].CurrentPp);Assert.Equal(29,turn.Participants[1].Member.Moves[0].CurrentPp);
        }
    }
    [Fact]
    public void SourceResidualsStopAtFirstDefeatedSideInsteadOfInventingSimultaneousDraw()
    {
        var battle=new BattleState(Enumerable.Range(1,4).Select(id=>Mon((uint)id,hp:1,status:new(PrimaryStatusCondition.Poison))).ToArray());var random=new Sfc32Random(35);
        var turn=battle.ResolveDoublesTurn(SelfChoices(),ref random);Assert.Equal(4,turn.Actions.Count);Assert.Contains(turn.Status,new[]{BattleStatus.Won,BattleStatus.Lost});
        Assert.InRange(turn.Residuals.Count,2,3);Assert.Equal(turn.Residuals.Count,turn.Participants.Count(p=>p.Member.IsFainted));Assert.Equal(0u,battle.ExperienceGained);
    }
    [Fact]
    public void EffectiveGen9SpeedReordersOnlyRemainingActionsAfterTargetLosesSpeed()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.ScaryFace,80),Mon(2,MoveId.WorkUp,40),Mon(3,MoveId.WorkUp,30),Mon(4,MoveId.WorkUp,20)});var random=new Sfc32Random(35);
        var turn=battle.ResolveDoublesTurn([new(0,MoveId.ScaryFace,1),new(1,MoveId.WorkUp,1),new(2,MoveId.WorkUp,2),new(3,MoveId.WorkUp,3)],ref random);
        Assert.Equal(new[]{0,2,3,1},turn.Actions.Select(a=>a.Actor));Assert.Equal(4,turn.Participants[1].Stages[Stat.Speed]);
    }
    [Fact]
    public void NoPairwiseAdapterCanMutateADoublesBattle()
    {
        var battle=new BattleState(Enumerable.Range(1,4).Select(id=>Mon((uint)id)).ToArray());var random=new Sfc32Random(35);var before=random.Capture();
        Assert.Throws<InvalidOperationException>(()=>battle.ResolveTurn(MoveId.WorkUp,ref random));Assert.Throws<InvalidOperationException>(()=>battle.UseMove(MoveId.WorkUp));Assert.Throws<InvalidOperationException>(()=>battle.SwitchPlayer(Mon(99)));
        Assert.Equal(before,random.Capture());Assert.Equal(BattleStatus.AwaitingAction,battle.Status);
    }
    [Theory]
    [InlineData(MoveId.Tackle, 35)]
    [InlineData(MoveId.HealPulse, 10)]
    public void SelectedAllyFaintsBeforeActionAndIsNotRetargetedOrChargedPp(MoveId selectedMove, byte pp)
    {
        var battle = new BattleState(new[] { Mon(1, MoveId.ExtremeSpeed, 50), Mon(2, hp: 1), Mon(3), Mon(4, selectedMove) });
        var random = new Sfc32Random(35);
        var turn = battle.ResolveDoublesTurn([new(0, MoveId.ExtremeSpeed, 1), new(1, MoveId.WorkUp, 1),
            new(2, MoveId.WorkUp, 2), new(3, selectedMove, 1)], ref random);
        var ally = turn.Actions.Single(action => action.Actor == 3);
        Assert.False(ally.Result.Executed);
        Assert.Equal(1, ally.ActualTarget);
        Assert.Equal(pp, turn.Participants[3].Member.Moves[0].CurrentPp);
        Assert.Equal(BattleStatus.AwaitingAction, turn.Status);
    }
    [Fact]
    public void SharedFlinchCancelerAndInnerFocusAffectOnlyTheActualTarget()
    {
        bool found=false;
        for(uint seed=0;seed<256&&!found;seed++)
        {
            BattleState Create(ushort ability)=>new(new[]{Mon(1,MoveId.IronHead,60),Mon(2,level:50,ability:ability),Mon(3),Mon(4)});
            DoublesMoveChoice067[] choices=[new(0,MoveId.IronHead,1),new(1,MoveId.WorkUp,1),new(2,MoveId.WorkUp,2),new(3,MoveId.WorkUp,3)];
            var battle=Create(0);var random=new Sfc32Random(seed);var normal=battle.ResolveDoublesTurn(choices,ref random);
            if(!normal.Actions.First().Result.SecondaryEffects!.Any(e=>e.Applied))continue;
            found=true;Assert.True(normal.Actions.Single(a=>a.Actor==1).Result.PreventedByFlinch);Assert.Equal(30,normal.Participants[1].Member.Moves[0].CurrentPp);
            Assert.All(normal.Actions.Where(a=>a.Actor is 2 or 3),a=>Assert.True(a.Result.Executed));
            var focus=Create(39);random=new(seed);var immune=focus.ResolveDoublesTurn(choices,ref random);
            Assert.True(immune.Actions.Single(a=>a.Actor==1).Result.Executed);Assert.Equal(SecondaryEffectFailure.AbilityBlocked,Assert.Single(immune.Actions.First().Result.SecondaryEffects!).Failure);Assert.Equal(normal.RandomState,immune.RandomState);
        }
        Assert.True(found);
    }
    [Fact]
    public void ResidualPhaseOrderIsPoisonThenBurnEvenWhenBurnedBattlerIsFaster()
    {
        var battle=new BattleState(new[]{Mon(1,level:60,status:new(PrimaryStatusCondition.Burn)),Mon(2,level:40,status:new(PrimaryStatusCondition.Poison)),Mon(3,level:30,status:new(PrimaryStatusCondition.Burn)),Mon(4,level:20,status:new(PrimaryStatusCondition.ToxicPoison))});var random=new Sfc32Random(35);
        var turn=battle.ResolveDoublesTurn(SelfChoices(),ref random);Assert.Equal(new[]{1,3,0,2},turn.Residuals.Select(r=>r.Actor));
        Assert.Equal(1,turn.Participants[3].Member.Status.ToxicCounter);Assert.Equal(BattleStatus.AwaitingAction,turn.Status);
        var oracle=random;for(int i=0;i<5;i++)oracle.Next16();var next=battle.ResolveDoublesTurn(SelfChoices(),ref random);
        Assert.Equal(turn.NextTieIndex,next.TieIndex);Assert.Equal(oracle.Capture(),next.RandomState);Assert.Equal(2,next.Participants[3].Member.Status.ToxicCounter);
    }
}

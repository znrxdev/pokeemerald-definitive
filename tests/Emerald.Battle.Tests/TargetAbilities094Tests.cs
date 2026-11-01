using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class TargetAbilities094Tests
{
    private static PersistentPokemon Mon(ushort ability=0)=>new(SpeciesId.Mudkip,30,ExperienceTables.For(GrowthRate.MediumSlow,30),NatureId.Hardy,IndividualValues.Max,new(),ability);
    private static PartyPokemon Member(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,ushort? hp=null)=>PartyPokemon.Create(id,Mon(ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp);
    [Theory]
    [InlineData(MoveId.MudSlap,26,79,79,false)]
    [InlineData(MoveId.BoneRush,26,79,79,false)]
    [InlineData(MoveId.SurgingStrikes,11,1,20,true)]
    [InlineData(MoveId.ThunderShock,10,79,79,true)]
    [InlineData(MoveId.ThunderShock,10,1,20,true)]
    [InlineData(MoveId.WaterGun,11,70,79,true)]
    [InlineData(MoveId.WaterGun,11,1,20,true)]
    [InlineData(MoveId.ThunderWave,10,40,59,true)]
    public void TargetFailurePrecedesAccuracyCriticalDamageAndSecondaryRng(MoveId move,ushort ability,ushort hp,ushort expected,bool absorbed)
    {
        var state=new BattleState(Mon(),Mon(ability),[move],[MoveId.Withdraw]);state.SwitchOpponent(Member(2,ability:ability,hp:hp));
        var random=new Sfc32Random(1);var turn=state.ResolveTurn(move,ref random,MoveId.Withdraw);
        var block=Assert.Single(turn.Player.TargetAbilities!);Assert.Equal(hp,block.HpBefore);Assert.Equal(expected,block.HpAfter);Assert.Equal(absorbed,block.Absorbed);
        Assert.Null(turn.Player.FixedStrikes);Assert.Null(turn.Player.StrikeCount);
        Assert.False(turn.Player.Hit);Assert.Null(turn.Player.Accuracy);Assert.Null(turn.Player.Critical);Assert.Null(turn.Player.Damage);
        Assert.Equal(expected,state.OpponentHp);Assert.Equal(PrimaryStatusCondition.None,state.OpponentStatus.Condition);Assert.Equal(6,state.OpponentAccuracyStages[AccuracyStat.Accuracy]);
        Assert.Equal(MoveCatalog.Get(move).Pp-1,state.PlayerPp[move]);
        // Exactly tie + two order preparations + next tie. No hit/crit/secondary draws.
        var reference=new Sfc32Random(1);for(int i=0;i<4;i++)reference.Next16();Assert.Equal(reference.Capture(),random.Capture());
    }
    [Theory][InlineData(MoveId.MudSlap,26)][InlineData(MoveId.ThunderShock,10)][InlineData(MoveId.WaterGun,11)]
    public void DamageEstimationRecognizesImmunityWithoutRng(MoveId move,ushort ability)
    {
        var rng=new Sfc32Random(7);var before=rng.Capture();var input=new DamageInput(Mon(),Mon(ability),move);
        Assert.Equal(0u,DamageCalculator.Calculate(input,rng).Damage);Assert.Equal(0u,DamageCalculator.Calculate(input,6,6,rng).Damage);Assert.Equal(before,rng.Capture());
    }
    [Fact]public void ProtectPrecedesAbsorptionAndDoesNotHeal()
    {
        var state=new BattleState(Mon(),Mon(11),[MoveId.WaterGun],[MoveId.Protect]);state.SwitchOpponent(Member(2,MoveId.Protect,11,1));var rng=new Sfc32Random(1);
        var turn=state.ResolveTurn(MoveId.WaterGun,ref rng,MoveId.Protect);Assert.True(turn.Player.BlockedByProtection);Assert.Null(turn.Player.TargetAbilities);Assert.Equal(1,state.OpponentHp);
    }
    [Fact]public void SpreadHealsOneTargetAndDamagesOtherWithSourceSpreadCount()
    {
        var state=new BattleState(new[]{Member(1,MoveId.Discharge),Member(2,ability:10,hp:1),Member(3),Member(4)});var rng=new Sfc32Random(1);
        var turn=state.ResolveDoublesTurn([new(0,MoveId.Discharge,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng);
        var action=turn.Actions.Single(a=>a.Actor==0).Result;Assert.Equal(20,state.ParticipantSnapshots()[1].Member.CurrentHp);Assert.Single(action.TargetAbilities!);Assert.Null(action.SpreadTargets!.Single(t=>t.Target==1).Accuracy);Assert.True(action.SpreadTargets!.Single(t=>t.Target==3).Damage!.Value.Damage>0);Assert.True(action.SpreadTargets!.Single(t=>t.Target==2).Damage!.Value.Damage>0);
    }
    [Theory][InlineData(MoveId.MudSlap,26,79)][InlineData(MoveId.ThunderShock,10,79)][InlineData(MoveId.WaterGun,11,79)]
    public void VoluntaryPartySwitchCommitsAndSynchronizesBlockedResponse(MoveId move,ushort ability,ushort expected)
    {
        var party=new PartyState([Member(1),Member(2,ability:ability)]);party.SelectActive(0);var session=new PartyBattleSession(party,Mon(),[move]);var rng=new Sfc32Random(1);
        var turn=session.SwitchActive(1,ref rng);Assert.Equal(1,party.ActiveSlot);Assert.Equal(expected,party.Active!.CurrentHp);Assert.Single(turn.Opponent.TargetAbilities!);Assert.Equal(MoveCatalog.Get(move).Pp-1,session.Battle.OpponentPp[move]);
    }
    [Theory][InlineData(MoveId.MudSlap,26,1)][InlineData(MoveId.WaterGun,11,20)]
    public void ActualRetargetUsesNewRecipientAndNoExtraAccuracyDraws(MoveId move,ushort ability,ushort hp)
    {
        var state=new BattleState(new[]{Member(1,move),Member(2,hp:1),Member(3,MoveId.QuickAttack),Member(4,ability:ability,hp:1)});var rng=new Sfc32Random(1);
        var turn=state.ResolveDoublesTurn([new(0,move,1),new(1,MoveId.Withdraw,1),new(2,MoveId.QuickAttack,1),new(3,MoveId.Withdraw,3)],ref rng);
        var action=turn.Actions.Single(a=>a.Actor==0);Assert.Equal(3,action.ActualTarget);Assert.Equal(hp,turn.Participants[3].Member.CurrentHp);Assert.Single(action.Result.TargetAbilities!);
        var expected=new Sfc32Random(1);for(int n=0;n<9;n++)expected.Next16();Assert.Equal(expected.Capture(),rng.Capture());
    }
    [Fact]public void DoubleVoluntarySwitchUsesIncomingAbsorberAndPreservesReserveOwnership()
    {
        var reserve=Member(5,ability:11,hp:1);
        var state=new BattleState(new[]{Member(1,MoveId.WaterGun),Member(2),Member(3),Member(4)},opponentReserves:[reserve]);var rng=new Sfc32Random(1);
        var turn=state.ResolveDoublesTurn([new(0,MoveId.WaterGun,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng,[new(1,5)]);
        Assert.Equal(5u,turn.Participants[1].Member.Personality);Assert.Equal(20,turn.Participants[1].Member.CurrentHp);Assert.Equal(2u,Assert.Single(state.DoublesReserveMembers(1)).Personality);
        Assert.Single(turn.Actions.Single(a=>a.Actor==0).Result.TargetAbilities!);
    }

}

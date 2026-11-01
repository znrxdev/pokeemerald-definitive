using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class Crash067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move,SpeciesId species=SpeciesId.Mudkip,ushort? hp=null,ushort ability=0)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(MoveId.JumpKick)][InlineData(MoveId.HighJumpKick)]
    public void AccuracyMissUsesHalfMaximumHpNoAdditionalRandomAndOnePp(MoveId move)
    {
        var s=Single(Mon(1,move,SpeciesId.Treecko),Mon(2,MoveId.Withdraw));var r=new Sfc32Random(38);var t=s.ResolveTurn(move,ref r,MoveId.Withdraw);
        Assert.False(t.Player.Accuracy!.Value.Hit);Assert.Equal((byte)0,t.Player.Accuracy.Value.Roll);Assert.Equal(36,t.Player.RecoilHp);Assert.Equal(37,s.PlayerHp);Assert.Equal(79,s.OpponentHp);Assert.Equal("Miss",t.Player.Crash!.Reason);Assert.Equal(9,s.PlayerPp[move]);Assert.Equal(22u,r.Capture().Counter);
    }
    [Theory][InlineData(0,36)][InlineData(69,36)][InlineData(98,0)]
    public void ProtectedTargetCrashesBeforeNextActionMagicGuardAlonePreventsDamage(ushort ability,int loss)
    {
        var s=Single(Mon(1,MoveId.HighJumpKick,SpeciesId.Treecko,ability:ability),Mon(2,MoveId.Protect));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.HighJumpKick,ref r,MoveId.Protect);
        Assert.True(t.Player.BlockedByProtection);Assert.Null(t.Player.Accuracy);Assert.Equal(36,t.Player.Crash!.Requested);Assert.Equal(loss,t.Player.RecoilHp);Assert.Equal(73-loss,s.PlayerHp);Assert.Equal(21u,r.Capture().Counter);Assert.Equal(ability==98?"MAGIC_GUARD":"Protected",t.Player.Crash.Reason);
    }
    [Fact] public void TypeImmunityCrashesWithoutAccuracyOrCriticalDraws()
    {
        var s=Single(Mon(1,MoveId.JumpKick,SpeciesId.Treecko),Mon(2,MoveId.Withdraw,SpeciesId.Duskull));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.JumpKick,ref r,MoveId.Withdraw);
        Assert.Null(t.Player.Accuracy);Assert.Null(t.Player.Critical);Assert.Equal("TypeImmune",t.Player.Crash!.Reason);Assert.Equal(37,s.PlayerHp);Assert.Equal(21u,r.Capture().Counter);
    }
    [Fact] public void CancellationDoesNotCrashOrConsumePpAndSuccessfulHitDoesNotRecoil()
    {
        var s=Single(Mon(1,MoveId.HighJumpKick,SpeciesId.Treecko),Mon(2,MoveId.Withdraw));s.PlayerVolatile.TryApplyFlinch(false);var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.HighJumpKick,ref r,MoveId.Withdraw);
        Assert.False(t.Player.Executed);Assert.Null(t.Player.Crash);Assert.Equal(73,s.PlayerHp);Assert.Equal(10,s.PlayerPp[MoveId.HighJumpKick]);Assert.Equal(21u,r.Capture().Counter);
        s=Single(Mon(1,MoveId.HighJumpKick,SpeciesId.Treecko),Mon(2,MoveId.Withdraw));r=new(1);t=s.ResolveTurn(MoveId.HighJumpKick,ref r,MoveId.Withdraw);Assert.True(t.Player.Hit);Assert.Null(t.Player.Crash);Assert.Equal(0,t.Player.RecoilHp);Assert.Equal(73,s.PlayerHp);
    }
    [Fact] public void CrashOwnKnockoutSuppressesPendingFoeAndSheerForceRejectsAtomically()
    {
        var s=Single(Mon(1,MoveId.HighJumpKick,SpeciesId.Treecko,1),Mon(2,MoveId.Withdraw));var r=new Sfc32Random(38);var t=s.ResolveTurn(MoveId.HighJumpKick,ref r,MoveId.Withdraw);Assert.Equal(BattleStatus.Lost,t.Status);Assert.False(t.Opponent.Executed);Assert.Equal(1,t.Player.RecoilHp);Assert.Equal(21u,r.Capture().Counter);
        s=Single(Mon(1,MoveId.HighJumpKick,SpeciesId.Treecko,ability:125),Mon(2,MoveId.Protect));r=new(1);var before=r.Capture();Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(MoveId.HighJumpKick,ref r,MoveId.Protect));Assert.Equal(before,r.Capture());Assert.Equal(10,s.PlayerPp[MoveId.HighJumpKick]);
    }
}

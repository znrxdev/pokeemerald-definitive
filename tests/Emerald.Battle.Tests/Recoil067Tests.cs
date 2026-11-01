using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class Recoil067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move,SpeciesId species=SpeciesId.Mudkip,ushort? hp=null,ushort ability=0)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,[(MoveId)a.Moves[0].MoveId],[(MoveId)b.Moves[0].MoveId]);s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(MoveId.TakeDown,25)][InlineData(MoveId.DoubleEdge,33)][InlineData(MoveId.Submission,25)][InlineData(MoveId.BraveBird,33)][InlineData(MoveId.WoodHammer,33)][InlineData(MoveId.HeadSmash,50)][InlineData(MoveId.WildCharge,25)][InlineData(MoveId.HeadCharge,25)]
    public void EightRowsUseOneActualDamageRecoilPhaseAndOnceOnlyPp(MoveId move,int percent)
    {
        var s=Single(Mon(1,move,SpeciesId.Treecko),Mon(2,MoveId.Withdraw));var r=new Sfc32Random(1);var t=s.ResolveTurn(move,ref r,MoveId.Withdraw);var a=t.Player.MoveRecoil!;
        Assert.True(t.Player.Hit);Assert.Equal(percent,a.Percent);Assert.Equal(79-s.OpponentHp,a.DamageBasis);Assert.Equal(Math.Max(1,a.DamageBasis*percent/100),a.Requested);Assert.Equal(a.Requested,t.Player.RecoilHp);Assert.Equal(73-a.Requested,s.PlayerHp);Assert.Equal(MoveCatalog.Get(move).Pp-1,s.PlayerPp[move]);
    }
    [Fact] public void OverkillUsesLostHpAndTinyDamageStillRecoilsOne()
    {
        var s=Single(Mon(1,MoveId.DoubleEdge,SpeciesId.Treecko),Mon(2,MoveId.Withdraw,hp:1));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleEdge,ref r,MoveId.Withdraw);
        Assert.Equal(1,t.Player.MoveRecoil!.DamageBasis);Assert.Equal(1,t.Player.MoveRecoil.Requested);Assert.Equal(72,s.PlayerHp);Assert.Equal(0,s.OpponentHp);Assert.Equal(BattleStatus.Won,s.Status);Assert.False(t.Opponent.Executed);Assert.Equal(23u,r.Capture().Counter);
    }
    [Theory][InlineData(69,"ROCK_HEAD")][InlineData(98,"MAGIC_GUARD")]
    public void SourceImmunityAvoidsRecoilWithoutExtraDraw(ushort ability,string reason)
    {
        var s=Single(Mon(1,MoveId.DoubleEdge,SpeciesId.Treecko,ability:ability),Mon(2,MoveId.Withdraw));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleEdge,ref r,MoveId.Withdraw);
        Assert.Equal(reason,t.Player.MoveRecoil!.Reason);Assert.Equal(0,t.Player.RecoilHp);Assert.Equal(73,s.PlayerHp);Assert.Equal(23u,r.Capture().Counter);
    }
    [Fact] public void EndureAtOneHpSuppressesRecoilButSuccessfulContactStillRetaliates()
    {
        var s=Single(Mon(1,MoveId.DoubleEdge,SpeciesId.Treecko),Mon(2,MoveId.Endure,hp:1,ability:24));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleEdge,ref r,MoveId.Endure);
        Assert.Equal("NoDamage",t.Player.MoveRecoil!.Reason);Assert.Equal(0,t.Player.RecoilHp);Assert.Equal(64,s.PlayerHp);Assert.Single(t.Player.ContactReactions!);Assert.True(t.Player.Survival!.Endured);Assert.Equal(24u,r.Capture().Counter);
    }
    [Fact] public void ContactKnockoutPrecedesRecoilAndOwnRecoilKnockoutPreventsPendingFoeAction()
    {
        var s=Single(Mon(1,MoveId.DoubleEdge,SpeciesId.Treecko,1),Mon(2,MoveId.Withdraw,ability:24));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleEdge,ref r,MoveId.Withdraw);
        Assert.Equal("ActorFainted",t.Player.MoveRecoil!.Reason);Assert.Equal(0,t.Player.RecoilHp);Assert.False(t.Opponent.Executed);Assert.Equal(BattleStatus.Lost,s.Status);
        s=Single(Mon(1,MoveId.DoubleEdge,SpeciesId.Treecko,1),Mon(2,MoveId.Withdraw));r=new(1);t=s.ResolveTurn(MoveId.DoubleEdge,ref r,MoveId.Withdraw);Assert.Equal(1,t.Player.RecoilHp);Assert.Equal(BattleStatus.Lost,s.Status);Assert.False(t.Opponent.Executed);
    }
    [Fact] public void ProtectAndGhostImmunityNeverEnterRecoilAndSheerForceIsAtomicUnsupported()
    {
        var s=Single(Mon(1,MoveId.DoubleEdge,SpeciesId.Treecko),Mon(2,MoveId.Protect));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleEdge,ref r,MoveId.Protect);Assert.True(t.Player.BlockedByProtection);Assert.Null(t.Player.MoveRecoil);Assert.Equal(73,s.PlayerHp);Assert.Equal(21u,r.Capture().Counter);
        s=Single(Mon(1,MoveId.DoubleEdge,SpeciesId.Treecko),Mon(2,MoveId.Withdraw,SpeciesId.Duskull));r=new(1);t=s.ResolveTurn(MoveId.DoubleEdge,ref r,MoveId.Withdraw);Assert.Null(t.Player.MoveRecoil);Assert.Equal(0u,t.Player.Damage!.Value.Damage);Assert.Equal(73,s.PlayerHp);
        s=Single(Mon(1,MoveId.DoubleEdge,SpeciesId.Treecko,ability:125),Mon(2,MoveId.Withdraw));r=new(1);var before=r.Capture();Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(MoveId.DoubleEdge,ref r,MoveId.Withdraw));Assert.Equal(before,r.Capture());Assert.Equal(15,s.PlayerPp[MoveId.DoubleEdge]);
    }
}

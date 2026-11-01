using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class Nonlethal067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move,SpeciesId species=SpeciesId.Mudkip,ushort? hp=null,ushort ability=0)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,[(MoveId)a.Moves[0].MoveId],[(MoveId)b.Moves[0].MoveId]);s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(MoveId.FalseSwipe,1)][InlineData(MoveId.FalseSwipe,10)][InlineData(MoveId.FalseSwipe,79)][InlineData(MoveId.HoldBack,1)][InlineData(MoveId.HoldBack,10)][InlineData(MoveId.HoldBack,79)]
    public void SourceNonlethalDamageUsesTheCommonLethalBoundaryAndPp(MoveId move,ushort hp)
    {
        var s=Single(Mon(1,move,SpeciesId.Treecko),Mon(2,MoveId.Withdraw,hp:hp));var rng=new Sfc32Random(1);var turn=s.ResolveTurn(move,ref rng,MoveId.Withdraw);
        Assert.Equal(39,s.PlayerPp[move]);Assert.Equal(BattleStatus.AwaitingAction,s.Status);Assert.True(s.OpponentHp>=1);Assert.Equal(hp<=10,turn.Player.Survival?.MovePreventedKo??false);Assert.Equal(hp<=10?24u:23u,rng.Capture().Counter);
        if(hp<=10){Assert.Equal(1,s.OpponentHp);Assert.False(turn.Player.Survival!.Sturdy);Assert.False(turn.Player.Survival.Endured);Assert.Equal(hp-1,(int)turn.Player.Damage!.Value.Damage);}
        else Assert.True(s.OpponentHp<79);
    }
    [Fact] public void MoveSurvivalPrecedesSturdyWhileEndureHasFirstPrecedence()
    {
        var rng=new Sfc32Random(1);var a=SourceDamagePhaseRules067.AdjustLethal(100,73,73,5,ref rng,movePreventsKo:true)!;Assert.True(a.MovePreventedKo);Assert.False(a.Sturdy);Assert.Equal(72u,a.Adjusted);
        a=SourceDamagePhaseRules067.AdjustLethal(100,73,73,5,ref rng,endured:true,movePreventsKo:true)!;Assert.True(a.Endured);Assert.False(a.MovePreventedKo);Assert.False(a.Sturdy);
    }
    [Fact] public void ZeroHpLossStillTriggersStaminaAndProtectStopsTheMoveBeforeLethalRng()
    {
        var s=Single(Mon(1,MoveId.FalseSwipe,SpeciesId.Treecko),Mon(2,MoveId.Withdraw,hp:1,ability:192));var rng=new Sfc32Random(1);var turn=s.ResolveTurn(MoveId.FalseSwipe,ref rng,MoveId.Withdraw);Assert.Equal(1,s.OpponentHp);Assert.NotNull(turn.Player.HitStats);Assert.Equal(8,s.OpponentStages[Stat.Defense]);
        s=Single(Mon(1,MoveId.HoldBack,SpeciesId.Treecko),Mon(2,MoveId.Protect,hp:1));rng=new(1);turn=s.ResolveTurn(MoveId.HoldBack,ref rng,MoveId.Protect);Assert.True(turn.Player.BlockedByProtection);Assert.Null(turn.Player.Survival);Assert.Null(turn.Player.Accuracy);Assert.Equal(21u,rng.Capture().Counter);Assert.Equal(39,s.PlayerPp[MoveId.HoldBack]);
    }
    [Fact] public void GhostImmunitySkipsDamageAndUnreviewedScrappyRejectsBeforeCommit()
    {
        var s=Single(Mon(1,MoveId.FalseSwipe,SpeciesId.Treecko),Mon(2,MoveId.Withdraw,SpeciesId.Duskull,1));var rng=new Sfc32Random(1);var turn=s.ResolveTurn(MoveId.FalseSwipe,ref rng,MoveId.Withdraw);Assert.Null(turn.Player.Survival);Assert.Equal(0u,turn.Player.Damage!.Value.Damage);Assert.Equal(0,turn.Player.Damage.Value.TypeMultiplier);Assert.Equal(1,s.OpponentHp);Assert.Equal(21u,rng.Capture().Counter);
        s=Single(Mon(1,MoveId.FalseSwipe,SpeciesId.Treecko,ability:113),Mon(2,MoveId.Withdraw,SpeciesId.Duskull,1));rng=new(1);var before=rng.Capture();Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(MoveId.FalseSwipe,ref rng,MoveId.Withdraw));Assert.Equal(before,rng.Capture());Assert.Equal(40,s.PlayerPp[MoveId.FalseSwipe]);
    }
}

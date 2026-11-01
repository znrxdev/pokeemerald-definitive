using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class ScaleShot067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,ItemId? item=null,ushort? hp=null,SpeciesId species=SpeciesId.Mudkip,byte level=30)
        =>PartyPokemon.Create(id,new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item,currentHp:hp);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(0,5,7)][InlineData(86,4,8)][InlineData(126,7,5)]
    public void SelfStageChangesHappenOnceAfterAllStrikesWithSharedSimpleContrary(ushort ability,byte defense,byte speed)
    {
        var s=Single(Mon(1,MoveId.ScaleShot,ability,species:SpeciesId.Treecko),Mon(2));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.ScaleShot,ref r,MoveId.Withdraw);
        Assert.True(t.Player.Hit);Assert.Equal(4,t.Player.FixedStrikes!.Applied);Assert.Equal(defense,s.PlayerStages[Stat.Defense]);Assert.Equal(speed,s.PlayerStages[Stat.Speed]);Assert.Equal(2,t.Player.MoveEndStats!.Changes.Count);Assert.All(t.Player.FixedStrikes.Strikes,h=>Assert.Null(h.Result.MoveEndStats));Assert.Equal(19,s.PlayerPp[MoveId.ScaleShot]);
    }
    [Theory][InlineData(0,6,7)][InlineData(86,6,8)][InlineData(126,7,6)][InlineData(103,5,7)]
    public void WhiteHerbRestoresOnlyAfterSelfStatPhaseAndKlutzDoesNotConsume(ushort ability,byte defense,byte speed)
    {
        var s=Single(Mon(1,MoveId.ScaleShot,ability,ItemId.WhiteHerb,species:SpeciesId.Treecko),Mon(2));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.ScaleShot,ref r,MoveId.Withdraw);
        Assert.Equal(defense,s.PlayerStages[Stat.Defense]);Assert.Equal(speed,s.PlayerStages[Stat.Speed]);if(ability==103){Assert.Equal(ItemId.WhiteHerb,s.PlayerHeldItem);Assert.Null(t.Player.StatItems);}else{Assert.Null(s.PlayerHeldItem);var e=Assert.Single(t.Player.StatItems!);Assert.Equal("MoveEnd",e.Timing);Assert.Equal(ability==126?Stat.Speed:Stat.Defense,Assert.Single(e.Changes).Stat);}
    }
    [Fact] public void MissDoesNotChangeStatsOrConsumeHerbAndImmunityDoesNotDrawCount()
    {
        var s=Single(Mon(1,MoveId.ScaleShot,item:ItemId.WhiteHerb,species:SpeciesId.Treecko),Mon(2));s.OpponentAccuracyStages[AccuracyStat.Evasion]=12;var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.ScaleShot,ref r,MoveId.Withdraw);Assert.False(t.Player.Hit);Assert.Null(t.Player.MoveEndStats);Assert.Equal(6,s.PlayerStages[Stat.Defense]);Assert.Equal(ItemId.WhiteHerb,s.PlayerHeldItem);
        s=Single(Mon(1,MoveId.ScaleShot,species:SpeciesId.Treecko),Mon(2,species:SpeciesId.Ralts));r=new(1);t=s.ResolveTurn(MoveId.ScaleShot,ref r,MoveId.Withdraw);Assert.Null(t.Player.StrikeCount);Assert.Null(t.Player.MoveEndStats);Assert.Equal(0u,t.Player.Damage!.Value.Damage);
    }
    [Fact] public void TargetFaintedOnFirstHitStillAllowsOneSelfPhase()
    {
        var s=Single(Mon(1,MoveId.ScaleShot,species:SpeciesId.Treecko),Mon(2,hp:1));var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.ScaleShot,ref r,MoveId.Withdraw);Assert.Single(t.Player.FixedStrikes!.Strikes);Assert.Equal(BattleStatus.Won,t.Status);Assert.Equal(5,s.PlayerStages[Stat.Defense]);Assert.Equal(7,s.PlayerStages[Stat.Speed]);Assert.Equal(2,t.Player.MoveEndStats!.Changes.Count);
    }
    [Fact] public void StagesClampAndUserFaintedBeforeActionHasNoPostMoveEffect()
    {
        var s=Single(Mon(1,MoveId.ScaleShot,species:SpeciesId.Treecko),Mon(2));s.PlayerStages[Stat.Defense]=0;s.PlayerStages[Stat.Speed]=12;var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.ScaleShot,ref r,MoveId.Withdraw);Assert.All(t.Player.MoveEndStats!.Changes,c=>Assert.Equal(SecondaryEffectFailure.StageAtLimit,c.Failure));
        s=Single(Mon(1,MoveId.ScaleShot,hp:1,species:SpeciesId.Treecko),Mon(2,MoveId.QuickAttack));r=new(1);t=s.ResolveTurn(MoveId.ScaleShot,ref r,MoveId.QuickAttack);Assert.Equal(BattleStatus.Lost,t.Status);Assert.Null(t.Player.MoveEndStats);Assert.Equal(20,s.PlayerPp[MoveId.ScaleShot]);
    }
    [Fact] public void SelfStatChangeIgnoresOpponentOnlyClearAmuletAndAffectsNextTurnOrder()
    {
        var s=Single(Mon(1,MoveId.ScaleShot,item:ItemId.ClearAmulet),Mon(2,species:SpeciesId.Treecko));var r=new Sfc32Random(3);var t=s.ResolveTurn(MoveId.ScaleShot,ref r,MoveId.Withdraw);Assert.True(t.Player.Hit);Assert.Equal(5,s.PlayerStages[Stat.Defense]);Assert.Equal(7,s.PlayerStages[Stat.Speed]);Assert.Equal(ItemId.ClearAmulet,s.PlayerHeldItem);
        // Mudkip38 ->57 at+1; Treecko56. No pending action of an already acted
        // self can be reordered; the shared speed resolver uses this next turn.
        Assert.True(ActionOrderResolver.PlayerFirst(0,0,ActionOrderResolver.EffectiveSpeed(s.Player.CalculateStats().Speed,s.PlayerStages[Stat.Speed],false),s.Opponent.CalculateStats().Speed,0));
    }
}

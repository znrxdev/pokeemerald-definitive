using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class Endure067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move,ushort? hp=null,ushort ability=0,SpeciesId species=SpeciesId.Mudkip,ItemId? item=null,MoveId? second=null)
    {
        var moves=second is{} other?new[]{move,other}:new[]{move};return PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),moves.Select(m=>new MoveState((int)m,MoveCatalog.Get(m).Pp,MoveCatalog.Get(m).Pp)),currentHp:hp,heldItem:item);
    }
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(10,1,true,24)][InlineData(73,56,false,23)]
    public void EndureOnlyDrawsAndAdjustsAtTheSharedLethalBoundary(ushort hp,ushort remaining,bool lethal,uint counter)
    {
        var s=Single(Mon(1,MoveId.Endure,hp,species:SpeciesId.Treecko),Mon(2,MoveId.Tackle));var rng=new Sfc32Random(1);var turn=s.ResolveTurn(MoveId.Endure,ref rng,MoveId.Tackle);
        Assert.True(turn.Player.Protection!.Success);Assert.Equal(ProtectionMethod067.Endure,turn.Player.Protection.Method);Assert.False(turn.Opponent.BlockedByProtection);Assert.Equal(remaining,s.PlayerHp);Assert.Equal(lethal,turn.Opponent.Survival?.Endured??false);Assert.Equal(counter,rng.Capture().Counter);Assert.Equal(9,s.PlayerPp[MoveId.Endure]);Assert.False(s.PlayerVolatile.Endured);
    }
    [Theory][InlineData(MoveId.DoubleKick,2)][InlineData(MoveId.SurgingStrikes,3)]
    public void EveryStrikeAtOneHpRemainsAHitAndKeepsItsOwnLethalSample(MoveId attack,int count)
    {
        var s=Single(Mon(1,MoveId.Endure,1,species:SpeciesId.Treecko),Mon(2,attack));var rng=new Sfc32Random(1);var turn=s.ResolveTurn(MoveId.Endure,ref rng,attack);var sequence=turn.Opponent.FixedStrikes!;
        Assert.Equal(count,sequence.Applied);Assert.Equal(0,sequence.HpDamage);Assert.Equal("Completed",sequence.StopReason);Assert.Equal(1,s.PlayerHp);Assert.All(sequence.Strikes,h=>{Assert.True(h.Result.Hit);Assert.True(h.Result.Survival!.Endured);Assert.Equal(0u,h.Result.Damage!.Value.Damage);Assert.Equal(1,h.TargetHpAfter);});Assert.Equal(27u,rng.Capture().Counter);
    }
    [Theory][InlineData(192,MoveId.DoubleKick,8,6)][InlineData(195,MoveId.SurgingStrikes,12,6)][InlineData(133,MoveId.DoubleKick,4,10)]
    public void ZeroHpLossRetainsSuccessfulHitStatAbilityEligibility(ushort ability,MoveId attack,int defense,int speed)
    {
        var s=Single(Mon(1,MoveId.Endure,1,ability,SpeciesId.Treecko),Mon(2,attack));var rng=new Sfc32Random(1);var turn=s.ResolveTurn(MoveId.Endure,ref rng,attack);
        Assert.Equal(1,s.PlayerHp);Assert.Equal(defense,s.PlayerStages[Stat.Defense]);Assert.Equal(speed,s.PlayerStages[Stat.Speed]);Assert.Equal(turn.Opponent.FixedStrikes!.Applied,turn.Opponent.HitStats!.Count);
    }
    [Fact] public void ZeroHpPhysicalHitStillRunsWeakArmorThenItsWhiteHerb()
    {
        var s=Single(Mon(1,MoveId.Endure,1,133,SpeciesId.Treecko,ItemId.WhiteHerb),Mon(2,MoveId.DoubleKick));var rng=new Sfc32Random(1);var turn=s.ResolveTurn(MoveId.Endure,ref rng,MoveId.DoubleKick);
        Assert.Equal(5,s.PlayerStages[Stat.Defense]);Assert.Equal(10,s.PlayerStages[Stat.Speed]);Assert.Null(s.PlayerHeldItem);Assert.Equal("AfterHit",Assert.Single(turn.Opponent.StatItems!).Timing);
    }
    [Fact] public void ZeroHpContactHitStillRetaliatesAndScaleShotStillHasItsOnceOnlyStats()
    {
        var s=Single(Mon(1,MoveId.Endure,1,24,SpeciesId.Treecko),Mon(2,MoveId.DoubleKick));var rng=new Sfc32Random(1);var turn=s.ResolveTurn(MoveId.Endure,ref rng,MoveId.DoubleKick);Assert.Equal(61,s.OpponentHp);Assert.Equal(2,turn.Opponent.ContactReactions!.Count);
        s=Single(Mon(1,MoveId.Endure,1,species:SpeciesId.Treecko),Mon(2,MoveId.ScaleShot));rng=new(1);turn=s.ResolveTurn(MoveId.Endure,ref rng,MoveId.ScaleShot);Assert.NotNull(turn.Opponent.MoveEndStats);Assert.Equal(5,s.OpponentStages[Stat.Defense]);Assert.Equal(7,s.OpponentStages[Stat.Speed]);Assert.Equal(0,turn.Opponent.FixedStrikes!.HpDamage);
    }
    [Fact] public void EndureDoesNotPreventPoisonResidualOrAStatMove()
    {
        var poisoned=Mon(1,MoveId.Endure,10,species:SpeciesId.Treecko) with{Status=new(PrimaryStatusCondition.Poison)};var s=Single(poisoned,Mon(2,MoveId.Tackle));var rng=new Sfc32Random(1);var turn=s.ResolveTurn(MoveId.Endure,ref rng,MoveId.Tackle);Assert.True(turn.Opponent.Survival!.Endured);Assert.Equal(0,s.PlayerHp);Assert.Equal(BattleStatus.Lost,s.Status);
        s=Single(Mon(1,MoveId.Endure,10,species:SpeciesId.Treecko),Mon(2,MoveId.Growl));rng=new(1);s.ResolveTurn(MoveId.Endure,ref rng,MoveId.Growl);Assert.Equal(5,s.PlayerStages[Stat.Attack]);
    }
    [Fact] public void ZeroHpAdditionalPoisonStillAppliesBeforeResidualFaintCleanup()
    {
        var s=Single(Mon(1,MoveId.Endure,1,species:SpeciesId.Treecko),Mon(2,MoveId.Twineedle));var rng=new Sfc32Random(3);var turn=s.ResolveTurn(MoveId.Endure,ref rng,MoveId.Twineedle);
        Assert.Equal(0,turn.Opponent.FixedStrikes!.HpDamage);Assert.Equal(2,turn.Opponent.FixedStrikes.Applied);Assert.True(turn.Opponent.SecondaryEffects![0].Applied);Assert.Equal(BattleStatus.Lost,s.Status);Assert.Equal(PrimaryStatusCondition.None,s.PlayerStatus.Condition);Assert.Equal(29u,rng.Capture().Counter);
    }
    [Fact] public void EndurePrecedesSturdyAndExpiresBeforeTheNextTurn()
    {
        var rng=new Sfc32Random(1);var adjusted=SourceDamagePhaseRules067.AdjustLethal(100,73,73,5,ref rng,endured:true)!;Assert.True(adjusted.Endured);Assert.False(adjusted.Sturdy);Assert.Equal(72u,adjusted.Adjusted);Assert.Equal(adjusted.Before.Counter+1,adjusted.After.Counter);
        var s=Single(Mon(1,MoveId.Endure,1,species:SpeciesId.Treecko,second:MoveId.Withdraw),Mon(2,MoveId.Tackle));rng=new(1);s.ResolveTurn(MoveId.Endure,ref rng,MoveId.Tackle);var next=s.ResolveTurn(MoveId.Withdraw,ref rng,MoveId.Tackle);Assert.False(next.Opponent.Survival!.Endured);Assert.Equal(BattleStatus.Lost,s.Status);
    }
}

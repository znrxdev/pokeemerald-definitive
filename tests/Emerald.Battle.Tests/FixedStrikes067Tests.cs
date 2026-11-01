using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class FixedStrikes067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,ushort? hp=null,SpeciesId species=SpeciesId.Mudkip,byte level=30,ItemId? item=null)
        =>PartyPokemon.Create(id,new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item,currentHp:hp);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(MoveId.DoubleKick,2)][InlineData(MoveId.Bonemerang,2)][InlineData(MoveId.DoubleHit,2)][InlineData(MoveId.DualChop,2)][InlineData(MoveId.GearGrind,2)][InlineData(MoveId.DualWingbeat,2)][InlineData(MoveId.SurgingStrikes,3)][InlineData(MoveId.TripleDive,3)][InlineData(MoveId.TwinBeam,2)][InlineData(MoveId.TachyonCutter,2)]
    public void FixedStrikesSpendPpOnceAndUseOneAccuracyBoundary(MoveId move,int count)
    {
        var s=Single(Mon(1,move,99),Mon(2,ability:46));var rng=new Sfc32Random(1);var t=s.ResolveTurn(move,ref rng,MoveId.Withdraw);var hits=t.Player.FixedStrikes!;
        Assert.Equal(count,hits.Applied);Assert.Equal("Completed",hits.StopReason);Assert.Equal(MoveCatalog.Get(move).Pp-2,s.PlayerPp[move]);Assert.Null(t.Player.Damage);Assert.Equal(hits.Strikes.Sum(h=>h.TargetHpBefore-h.TargetHpAfter),hits.HpDamage);
        Assert.All(hits.Strikes,h=>Assert.NotNull(h.Result.Damage));Assert.Equal(count,SourceFixedStrikes067.Count(move));
        Assert.Equal(hits.Strikes[0].Before.Counter,t.Player.Accuracy!.Value.RandomState.Counter);
        for(int i=1;i<count;i++)Assert.Equal(hits.Strikes[i-1].After,hits.Strikes[i].Before);
    }
    [Fact] public void PerStrikeRngDoesNotRepeatAccuracyPpOrActionSelection()
    {
        var s=Single(Mon(1,MoveId.DoubleKick,species:SpeciesId.Treecko),Mon(2));var rng=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleKick,ref rng,MoveId.Withdraw);var hits=t.Player.FixedStrikes!;
        Assert.Equal(25u,rng.Capture().Counter);Assert.Equal(2,hits.Applied);Assert.All(hits.Strikes,h=>Assert.Equal(h.Before.Counter+2,h.After.Counter));Assert.Equal(29,s.PlayerPp[MoveId.DoubleKick]);Assert.Equal(hits.HpDamage,79-s.OpponentHp);
    }
    [Fact] public void AlwaysCriticalRollsDamagePerStrikeAndArmorSuppressesCritical()
    {
        foreach(ushort ability in new ushort[]{0,4})
        {
            var s=Single(Mon(1,MoveId.SurgingStrikes,species:SpeciesId.Treecko),Mon(2,ability:ability));var rng=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.SurgingStrikes,ref rng,MoveId.Withdraw);
            Assert.All(t.Player.FixedStrikes!.Strikes,h=>{Assert.Equal(ability==0,h.Result.Critical!.Value.IsCritical);Assert.Equal(h.Before.Counter+1,h.After.Counter);});
        }
    }
    [Fact] public void SturdyOnlyProtectsAtFullHpAndSecondStrikeCanFaint()
    {
        var s=Single(Mon(1,MoveId.DoubleKick,species:SpeciesId.Treecko,level:100),Mon(2,ability:5,level:5));var rng=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleKick,ref rng,MoveId.Withdraw);var hits=t.Player.FixedStrikes!;
        Assert.Equal(2,hits.Applied);Assert.Equal(1,hits.Strikes[0].TargetHpAfter);Assert.True(hits.Strikes[0].Result.Survival!.Sturdy);Assert.False(hits.Strikes[1].Result.Survival!.Sturdy);Assert.Equal(0,s.OpponentHp);Assert.Equal(BattleStatus.Won,t.Status);
    }
    [Fact] public void TargetFaintStopsBeforeUnusedCriticalDamageAndDoesNotRetargetPartner()
    {
        var s=new BattleState(new[]{Mon(1,MoveId.DoubleKick,species:SpeciesId.Treecko),Mon(2,hp:1),Mon(3),Mon(4)});var rng=new Sfc32Random(1);var t=s.ResolveDoublesTurn([new(0,MoveId.DoubleKick,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng);var hit=t.Actions.Single(a=>a.Actor==0).Result.FixedStrikes!;
        Assert.Equal(1,hit.Applied);Assert.Equal("TargetFainted",hit.StopReason);Assert.Equal(79,t.Participants[3].Member.CurrentHp);Assert.Equal(29,t.Participants[0].Member.Moves[0].CurrentPp);
    }
    [Fact] public void ContactRetaliationRunsPerHitAndUserFaintStops()
    {
        foreach(ushort hp in new ushort[]{9,73})
        {
            var s=Single(Mon(1,MoveId.DoubleKick,hp:hp,species:SpeciesId.Treecko),Mon(2,ability:24));var rng=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleKick,ref rng,MoveId.Withdraw);var result=t.Player;
            Assert.Equal(hp==9?1:2,result.FixedStrikes!.Applied);Assert.Equal(result.FixedStrikes.Applied,result.ContactReactions!.Count);Assert.Equal(hp==9?0:55,s.PlayerHp);
        }
    }
    [Fact] public void StaticEarlyChanceRunsPerStrikeWithoutAThirdMoveEndDraw()
    {
        var s=Single(Mon(1,MoveId.DoubleKick,species:SpeciesId.Treecko),Mon(2,ability:9));var rng=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.DoubleKick,ref rng,MoveId.Withdraw);var hit=t.Player.FixedStrikes!;
        Assert.Equal(2,t.Player.ContactReactions!.Count);Assert.All(hit.Strikes,h=>Assert.Equal(h.Before.Counter+3,h.After.Counter));Assert.Equal(28u,rng.Capture().Counter); // Static also draws on the foe's own Withdraw move-end.
    }
    [Theory][InlineData(130)][InlineData(185)][InlineData(256)]
    public void UnreviewedReactionsRejectAtomically(ushort ability)
    {
        var s=Single(Mon(1,MoveId.DoubleKick),Mon(2,ability:ability));var rng=new Sfc32Random(1);var before=rng.Capture();var snapshot=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(MoveId.DoubleKick,ref rng,MoveId.Withdraw));Assert.Equal(before,rng.Capture());Assert.Equal(snapshot,JsonSerializer.Serialize(s.ParticipantSnapshots()));
    }
}

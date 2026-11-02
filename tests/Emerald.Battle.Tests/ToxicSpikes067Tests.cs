using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class ToxicSpikes067Tests
{
    private static PartyPokemon Mon(uint id,ushort ability=0,ItemId? item=null,SpeciesId species=SpeciesId.Mudkip,ushort? hp=null)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)MoveId.ToxicSpikes,20,20),new((int)MoveId.StealthRock,20,20),new((int)MoveId.Withdraw,40,40)],heldItem:item,currentHp:hp);
    private static BattleState Field(int layers=1)
    {
        var a=Mon(1);var b=Mon(2);var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),[MoveId.Withdraw]);s.SwitchPlayer(a);s.SwitchOpponent(b);var rng=new Sfc32Random(40);
        for(int i=0;i<layers;i++)s.ResolveTurn(MoveId.ToxicSpikes,ref rng,MoveId.Withdraw);return s;
    }
    [Theory] [InlineData(1,PrimaryStatusCondition.Poison)] [InlineData(2,PrimaryStatusCondition.ToxicPoison)]
    public void LayersApplySharedPersistentStatusWithNoEntryRng(int layers,PrimaryStatusCondition expected)
    {
        var s=Field(layers);var rng=new Sfc32Random(40);var before=rng.Capture();s.SwitchOpponent(Mon(3));var entry=s.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(expected,s.OpponentPersistentStatus.Condition);Assert.Equal(0,s.OpponentPersistentStatus.ToxicCounter);Assert.Equal(before,rng.Capture());Assert.True(Assert.Single(entry.Hazards!).StatusEffect!.Value.Applied);Assert.Equal(s.Opponent.CalculateStats().Hp,s.OpponentHp);
    }
    [Fact] public void TwoLayerCapStillConsumesPpAndDoesNotRollAccuracy()
    {
        var s=Field(2);var rng=new Sfc32Random(40);var turn=s.ResolveTurn(MoveId.ToxicSpikes,ref rng,MoveId.Withdraw);Assert.False(turn.Player.Hazard!.Applied);Assert.Equal(2,s.ToxicSpikesLayers067(1));Assert.Equal(17,s.PlayerPp[MoveId.ToxicSpikes]);Assert.Null(turn.Player.Accuracy);
    }
    [Theory] [InlineData(0)] [InlineData(98)]
    public void GroundedPoisonAbsorbsBeforeBootsEvenWithExistingStatus(ushort ability)
    {
        var s=Field(2);s.SwitchOpponent(Mon(3,ability,ItemId.HeavyDutyBoots,SpeciesId.Gulpin) with{Status=new(PrimaryStatusCondition.Paralysis)});var rng=new Sfc32Random(40);var before=rng.Capture();var e=s.ResolveEntryEvents067(ref rng)!;
        Assert.Equal("Absorbed",Assert.Single(e.Hazards!).Reason);Assert.Equal(0,s.ToxicSpikesLayers067(1));Assert.Equal(PrimaryStatusCondition.Paralysis,s.OpponentPersistentStatus.Condition);Assert.Equal(ItemId.HeavyDutyBoots,s.OpponentHeldItem);Assert.Equal(before,rng.Capture());
        s.SwitchOpponent(Mon(4));Assert.Null(s.ResolveEntryEvents067(ref rng)!.Hazards);Assert.Equal(PrimaryStatusCondition.None,s.OpponentStatus.Condition);
    }
    [Theory] [InlineData(SpeciesId.Zubat,0)] [InlineData(SpeciesId.Gulpin,26)] [InlineData(SpeciesId.Mudkip,313)]
    public void UngroundedNeverPoisonsOrAbsorbs(SpeciesId species,ushort ability)
    {
        var s=Field();s.SwitchOpponent(Mon(3,ability,species:species));var rng=new Sfc32Random(40);Assert.Equal("Ungrounded",Assert.Single(s.ResolveEntryEvents067(ref rng)!.Hazards!).Reason);Assert.Equal(1,s.ToxicSpikesLayers067(1));Assert.Equal(PrimaryStatusCondition.None,s.OpponentStatus.Condition);
    }
    [Theory] [InlineData(17)] [InlineData(213)] [InlineData(272)]
    public void ReusesImportedOwnAbilityStatusImmunities(ushort ability)
    {
        var s=Field();s.SwitchOpponent(Mon(3,ability));var rng=new Sfc32Random(40);Assert.Equal("AbilityImmune",Assert.Single(s.ResolveEntryEvents067(ref rng)!.Hazards!).Reason);Assert.Equal(PrimaryStatusCondition.None,s.OpponentStatus.Condition);
    }
    [Fact] public void SteelExistingStatusAndActiveBootsBlockWithoutRemoval()
    {
        var s=Field(2);var rng=new Sfc32Random(40);
        foreach(var (member,reason) in new[]{(Mon(3,species:SpeciesId.Magnemite),"TypeImmune"),(Mon(4) with{Status=new PersistentStatus(PrimaryStatusCondition.Burn)},"AlreadyAffected"),(Mon(5,item:ItemId.HeavyDutyBoots),"HeavyDutyBoots")})
        {s.SwitchOpponent(member);Assert.Equal(reason,Assert.Single(s.ResolveEntryEvents067(ref rng)!.Hazards!).Reason);Assert.Equal(2,s.ToxicSpikesLayers067(1));}
        s.SwitchOpponent(Mon(6,103,ItemId.HeavyDutyBoots));Assert.Equal("Applied",Assert.Single(s.ResolveEntryEvents067(ref rng)!.Hazards!).Reason);
    }
    [Fact] public void AbsorptionRemovesOnlyToxicAndReplacementPlacementAppendsAfterRock()
    {
        var s=Field();var rng=new Sfc32Random(40);s.ResolveTurn(MoveId.StealthRock,ref rng,MoveId.Withdraw);s.SwitchOpponent(Mon(3,species:SpeciesId.Gulpin));var first=s.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(new[]{"ToxicSpikes","StealthRock"},first.Hazards!.Select(h=>h.Hazard));Assert.True(s.HasStealthRock067(1));s.ResolveTurn(MoveId.ToxicSpikes,ref rng,MoveId.Withdraw);s.SwitchOpponent(Mon(4));Assert.Equal(new[]{"StealthRock","ToxicSpikes"},s.ResolveEntryEvents067(ref rng)!.Hazards!.Select(h=>h.Hazard));
    }
    [Fact] public void LethalEarlierRockStopsPoisonAndIntimidate()
    {
        var s=Field(0);var rng=new Sfc32Random(40);s.ResolveTurn(MoveId.StealthRock,ref rng,MoveId.Withdraw);s.ResolveTurn(MoveId.ToxicSpikes,ref rng,MoveId.Withdraw);s.SwitchOpponent(Mon(3,22,hp:1));var e=s.ResolveEntryEvents067(ref rng)!;Assert.Equal("StealthRock",Assert.Single(e.Hazards!).Hazard);Assert.Equal(PrimaryStatusCondition.None,s.OpponentStatus.Condition);Assert.Empty(e.Events);
    }
    [Theory] [InlineData(257)] [InlineData(166)] [InlineData(197)]
    public void UnreviewedAlliedOrFormImmunityRejectsBeforeMutation(ushort ability)
    {
        var s=Field();var before=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.SwitchOpponent(Mon(3,ability)));Assert.Equal(before,JsonSerializer.Serialize(s.ParticipantSnapshots()));Assert.Equal(1,s.ToxicSpikesLayers067(1));
    }
    [Theory] [InlineData(98,PrimaryStatusCondition.ToxicPoison)] [InlineData(98,PrimaryStatusCondition.Burn)] [InlineData(90,PrimaryStatusCondition.ToxicPoison)] [InlineData(85,PrimaryStatusCondition.Burn)]
    public void SinglesAndDoublesShareSourceResidualAbilities(ushort ability,PrimaryStatusCondition condition)
    {
        var member=Mon(1,ability,hp:30) with{Status=new(condition,14)};var s=Field(0);s.SwitchPlayer(member);Assert.Equal(0,s.PlayerStatus.ToxicCounter);var rng=new Sfc32Random(40);s.ResolveTurn(MoveId.Withdraw,ref rng,MoveId.Withdraw);
        int max=member.MaxHp;int expected=ability==98?30:ability==90?Math.Min(max,30+Math.Max(1,max/8)):30-Math.Max(1,max/16/2);Assert.Equal(expected,s.PlayerHp);
        var d=new BattleState(new[]{member,Mon(2),Mon(3),Mon(4)});d.ResolveDoublesTurn(Enumerable.Range(0,4).Select(id=>new DoublesMoveChoice067(id,MoveId.Withdraw,id)).ToArray(),ref rng);Assert.Equal(expected,d.ParticipantSnapshots()[0].Member.CurrentHp);
        // Entry discards escalation from the previous field stay; MagicGuard
        // and PoisonHeal still advance the new toxic counter at the residual.
        if(condition==PrimaryStatusCondition.ToxicPoison){Assert.Equal(1,s.PlayerStatus.ToxicCounter);Assert.Equal(1,d.ParticipantSnapshots()[0].Member.Status.ToxicCounter);}
    }
    [Fact] public void MagicGuardCanBePoisonedAndCounterAdvancesWithoutDamage()
    {
        var s=Field(2);var rng=new Sfc32Random(40);s.SwitchOpponent(Mon(3,98));s.ResolveEntryEvents067(ref rng);Assert.Equal(PrimaryStatusCondition.ToxicPoison,s.OpponentStatus.Condition);ushort hp=s.OpponentHp;s.ResolveTurn(MoveId.Withdraw,ref rng,MoveId.Withdraw);Assert.Equal(hp,s.OpponentHp);Assert.Equal(1,s.OpponentStatus.ToxicCounter);
    }
}

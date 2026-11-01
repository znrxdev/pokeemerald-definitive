using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class StealthRock067Tests
{
    private static PartyPokemon Mon(uint id,ushort ability=0,ItemId? item=null,ushort? hp=null,SpeciesId species=SpeciesId.Mudkip)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)MoveId.StealthRock,20,20),new((int)MoveId.Spikes,20,20),new((int)MoveId.Withdraw,40,40)],heldItem:item,currentHp:hp);
    private static BattleState Single()
    {
        var a=Mon(1);var b=Mon(2);var state=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),[MoveId.Withdraw]);state.SwitchPlayer(a);state.SwitchOpponent(b);return state;
    }
    [Fact] public void PlacementCapsOnceOnOpposingSideAndFailedPlacementStillSpendsPp()
    {
        var b=Single();var rng=new Sfc32Random(40);var first=b.ResolveTurn(MoveId.StealthRock,ref rng,MoveId.Withdraw);var second=b.ResolveTurn(MoveId.StealthRock,ref rng,MoveId.Withdraw);
        Assert.True(b.HasStealthRock067(1));Assert.False(b.HasStealthRock067(0));Assert.True(first.Player.Hazard!.Applied);Assert.False(second.Player.Hazard!.Applied);Assert.Equal("StealthRock",first.Player.Hazard.Hazard);Assert.Equal(18,b.PlayerPp[MoveId.StealthRock]);Assert.Null(first.Player.Accuracy);
    }
    [Fact] public void OriginalIntegerDivisorsAndMinimumMatchIndependentVectors()
    {
        foreach(var (factor,divisor) in new[]{(.25,32),(.5,16),(1.0,8),(2.0,4),(4.0,2)})
        for(ushort hp=1;hp<=512;hp++)Assert.Equal(Math.Max(1,hp/divisor),SourceHazardRules067.RockDamage(hp,factor));
        Assert.Equal(0,SourceHazardRules067.RockDamage(100,0));
    }
    [Theory]
    [InlineData(SpeciesId.Wingull,0,2,1)]
    [InlineData(SpeciesId.Torchic,0,2,1)]
    [InlineData(SpeciesId.Combusken,0,1,1)]
    [InlineData(SpeciesId.Magnemite,26,1,2)]
    [InlineData(SpeciesId.Meditite,0,1,2)]
    [InlineData(SpeciesId.Mudkip,26,1,1)]
    public void UsesOriginalDefenderTypesAndHitsFlyingAndLevitate(SpeciesId species,ushort ability,int numerator,int denominator)
    {
        var b=Single();var rng=new Sfc32Random(40);b.ResolveTurn(MoveId.StealthRock,ref rng,MoveId.Withdraw);var entrant=Mon(3,ability,species:species);b.SwitchOpponent(entrant);var before=rng.Capture();var entry=b.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(entrant.MaxHp-Math.Max(1,entrant.MaxHp*numerator/(8*denominator)),b.OpponentHp);Assert.Equal(before,rng.Capture());Assert.Equal("Applied",Assert.Single(entry.Hazards!).Reason);Assert.Equal(20,b.OpponentPp[MoveId.StealthRock]);
    }
    [Theory]
    [InlineData(98,null,"MagicGuard")] [InlineData(0,ItemId.HeavyDutyBoots,"HeavyDutyBoots")] [InlineData(103,ItemId.HeavyDutyBoots,"Applied")]
    public void MagicGuardAndActiveBootsProtectWithoutConsumption(ushort ability,ItemId? item,string reason)
    {
        var b=Single();var rng=new Sfc32Random(40);b.ResolveTurn(MoveId.StealthRock,ref rng,MoveId.Withdraw);var entrant=Mon(3,ability,item);b.SwitchOpponent(entrant);var entry=b.ResolveEntryEvents067(ref rng)!;Assert.Equal(reason,Assert.Single(entry.Hazards!).Reason);Assert.Equal(item,b.OpponentHeldItem);Assert.Equal(reason=="Applied"?entrant.MaxHp-entrant.MaxHp/8:entrant.MaxHp,b.OpponentHp);
    }
    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void HazardQueueKeepsPlacementOrderWhenSpikesLayersIncrease(bool rockFirst)
    {
        var b=Single();var rng=new Sfc32Random(40);b.ResolveTurn(rockFirst?MoveId.StealthRock:MoveId.Spikes,ref rng,MoveId.Withdraw);b.ResolveTurn(rockFirst?MoveId.Spikes:MoveId.StealthRock,ref rng,MoveId.Withdraw);b.ResolveTurn(MoveId.Spikes,ref rng,MoveId.Withdraw);
        var entrant=Mon(3);b.SwitchOpponent(entrant);var before=rng.Capture();var entry=b.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(rockFirst?new[]{"StealthRock","Spikes"}:new[]{"Spikes","StealthRock"},entry.Hazards!.Select(h=>h.Hazard));Assert.Equal(entrant.MaxHp-entrant.MaxHp/8-entrant.MaxHp/6,b.OpponentHp);Assert.Equal(before,entry.After);Assert.Null(b.ResolveEntryEvents067(ref rng));
    }
    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void FirstLethalHazardStopsQueueIntimidateAndSturdyWithoutSurvivalRandom(bool rockFirst)
    {
        var b=Single();var rng=new Sfc32Random(40);b.ResolveTurn(rockFirst?MoveId.StealthRock:MoveId.Spikes,ref rng,MoveId.Withdraw);b.ResolveTurn(rockFirst?MoveId.Spikes:MoveId.StealthRock,ref rng,MoveId.Withdraw);b.SwitchOpponent(Mon(3,22,hp:1));var before=rng.Capture();var entry=b.ResolveEntryEvents067(ref rng)!;
        Assert.Equal(rockFirst?"StealthRock":"Spikes",Assert.Single(entry.Hazards!).Hazard);Assert.Empty(entry.Events);Assert.Equal(0,b.OpponentHp);Assert.Equal(before,rng.Capture());Assert.Equal(BattleStatus.Won,b.Status);
    }
    [Fact] public void FourActiveFieldPlacementPaysBothPressureOpponentsOnlyOnce()
    {
        var b=new BattleState(new[]{Mon(1),Mon(2,46),Mon(3),Mon(4,46)});var rng=new Sfc32Random(40);var turn=b.ResolveDoublesTurn([new(0,MoveId.StealthRock,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng);
        Assert.Equal(17,turn.Participants[0].Member.Moves[0].CurrentPp);Assert.True(b.HasStealthRock067(1));Assert.Equal(4,turn.Actions.Count);Assert.Single(turn.Actions,a=>a.Result.Hazard is not null);
    }
    [Theory]
    [InlineData(156)] [InlineData(256)]
    public void ReflectionOrSuppressionRejectsBeforeAnyChoiceMutation(ushort ability)
    {
        var b=new BattleState(new[]{Mon(1),Mon(2,ability),Mon(3),Mon(4)});var rng=new Sfc32Random(40);var before=rng.Capture();var snapshot=JsonSerializer.Serialize(b.ParticipantSnapshots());
        Assert.Throws<NotSupportedException>(()=>b.ResolveDoublesTurn([new(0,MoveId.StealthRock,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng));Assert.Equal(before,rng.Capture());Assert.Equal(snapshot,JsonSerializer.Serialize(b.ParticipantSnapshots()));Assert.False(b.HasStealthRock067(1));
    }
}

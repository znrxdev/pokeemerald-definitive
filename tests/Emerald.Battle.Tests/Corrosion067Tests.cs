using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class Corrosion067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,SpeciesId species=SpeciesId.Mudkip,ItemId? item=null)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item);
    private static BattleState Single(PartyPokemon a,PartyPokemon b)
    {var s=new BattleState(a.Pokemon,b.Pokemon,a.Moves.Select(m=>(MoveId)m.MoveId),b.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(a);s.SwitchOpponent(b);return s;}
    [Theory][InlineData(MoveId.Toxic,SpeciesId.Gulpin)][InlineData(MoveId.Toxic,SpeciesId.Magnemite)][InlineData(MoveId.PoisonPowder,SpeciesId.Gulpin)][InlineData(MoveId.PoisonPowder,SpeciesId.Magnemite)]
    public void PrimaryCorrosionBypassesPoisonTypeEligibilityOnly(MoveId move,SpeciesId species)
    {
        var s=Single(Mon(1,move,212),Mon(2,species:species));var control=Single(Mon(1,move),Mon(2));var hit=s.UseMove(move,new Sfc32Random(1));var expected=control.UseMove(move,new Sfc32Random(1));Assert.True(s.LastStatusEffect!.Value.Applied);Assert.Equal(expected.RandomState,hit.RandomState);Assert.Equal(control.PlayerPp[move],s.PlayerPp[move]);
        var ordinary=Single(Mon(1,move),Mon(2,species:species));ordinary.UseMove(move,new Sfc32Random(1));Assert.Equal(StatusApplicationFailure.TypeImmune,ordinary.LastStatusEffect!.Value.Failure);
    }
    [Theory][InlineData(17)][InlineData(213)][InlineData(272)]
    public void DefensiveStatusAbilitiesStillBlockCorrosion(ushort ability)
    {
        var s=Single(Mon(1,MoveId.Toxic,212),Mon(2,ability:ability,species:SpeciesId.Gulpin));s.UseMove(MoveId.Toxic,new Sfc32Random(1));Assert.Equal(StatusApplicationFailure.AbilityImmune,s.LastStatusEffect!.Value.Failure);Assert.Equal(PrimaryStatusCondition.None,s.OpponentStatus.Condition);
    }
    [Fact] public void AdditionalPoisonSharesCorrosionButPoisonDamageCannotHitSteel()
    {
        for(uint seed=0;seed<128;seed++)
        {
            var s=Single(Mon(1,MoveId.PoisonSting,212),Mon(2,species:SpeciesId.Gulpin));s.UseMove(MoveId.PoisonSting,new Sfc32Random(seed));if(s.OpponentStatus.Condition!=PrimaryStatusCondition.Poison)continue;
            Assert.True(s.LastSecondaryEffects.Single().Applied);var steel=Single(Mon(1,MoveId.PoisonSting,212),Mon(2,species:SpeciesId.Magnemite));var rng=new Sfc32Random(seed);var hit=steel.UseMove(MoveId.PoisonSting,rng);Assert.Equal(0u,hit.Damage);Assert.Equal(rng.State,hit.RandomState);Assert.Equal(PrimaryStatusCondition.None,steel.OpponentStatus.Condition);return;
        }
        Assert.Fail("No seeded additional poison");
    }
    [Fact] public void SynchronizeUsesItsOwnAbilityRatherThanInheritingCorrosion()
    {
        var s=Single(Mon(1,MoveId.Toxic,212,SpeciesId.Gulpin),Mon(2,ability:28,species:SpeciesId.Gulpin));var rng=new Sfc32Random(1);var turn=s.ResolveTurn(MoveId.Toxic,ref rng,MoveId.Withdraw);var e=Assert.Single(turn.Player.SynchronizeReactions!);Assert.Equal(StatusApplicationFailure.TypeImmune,e.Result.Failure);Assert.Equal(e.Before,e.After);Assert.Equal(PrimaryStatusCondition.None,s.PlayerStatus.Condition);Assert.Equal(PrimaryStatusCondition.ToxicPoison,s.OpponentStatus.Condition);
        var control=Single(Mon(1,MoveId.Toxic,212,SpeciesId.Gulpin),Mon(2,species:SpeciesId.Gulpin));var other=new Sfc32Random(1);control.ResolveTurn(MoveId.Toxic,ref other,MoveId.Withdraw);Assert.Equal(other.Capture(),rng.Capture());
    }
    [Fact] public void ContactPoisonDoesNotInheritTheVictimsCorrosion()
    {
        for(uint seed=0;seed<128;seed++)
        {
            var s=Single(Mon(1,MoveId.Tackle,212,SpeciesId.Gulpin),Mon(2,ability:38));var t=s.ResolveTurn(MoveId.Tackle,new Sfc32Random(seed),MoveId.Withdraw);var e=t.Player.ContactReactions?.Single();if(e?.Reason!="TypeImmune")continue;Assert.Equal(PrimaryStatusCondition.None,s.PlayerStatus.Condition);return;
        }
        Assert.Fail("No seeded PoisonPoint eligibility check");
    }
    [Fact] public void PoisonEligibilityKeepsNativeFailurePrecedenceAndExistingCounter()
    {
        var s=new BattleStatusState();s.Restore(new(PrimaryStatusCondition.Burn));Assert.Equal(StatusApplicationFailure.TypeImmune,s.CheckApplication(PrimaryStatusCondition.Poison,PokemonType.Poison,abilityImmune:true));Assert.Equal(StatusApplicationFailure.AbilityImmune,s.CheckApplication(PrimaryStatusCondition.Poison,PokemonType.Poison,abilityImmune:true,bypassPoisonType:true));Assert.Equal(StatusApplicationFailure.AlreadyAffected,s.CheckApplication(PrimaryStatusCondition.Poison,PokemonType.Poison,bypassPoisonType:true));
        s.Restore(new(PrimaryStatusCondition.ToxicPoison,9));Assert.Equal(StatusApplicationFailure.AlreadyAffected,s.TryApply(PrimaryStatusCondition.Poison,PokemonType.Poison,abilityImmune:true,bypassPoisonType:true).Failure);Assert.Equal(9,s.ToxicCounter);Assert.False(SourceSecondaryRules067.BypassesPoisonType(212,PrimaryStatusCondition.Burn));
    }
    [Theory][InlineData(197)][InlineData(256)]
    public void UnreviewedFormeOrSuppressionRejectsBeforeCommit(ushort ability)
    {
        var s=new BattleState(new[]{Mon(1,MoveId.PoisonSting,212),Mon(2),Mon(3),Mon(4,ability:ability)});var rng=new Sfc32Random(7);var before=rng.Capture();var json=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.ResolveDoublesTurn([new(0,MoveId.PoisonSting,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng));Assert.Equal(before,rng.Capture());Assert.Equal(json,JsonSerializer.Serialize(s.ParticipantSnapshots()));
    }
}

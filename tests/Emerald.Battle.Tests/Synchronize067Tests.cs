using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class Synchronize067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,SpeciesId species=SpeciesId.Treecko,ushort? hp=null,ItemId? item=null)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:hp,heldItem:item);
    private static BattleState Single(PartyPokemon user,PartyPokemon target)
    {var s=new BattleState(user.Pokemon,target.Pokemon,user.Moves.Select(m=>(MoveId)m.MoveId),target.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(user);s.SwitchOpponent(target);return s;}
    [Theory][InlineData(MoveId.PoisonPowder,PrimaryStatusCondition.Poison)][InlineData(MoveId.Toxic,PrimaryStatusCondition.ToxicPoison)][InlineData(MoveId.ThunderWave,PrimaryStatusCondition.Paralysis)]
    public void PrimaryStatusReflectsOneHopWithOriginalToxicAndNoReflectionDraw(MoveId move,PrimaryStatusCondition condition)
    {
        for(uint seed=0;seed<128;seed++)
        {
            var user=Mon(1,move,28);var target=Mon(2,ability:28,species:SpeciesId.Mudkip);var s=Single(user,target);var rng=new Sfc32Random(seed);var turn=s.ResolveTurn(move,ref rng,MoveId.Withdraw);if(turn.Player.StatusEffect?.Applied!=true)continue;
            var e=Assert.Single(turn.Player.SynchronizeReactions!);Assert.Equal((1,0),(e.Actor,e.Target));Assert.Equal(condition,e.Condition);Assert.True(e.Result.Applied);Assert.Equal("Primary",e.Origin);Assert.Equal(e.Before,e.After);Assert.Equal(condition,s.PlayerStatus.Condition);Assert.Equal(condition,s.OpponentStatus.Condition);
            var control=Single(user,target with{Pokemon=target.Pokemon with{AbilityId=0}});var other=new Sfc32Random(seed);control.ResolveTurn(move,ref other,MoveId.Withdraw);Assert.Equal(other.Capture(),rng.Capture());return;
        }
        Assert.Fail("No deterministic primary status success");
    }
    [Theory][InlineData(MoveId.FirePunch,PrimaryStatusCondition.Burn)][InlineData(MoveId.PoisonSting,PrimaryStatusCondition.Poison)][InlineData(MoveId.Lick,PrimaryStatusCondition.Paralysis)]
    public void AdditionalStatusUsesSameReactionBoundary(MoveId move,PrimaryStatusCondition condition)
    {
        for(uint seed=0;seed<256;seed++)
        {
            var s=Single(Mon(1,move),Mon(2,ability:28,species:SpeciesId.Mudkip));var rng=new Sfc32Random(seed);var t=s.ResolveTurn(move,ref rng,MoveId.Withdraw);if(t.Player.SynchronizeReactions is null)continue;
            var e=Assert.Single(t.Player.SynchronizeReactions);Assert.Equal(condition,e.Condition);Assert.Equal("Additional",e.Origin);Assert.True(e.Result.Applied);Assert.Equal(e.Before,e.After);Assert.Equal(condition,s.PlayerStatus.Condition);return;
        }
        Assert.Fail("No deterministic additional status success");
    }
    [Theory][InlineData(9,PrimaryStatusCondition.Paralysis)][InlineData(38,PrimaryStatusCondition.Poison)][InlineData(49,PrimaryStatusCondition.Burn)]
    public void ContactStatusReflectsBackToAbilityDonor(ushort ability,PrimaryStatusCondition condition)
    {
        for(uint seed=0;seed<128;seed++)
        {
            var s=Single(Mon(1,MoveId.Tackle,28),Mon(2,ability:ability,species:SpeciesId.Mudkip));var rng=new Sfc32Random(seed);var t=s.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Withdraw);if(t.Player.SynchronizeReactions is null)continue;
            var e=Assert.Single(t.Player.SynchronizeReactions);Assert.Equal((0,1),(e.Actor,e.Target));Assert.Equal("Contact",e.Origin);Assert.Equal(condition,e.Condition);Assert.True(e.Result.Applied);Assert.Equal(e.Before,e.After);Assert.Equal(condition,s.PlayerStatus.Condition);Assert.Equal(condition,s.OpponentStatus.Condition);return;
        }
        Assert.Fail("No deterministic contact status success");
    }
    [Theory][InlineData(SpeciesId.Gulpin,0,StatusApplicationFailure.TypeImmune)][InlineData(SpeciesId.Mudkip,17,StatusApplicationFailure.AbilityImmune)]
    public void FailedReflectionStillRecordsActivationWithoutExtraRandom(SpeciesId species,ushort ability,StatusApplicationFailure failure)
    {
        for(uint seed=0;seed<128;seed++)
        {
            var s=Single(Mon(1,MoveId.PoisonPowder,ability,species),Mon(2,ability:28,species:SpeciesId.Mudkip));var rng=new Sfc32Random(seed);var t=s.ResolveTurn(MoveId.PoisonPowder,ref rng,MoveId.Withdraw);if(t.Player.StatusEffect?.Applied!=true)continue;
            var e=Assert.Single(t.Player.SynchronizeReactions!);Assert.False(e.Result.Applied);Assert.Equal(failure,e.Result.Failure);Assert.Equal(e.Before,e.After);Assert.Equal(PrimaryStatusCondition.None,s.PlayerStatus.Condition);Assert.Equal(PrimaryStatusCondition.Poison,s.OpponentStatus.Condition);return;
        }
        Assert.Fail("No deterministic primary status success");
    }
    [Fact] public void NewlyFaintedContactDonorCanReceiveTransientReflectionBeforeFaintCleanup()
    {
        for(uint seed=0;seed<128;seed++)
        {
            var s=Single(Mon(1,MoveId.QuickAttack,28),Mon(2,ability:49,species:SpeciesId.Mudkip,hp:1));var rng=new Sfc32Random(seed);var t=s.ResolveTurn(MoveId.QuickAttack,ref rng,MoveId.Withdraw);if(t.Player.SynchronizeReactions is null)continue;
            var e=Assert.Single(t.Player.SynchronizeReactions);Assert.True(e.RecipientFainted);Assert.True(e.Result.Applied);Assert.Equal(e.Before,e.After);Assert.Equal(0,s.OpponentHp);Assert.Equal(default,s.OpponentPersistentStatus);Assert.Equal(PrimaryStatusCondition.Burn,s.PlayerStatus.Condition);return;
        }
        Assert.Fail("No deterministic contact status success before faint cleanup");
    }
    [Fact] public void FailedInitialStatusCannotTriggerSynchronize()
    {
        var s=Single(Mon(1,MoveId.ThunderWave),Mon(2,ability:28,species:SpeciesId.Mudkip) with{Status=new(PrimaryStatusCondition.Burn)});var rng=new Sfc32Random(40);var t=s.ResolveTurn(MoveId.ThunderWave,ref rng,MoveId.Withdraw);Assert.False(t.Player.StatusEffect!.Value.Applied);Assert.Null(t.Player.SynchronizeReactions);Assert.Equal(PrimaryStatusCondition.None,s.PlayerStatus.Condition);
    }
    [Fact] public void SleepDoesNotReflectAndNeitherDoesSelfInflictedEntryPoison()
    {
        bool asleep=false;
        for(uint seed=0;seed<128;seed++)
        {
            var s=Single(Mon(1,MoveId.SleepPowder),Mon(2,ability:28,species:SpeciesId.Mudkip));var rng=new Sfc32Random(seed);var t=s.ResolveTurn(MoveId.SleepPowder,ref rng,MoveId.Withdraw);if(t.Player.StatusEffect?.Applied!=true)continue;Assert.Null(t.Player.SynchronizeReactions);Assert.Equal(PrimaryStatusCondition.None,s.PlayerStatus.Condition);Assert.Equal(PrimaryStatusCondition.Sleep,s.OpponentStatus.Condition);asleep=true;break;
        }
        Assert.True(asleep);
        var field=Single(Mon(1,MoveId.ToxicSpikes),Mon(2,species:SpeciesId.Mudkip));var random=new Sfc32Random(40);field.ResolveTurn(MoveId.ToxicSpikes,ref random,MoveId.Withdraw);field.SwitchOpponent(Mon(3,ability:28,species:SpeciesId.Mudkip));var before=random.Capture();field.ResolveEntryEvents067(ref random);Assert.Equal(PrimaryStatusCondition.Poison,field.OpponentStatus.Condition);Assert.Equal(PrimaryStatusCondition.None,field.PlayerStatus.Condition);Assert.Equal(before,random.Capture());
    }
    [Fact] public void ProtectivePadsPreventContactApplicationAndThereforeReflection()
    {
        var s=Single(Mon(1,MoveId.Tackle,28,item:ItemId.ProtectivePads),Mon(2,ability:49,species:SpeciesId.Mudkip));var rng=new Sfc32Random(40);var t=s.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Withdraw);Assert.Equal("ProtectivePads",Assert.Single(t.Player.ContactReactions!).Reason);Assert.Null(t.Player.SynchronizeReactions);Assert.Equal(PrimaryStatusCondition.None,s.PlayerStatus.Condition);Assert.Equal(PrimaryStatusCondition.None,s.OpponentStatus.Condition);
    }
    [Theory][InlineData(197)][InlineData(256)]
    public void UnsupportedFormeAndSuppressionStillRejectBeforeCommit(ushort ability)
    {
        var s=new BattleState(new[]{Mon(1,MoveId.Tackle),Mon(2,ability:28),Mon(3),Mon(4,ability:ability)});var rng=new Sfc32Random(40);var before=rng.Capture();var json=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.ResolveDoublesTurn([new(0,MoveId.Tackle,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng));Assert.Equal(before,rng.Capture());Assert.Equal(json,JsonSerializer.Serialize(s.ParticipantSnapshots()));
    }
}

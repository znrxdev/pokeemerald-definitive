using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle.Tests;
public sealed class ContactStatus067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.Withdraw,ushort ability=0,SpeciesId species=SpeciesId.Treecko,ItemId? item=null,ushort? hp=null)
        =>PartyPokemon.Create(id,new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item,currentHp:hp);
    private static BattleState Single(PartyPokemon a,ushort ability,ushort? hp=null)
    {
        var b=Mon(2,ability:ability,species:SpeciesId.Mudkip,hp:hp);var state=new BattleState(a.Pokemon,b.Pokemon,[(MoveId)a.Moves[0].MoveId],[MoveId.Withdraw]);state.SwitchPlayer(a);state.SwitchOpponent(b);return state;
    }
    private static (BattleState State,ContactReaction067 Reaction,TurnResult Turn) Probe(ushort ability,PartyPokemon? user=null,bool faintTarget=false)
    {
        for(uint seed=0;seed<128;seed++)
        {
            var s=Single(user??Mon(1,MoveId.Tackle),ability,faintTarget?(ushort)1:null);var rng=new Sfc32Random(seed);var turn=s.ResolveTurn((MoveId)(user??Mon(1,MoveId.Tackle)).Moves[0].MoveId,ref rng,MoveId.Withdraw);var e=Assert.Single(turn.Player.ContactReactions!);
            if(e.Reason!="ChanceFailed")return(s,e,turn);
        }
        throw new InvalidOperationException("No source weighted success in deterministic seed range.");
    }
    [Theory][InlineData(9,PrimaryStatusCondition.Paralysis)][InlineData(38,PrimaryStatusCondition.Poison)][InlineData(49,PrimaryStatusCondition.Burn)]
    public void AbilityStatusUsesOneFinalBucketDrawAndPersistsEvenIfDefenderFaints(ushort ability,PrimaryStatusCondition status)
    {
        var (s,e,t)=Probe(ability,faintTarget:true);Assert.Equal("Applied",e.Reason);Assert.Equal(status,s.PlayerStatus.Condition);Assert.True(e.StatusEffect!.Value.Applied);Assert.Equal(t.Player.Damage!.Value.RandomState,(e.Before!.Value.A,e.Before.Value.B,e.Before.Value.C,e.Before.Value.Counter));
        var oracle=new Sfc32Random(0);oracle.Restore(e.Before.Value);Assert.True(((100u*oracle.Next16())>>16)>=70);Assert.Equal(oracle.Capture(),e.After);Assert.Equal(0,s.OpponentHp);Assert.Equal(34,s.PlayerPp[MoveId.Tackle]);
    }
    [Theory][InlineData(9,1)][InlineData(38,1)][InlineData(49,0)]
    public void NoncontactAndOwnStatusScriptsPreserveOriginalDrawPlacement(ushort ability,uint draws)
    {
        var s=Single(Mon(1,MoveId.WaterGun),ability);var rng=new Sfc32Random(40);var t=s.ResolveTurn(MoveId.WaterGun,ref rng,MoveId.Withdraw);var e=Assert.Single(t.Player.ContactReactions!);Assert.Equal(draws,e.After!.Value.Counter-e.Before!.Value.Counter);Assert.Null(e.StatusEffect);Assert.Equal(PrimaryStatusCondition.None,s.PlayerStatus.Condition);
        var own=Assert.Single(t.Opponent.ContactReactions!);Assert.Equal(1,own.Actor);Assert.Equal(1,own.Target);Assert.Equal(draws,own.After!.Value.Counter-own.Before!.Value.Counter);
    }
    [Theory][InlineData(9,1)][InlineData(38,1)][InlineData(49,0)]
    public void SleepCancellationSpendsNoPpButStillRunsInitialTargetMoveEnd(ushort ability,uint draws)
    {
        var s=Single(Mon(1,MoveId.Tackle),ability);s.PlayerStatus.Restore(new(PrimaryStatusCondition.Sleep,SleepTurns:3));var rng=new Sfc32Random(40);var t=s.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Withdraw);Assert.False(t.Player.Executed);Assert.Equal(35,s.PlayerPp[MoveId.Tackle]);var e=Assert.Single(t.Player.ContactReactions!);Assert.Equal(draws,e.After!.Value.Counter-e.Before!.Value.Counter);Assert.Null(e.StatusEffect);
    }
    [Theory][InlineData(9,1)][InlineData(38,1)][InlineData(49,0)]
    public void TypeImmunityToTheMoveDoesNotSkipEarlyAbilityDraw(ushort ability,uint draws)
    {
        var s=Single(Mon(1,MoveId.Tackle),ability);var ghost=Mon(2,ability:ability,species:SpeciesId.Duskull);s.SwitchOpponent(ghost);var rng=new Sfc32Random(40);var t=s.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Withdraw);Assert.Equal(0u,t.Player.Damage!.Value.Damage);var e=Assert.Single(t.Player.ContactReactions!);Assert.Equal(draws,e.After!.Value.Counter-e.Before!.Value.Counter);Assert.Null(e.StatusEffect);
    }
    [Theory][InlineData(9,1)][InlineData(38,1)][InlineData(49,0)]
    public void AccuracyMissRunsMoveEndWithoutDamageOrStatus(ushort ability,uint draws)
    {
        for(uint seed=0;seed<128;seed++)
        {
            var s=Single(Mon(1,MoveId.MegaPunch),ability);var rng=new Sfc32Random(seed);var t=s.ResolveTurn(MoveId.MegaPunch,ref rng,MoveId.Withdraw);if(t.Player.Hit)continue;
            var e=Assert.Single(t.Player.ContactReactions!);Assert.Equal(draws,e.After!.Value.Counter-e.Before!.Value.Counter);Assert.Null(e.StatusEffect);Assert.Equal(PrimaryStatusCondition.None,s.PlayerStatus.Condition);Assert.Equal(19,s.PlayerPp[MoveId.MegaPunch]);return;
        }
        Assert.Fail("No accuracy miss in deterministic seed range");
    }
    [Theory][InlineData(257,38)][InlineData(166,49)]
    public void LivingAllyStatusProtectionUsesSharedSideAndSpeciesTypes(ushort ally,ushort defender)
    {
        for(uint seed=0;seed<128;seed++)
        {
            var s=new BattleState(new[]{Mon(1,MoveId.Tackle),Mon(2,ability:defender),Mon(3,ability:ally),Mon(4)});var rng=new Sfc32Random(seed);var t=s.ResolveDoublesTurn([new(0,MoveId.Tackle,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng);var e=Assert.Single(t.Actions.Single(a=>a.Actor==0).Result.ContactReactions!);if(e.Reason=="ChanceFailed")continue;
            Assert.Equal("AbilityImmune",e.Reason);Assert.Null(e.StatusEffect);Assert.Equal(PrimaryStatusCondition.None,t.Participants[0].Member.Status.Condition);return;
        }
        Assert.Fail("No source weighted success in deterministic seed range");
    }
    [Theory][InlineData(9,203,null,"LongReach")][InlineData(38,0,ItemId.ProtectivePads,"ProtectivePads")][InlineData(49,0,ItemId.ProtectivePads,"ProtectivePads")][InlineData(49,41,null,"AbilityImmune")][InlineData(9,7,null,"AbilityImmune")][InlineData(38,17,null,"AbilityImmune")]
    public void ProtectionsDoNotSpendItemsAndOnlyFlameBodySkipsChance(ushort ability,ushort userAbility,ItemId? item,string reason)
    {
        var (s,e,_)=Probe(ability,Mon(1,MoveId.Tackle,userAbility,item:item));Assert.Equal(reason,e.Reason);Assert.Null(e.StatusEffect);Assert.Equal(ability==49?0u:1u,e.After!.Value.Counter-e.Before!.Value.Counter);Assert.Equal(item,s.PlayerHeldItem);
    }
    [Theory][InlineData(98,null)][InlineData(19,null)][InlineData(0,ItemId.CovertCloak)][InlineData(103,ItemId.ProtectivePads)]
    public void DamageAndAdditionalEffectProtectionsDoNotBlockContactStatus(ushort ability,ItemId? item)
    {var (s,e,_)=Probe(49,Mon(1,MoveId.Tackle,ability,item:item));Assert.Equal("Applied",e.Reason);Assert.Equal(PrimaryStatusCondition.Burn,s.PlayerStatus.Condition);Assert.Equal(item,s.PlayerHeldItem);}
    [Fact] public void FireTypeSkipsFlameBodyRollAndExistingStatusSkipsItToo()
    {
        var (_,fire,_)=Probe(49,Mon(1,MoveId.Tackle,species:SpeciesId.Torchic));Assert.Equal("TypeImmune",fire.Reason);Assert.Equal(fire.Before,fire.After);
        var s=Single(Mon(1,MoveId.Tackle),49);s.PlayerStatus.Restore(new(PrimaryStatusCondition.Poison));var rng=new Sfc32Random(40);var e=Assert.Single(s.ResolveTurn(MoveId.Tackle,ref rng,MoveId.Withdraw).Player.ContactReactions!);Assert.Equal("AlreadyAffected",e.Reason);Assert.Equal(e.Before,e.After);
    }
    [Fact] public void SpreadContinuesEarlyDrawAfterUserContactKoAndVisitsSourceTargetOrder()
    {
        var s=new BattleState(new[]{Mon(1,MoveId.BreakingSwipe,hp:1),Mon(2,ability:24),Mon(3),Mon(4,ability:9)});var rng=new Sfc32Random(40);var t=s.ResolveDoublesTurn([new(0,MoveId.BreakingSwipe,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng);var e=t.Actions.Single(a=>a.Actor==0).Result.ContactReactions!;Assert.Equal(new[]{1,3},e.Select(r=>r.Target));Assert.Equal(0,e[0].HpAfter);Assert.Equal(1u,e[1].After!.Value.Counter-e[1].Before!.Value.Counter);Assert.Null(e[1].StatusEffect);
    }
    [Theory][InlineData(MoveId.BreakingSwipe)][InlineData(MoveId.Growl)]
    public void BothTargetsReceiveMoveEndEvenWithNoDamageOrPriorStatus(MoveId move)
    {
        var s=new BattleState(new[]{Mon(1,move),Mon(2,ability:9),Mon(3),Mon(4,ability:38)});var rng=new Sfc32Random(40);var t=s.ResolveDoublesTurn([new(0,move,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng);var e=t.Actions.Single(a=>a.Actor==0).Result.ContactReactions!;Assert.Equal(new[]{1,3},e.Select(r=>r.Target));Assert.All(e,r=>Assert.Equal(1u,r.After!.Value.Counter-r.Before!.Value.Counter));Assert.Equal(e[0].After,e[1].Before);
    }
    [Theory][InlineData(197)][InlineData(256)]
    public void UnsupportedRecursiveFormeOrSuppressionContextRejectsAtomically(ushort ability)
    {
        var s=new BattleState(new[]{Mon(1,MoveId.Tackle,ability),Mon(2,ability:9),Mon(3),Mon(4)});var rng=new Sfc32Random(40);var before=rng.Capture();var state=JsonSerializer.Serialize(s.ParticipantSnapshots());Assert.Throws<NotSupportedException>(()=>s.ResolveDoublesTurn([new(0,MoveId.Tackle,1),new(1,MoveId.Withdraw,1),new(2,MoveId.Withdraw,2),new(3,MoveId.Withdraw,3)],ref rng));Assert.Equal(before,rng.Capture());Assert.Equal(state,JsonSerializer.Serialize(s.ParticipantSnapshots()));
    }
}

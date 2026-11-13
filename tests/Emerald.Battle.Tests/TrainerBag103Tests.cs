using Emerald.Core;
using Xunit;
using System.Text.Json;
namespace Emerald.Battle.Tests;

public sealed class TrainerBag103Tests
{
    private sealed class CountingPolicy(MoveId move):ITrainerActionPolicy
    {public int Selections;public MoveId SelectMove(BattleState battle){Selections++;return move;}}
    private static PartyPokemon Member(uint identity,ushort hp=79,ushort ability=0,MoveId move=MoveId.Growl)
        =>PartyPokemon.Create(identity,new(SpeciesId.Mudkip,30,21760,NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,2,64),new((int)MoveId.Pound,4,35)],currentHp:hp);
    private static (TrainerBattleSession Session,CountingPolicy Policy) Session(PartyPokemon? active=null,PartyPokemon? reserve=null,MoveId opponentMove=MoveId.Withdraw,ushort opponentAbility=0)
    {
        var player=new PartyState(reserve is null?[active??Member(1)]:[active??Member(1),reserve]);player.SelectActive(0);
        var foe=PartyPokemon.Create(2,new(SpeciesId.Mudkip,30,21760,NatureId.Hardy,IndividualValues.Max,new(),opponentAbility),[new((int)opponentMove,MoveCatalog.Get(opponentMove).Pp,MoveCatalog.Get(opponentMove).Pp)]);var foes=new PartyState([foe]);foes.SelectActive(0);var initial=new Sfc32Random(77).Capture();var policy=new CountingPolicy(opponentMove);
        return(new TrainerBattleSession(player,new TrainerPartyProjection(foes,initial,initial,"Explicit private item transaction fixture; not source trainer party generation."),policy),policy);
    }
    [Fact]public void PotionConsumesExactlyOneItemBeforeOneOpponentResponseAndSharesTheSameParty()
    {
        var (s,policy)=Session(Member(1,20));var inventory=new InventoryState();inventory.TryAdd(ItemId.Potion,2);var random=new Sfc32Random(1);
        var result=s.UsePlayerItem(inventory,ItemId.Potion,0,-1,ref random);
        Assert.True(result.Accepted);Assert.Equal(40,s.Battle.PlayerHp);Assert.Equal(40,s.PlayerParty.Active!.CurrentHp);Assert.Equal(1,inventory.Count(ItemId.Potion));Assert.Equal(1,policy.Selections);Assert.Equal(2,s.PlayerParty.Active.Moves[0].CurrentPp);Assert.Equal(39,s.TrainerParty.Active!.Moves[0].CurrentPp);Assert.False(result.Turn!.Value.Player.Executed);Assert.Equal(20u,random.Capture().Counter);Assert.Equal(TrainerBattlePhase.Active,s.Phase);
    }
    [Theory][InlineData(ItemId.Ether,12,4)][InlineData(ItemId.MaxEther,64,4)][InlineData(ItemId.Elixir,12,14)][InlineData(ItemId.MaxElixir,64,35)]
    public void PpItemsKeepIncreasedMaximumAndUntargetedSlotsWithoutSpendingPlayerMovePp(ItemId item,int first,int second)
    {
        var (s,_)=Session();var inventory=new InventoryState();inventory.TryAdd(item,1);var random=new Sfc32Random(1);
        Assert.True(s.UsePlayerItem(inventory,item,0,0,ref random).Accepted);Assert.Equal(first,s.PlayerParty.Active!.Moves[0].CurrentPp);Assert.Equal(second,s.PlayerParty.Active.Moves[1].CurrentPp);Assert.Equal(64,s.PlayerParty.Active.Moves[0].MaxPp);Assert.Equal(first,s.Battle.PlayerPp[MoveId.Growl]);Assert.Equal(0,inventory.Count(item));Assert.Equal(20u,random.Capture().Counter);
    }
    [Theory]
    [InlineData(ItemId.SuperPotion,79)]
    [InlineData(ItemId.Potion,40)]
    public void SharedMedicineRecordsHealingBeforeTheSingleOpponentResponse(ItemId item,ushort hp)
    {
        var (session,policy)=Session(Member(1,20));
        var inventory=InventoryState.CreateSourcePockets133();
        inventory.TryAdd(item,2);
        var random=new Sfc32Random(1);
        var result=session.UsePlayerItem(inventory,item,0,-1,ref random);
        Assert.True(result.Accepted);
        Assert.Equal(hp,session.Battle.PlayerHp);
        Assert.Equal(hp,session.PlayerParty.Active!.CurrentHp);
        var trace=result.Turn!.Value.PlayerItem002!;
        Assert.True(trace.Active);
        Assert.Equal((ushort)20,trace.HpBefore);
        Assert.Equal(hp,trace.HpAfter);
        Assert.Equal(1,inventory.Count(item));
        Assert.Equal(1,policy.Selections);
        Assert.Equal(20u,random.Capture().Counter);
        Assert.Equal(result.Turn,session.LastResolvedTurn);
    }

    [Theory]
    [InlineData(ItemId.XAttack,Stat.Attack,0,8)]
    [InlineData(ItemId.XDefense,Stat.Defense,0,8)]
    [InlineData(ItemId.XSpeed,Stat.Speed,0,8)]
    [InlineData(ItemId.XAttack,Stat.Attack,86,10)]
    [InlineData(ItemId.XDefense,Stat.Defense,126,4)]
    public void XItemsUseSharedStatRulesSpendOneAndLeaveMovePpIntact(ItemId item,Stat stat,ushort ability,byte expected)
    {
        var (session,policy)=Session(Member(1,ability:ability));
        var before=session.PlayerParty.Active!;
        var inventory=InventoryState.CreateSourcePockets133();
        inventory.TryAdd(item,2);
        var random=new Sfc32Random(1);
        var result=session.UsePlayerItem(inventory,item,0,-1,ref random);
        Assert.True(result.Accepted);
        Assert.Equal(expected,session.Battle.PlayerStages[stat]);
        Assert.Equal(1,inventory.Count(item));
        Assert.Equal(JsonSerializer.Serialize(before),JsonSerializer.Serialize(session.PlayerParty.Active));
        Assert.Equal(1,policy.Selections);
        Assert.Equal(39,session.TrainerParty.Active!.Moves[0].CurrentPp);
        Assert.Equal(20u,random.Capture().Counter);
        var trace=result.Turn!.Value.PlayerItem002!;
        Assert.Equal(stat,trace.StatChange!.Stat);
        Assert.Equal(expected,trace.StatChange.After);
        Assert.Equal((byte)6,trace.StatChange.Before);
        Assert.False(result.Turn.Value.Player.Executed);
    }

    [Theory]
    [InlineData(50, 1, 16, (ushort)17, 51)]
    [InlineData(50, 14, 16, (ushort)17, 52)]
    [InlineData(50, 1, 17, (ushort)17, 52)]
    [InlineData(199, 14, 17, (ushort)17, 202)]
    [InlineData(200, 14, 17, (ushort)17, 200)]
    [InlineData(255, 14, 17, (ushort)17, 255)]
    [InlineData(50, 14, 17, null, 50)]
    [InlineData(50, 1, 0, (ushort)0, 52)]
    public void AcceptedXItemKeepsNativeFriendshipThresholdAndBonusesInTheActiveParty(
        byte friendship, byte ball, ushort metSection, ushort? section, byte expected)
    {
        var active=Member(1) with { OriginalTrainerId=9, Origin005=new("HOENN",0,5,metSection,3,ball,friendship,0,0,false,false) };
        var reserve=Member(3) with { OriginalTrainerId=9, Origin005=active.Origin005 };
        var (session,policy)=Session(active,reserve);
        var bag=InventoryState.CreateSourcePockets133();
        Assert.True(bag.TryAdd(ItemId.XDefense,2));
        var random=new Sfc32Random(1);
        var result=session.UsePlayerItem(bag,ItemId.XDefense,0,-1,ref random,section);
        Assert.True(result.Accepted);
        var updated=session.PlayerParty.Active!;
        Assert.Equal(active.Origin005 with { Friendship=expected },updated.Origin005);
        Assert.Equal(active.Personality,updated.Personality);
        Assert.Equal(active.OriginalTrainerId,updated.OriginalTrainerId);
        Assert.Equal(active.Moves,updated.Moves);
        Assert.Same(reserve,session.PlayerParty.Slots[1]);
        Assert.Equal(1,bag.Count(ItemId.XDefense));
        Assert.Equal(1,policy.Selections);
        Assert.Equal(20u,random.Capture().Counter);
    }

    [Fact]
    public void CappedOrInactiveStatTargetsRejectBeforeInventoryOpponentChoiceAndRng()
    {
        var active=Member(1) with { OriginalTrainerId=9, Origin005=new("HOENN",0,5,17,3,14,100,0,0,false,false) };
        var (session,policy)=Session(active,reserve:Member(3));
        var inventory=InventoryState.CreateSourcePockets133();
        inventory.TryAdd(ItemId.XSpeed,2);
        var random=new Sfc32Random(1);
        var rng=random.Capture();
        session.Battle.PlayerStages[Stat.Speed]=12;
        Assert.False(session.UsePlayerItem(inventory,ItemId.XSpeed,0,-1,ref random,17).Accepted);
        Assert.False(session.UsePlayerItem(inventory,ItemId.XSpeed,1,-1,ref random,17).Accepted);
        Assert.Equal(2,inventory.Count(ItemId.XSpeed));
        Assert.Equal(rng,random.Capture());
        Assert.Equal(0,policy.Selections);
        Assert.Equal((byte)12,session.Battle.PlayerStages[Stat.Speed]);
        Assert.Same(active.Origin005,session.PlayerParty.Active!.Origin005);
    }

    [Fact]
    public void ContraryWhiteHerbPairFailsAtomicallyUntilItsSourceItemContinuationIsVerified()
    {
        var (session,policy)=Session(Member(1,ability:126) with{HeldItem=ItemId.WhiteHerb});
        var inventory=InventoryState.CreateSourcePockets133();
        inventory.TryAdd(ItemId.XAttack,1);
        var random=new Sfc32Random(1);
        var before=random;
        Assert.Throws<NotSupportedException>(()=>session.UsePlayerItem(inventory,ItemId.XAttack,0,-1,ref random));
        Assert.Equal(1,inventory.Count(ItemId.XAttack));
        Assert.Equal(ItemId.WhiteHerb,session.PlayerParty.Active!.HeldItem);
        Assert.Equal((byte)6,session.Battle.PlayerStages[Stat.Attack]);
        Assert.Equal(0,policy.Selections);
        Assert.Equal(before.Capture(),random.Capture());
    }
    [Theory][InlineData(ItemId.FullHeal,PrimaryStatusCondition.Poison)][InlineData(ItemId.ParalyzeHeal,PrimaryStatusCondition.Paralysis)]
    public void CuredActiveStatusCannotDealResidualOrBlockAnAlreadyCommittedBagAction(ItemId item,PrimaryStatusCondition condition)
    {
        var (s,_)=Session(Member(1) with{Status=new(condition)});var inventory=new InventoryState();inventory.TryAdd(item,1);var random=new Sfc32Random(1);
        Assert.True(s.UsePlayerItem(inventory,item,0,-1,ref random).Accepted);Assert.Equal(PrimaryStatusCondition.None,s.PlayerParty.Active!.Status.Condition);Assert.Equal(PrimaryStatusCondition.None,s.Battle.PlayerPersistentStatus.Condition);Assert.Equal(79,s.Battle.PlayerHp);Assert.Equal(20u,random.Capture().Counter);
    }
    [Theory][InlineData(ItemId.Potion,20,40)][InlineData(ItemId.Revive,0,39)]
    public void InactiveTargetChangesOnlyItsOwnIdentityHpAndItemCount(ItemId item,ushort initialHp,int expected)
    {
        var reserve=Member(3,initialHp);var (s,_)=Session(reserve:reserve);var inventory=new InventoryState();inventory.TryAdd(item,1);var random=new Sfc32Random(1);
        Assert.True(s.UsePlayerItem(inventory,item,1,-1,ref random).Accepted);Assert.Equal(expected,s.PlayerParty.Slots[1]!.CurrentHp);Assert.Equal(3u,s.PlayerParty.Slots[1]!.Personality);Assert.Equal(reserve.Pokemon,s.PlayerParty.Slots[1]!.Pokemon);Assert.Equal(79,s.Battle.PlayerHp);Assert.Equal(0,s.PlayerActiveSlot);Assert.Equal(20u,random.Capture().Counter);
    }
    [Theory][InlineData(ItemId.Potion,0,-1)][InlineData(ItemId.Ether,0,9)][InlineData(ItemId.Potion,5,-1)][InlineData(ItemId.PokeBall,0,-1)][InlineData(ItemId.Revive,0,-1)]
    public void NoEffectInvalidTargetOrCaptureCannotConsumeInventoryActionsPpOrRng(ItemId item,int slot,int moveSlot)
    {
        var (s,policy)=Session();var inventory=new InventoryState();inventory.TryAdd(item,1);var random=new Sfc32Random(1);var before=random.Capture();var party=JsonSerializer.Serialize(s.PlayerParty.Snapshot());
        Assert.False(s.UsePlayerItem(inventory,item,slot,moveSlot,ref random).Accepted);Assert.Equal(1,inventory.Count(item));Assert.Equal(before,random.Capture());Assert.Equal(party,JsonSerializer.Serialize(s.PlayerParty.Snapshot()));Assert.Equal(0,policy.Selections);Assert.Equal(40,s.TrainerParty.Active!.Moves[0].CurrentPp);
    }
    [Fact]public void UnsupportedOpponentResponseRejectsBeforeConsumingPotionOrChangingAnyOwner()
    {
        var (s,_)=Session(Member(1,20,10),opponentMove:MoveId.ThunderShock,opponentAbility:104);var inventory=new InventoryState();inventory.TryAdd(ItemId.Potion,1);var random=new Sfc32Random(1);var before=random.Capture();var party=JsonSerializer.Serialize(s.PlayerParty.Snapshot());
        Assert.Throws<NotSupportedException>(()=>s.UsePlayerItem(inventory,ItemId.Potion,0,-1,ref random));Assert.Equal(1,inventory.Count(ItemId.Potion));Assert.Equal(before,random.Capture());Assert.Equal(20,s.Battle.PlayerHp);Assert.Equal(party,JsonSerializer.Serialize(s.PlayerParty.Snapshot()));
    }
}

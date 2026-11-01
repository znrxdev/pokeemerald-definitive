using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class HpItems097Tests
{
    private static PersistentPokemon Mon(ushort ability=0,byte level=30)=>new(SpeciesId.Mudkip,level,ExperienceTables.For(GrowthRate.MediumSlow,level),NatureId.Hardy,IndividualValues.Max,new(),ability);
    private static PartyPokemon Member(uint id,ushort hp,ushort ability=0,ItemId? item=ItemId.OranBerry)=>PartyPokemon.Create(id,Mon(ability),[new((int)MoveId.Withdraw,40,40)],currentHp:hp,heldItem:item);
    private static BattleState State(PartyPokemon user,PartyPokemon target)
    {var s=new BattleState(user.Pokemon,target.Pokemon,user.Moves.Select(m=>(MoveId)m.MoveId),target.Moves.Select(m=>(MoveId)m.MoveId));s.SwitchPlayer(user);s.SwitchOpponent(target);return s;}
    [Theory][InlineData(39,0,49,true)][InlineData(40,0,40,false)][InlineData(79,0,79,false)][InlineData(1,0,11,true)][InlineData(39,103,39,false)][InlineData(39,247,59,true)]
    public void NaturalEntryHonorsOddThresholdKlutzRipenAndSingleConsumption(ushort hp,ushort ability,ushort expected,bool consumed)
    {
        var state=State(Member(1,hp,ability),Member(2,79,item:null));var rng=new Sfc32Random(1);var before=rng.Capture();state.ResolveEntryEvents067(ref rng);
        Assert.Equal(expected,state.PlayerHp);Assert.Equal(consumed?null:ItemId.OranBerry,state.PlayerHeldItem);Assert.Equal(before,rng.Capture());
        state.ResolveEntryEvents067(ref rng);Assert.Equal(consumed?1:0,state.HpItemEvents097.Count);
    }
    [Theory][InlineData(0)][InlineData(1)]
    public void BothSidesAndPersistentPartyUseTheSameEntryOwner(int side)
    {
        var state=State(Member(1,side==0?(ushort)39:(ushort)79),Member(2,side==1?(ushort)39:(ushort)79));var rng=new Sfc32Random(7);state.ResolveEntryEvents067(ref rng);
        Assert.Equal(side,Assert.Single(state.HpItemEvents097).Actor);Assert.Equal(49,state.ParticipantSnapshots()[side].Member.CurrentHp);Assert.Null(state.ParticipantSnapshots()[side].Member.HeldItem);
    }
    [Fact]public void AllFourDoublesOwnersConsumeOnce()
    {
        var state=new BattleState(Enumerable.Range(1,4).Select(i=>Member((uint)i,39)).ToArray());var rng=new Sfc32Random(1);var before=rng.Capture();state.ResolveEntryEvents067(ref rng);
        Assert.Equal(4,state.HpItemEvents097.Count);Assert.All(state.ParticipantSnapshots(),p=>{Assert.Equal(49,p.Member.CurrentHp);Assert.Null(p.Member.HeldItem);});Assert.Equal(before,rng.Capture());
    }
    [Fact]public void BerryCapsHealingAtMaximumAtLowLevel()
    {
        var mon=Mon(level:1);var member=PartyPokemon.Create(1,mon,[new((int)MoveId.Withdraw,40,40)],currentHp:6,heldItem:ItemId.OranBerry);
        var state=State(member,Member(2,79,item:null));var rng=new Sfc32Random(1);state.ResolveEntryEvents067(ref rng);Assert.Equal(12,state.PlayerHp);Assert.Null(state.PlayerHeldItem);
    }
    [Fact]public void PoisonCrossingThresholdTriggersWithoutExtraRng()
    {
        var member=Member(1,44) with{Status=new(PrimaryStatusCondition.Poison)};var state=State(member,Member(2,79,item:null));var rng=new Sfc32Random(1);
        state.ResolveTurn(MoveId.Withdraw,ref rng,MoveId.Withdraw);Assert.Equal(45,state.PlayerHp);Assert.Equal("Residual",Assert.Single(state.HpItemEvents097).Timing);Assert.Null(state.PlayerHeldItem);
        var reference=new Sfc32Random(1);for(int n=0;n<5;n++)reference.Next16();Assert.Equal(reference.Capture(),rng.Capture());
    }
    [Fact]public void UnnervePreventsNaturalConsumption()
    {var state=State(Member(1,39),Member(2,79,127,item:null));var rng=new Sfc32Random(1);state.ResolveEntryEvents067(ref rng);Assert.Equal(39,state.PlayerHp);Assert.Equal(ItemId.OranBerry,state.PlayerHeldItem);Assert.Empty(state.HpItemEvents097);}
    [Theory][InlineData(139)][InlineData(167)][InlineData(256)][InlineData(291)]
    public void UnimplementedCompanionReactionRejectsBeforeEntry(ushort ability)
    {
        // Constructor/load is a trust boundary; no active party is changed.
        var state=new BattleState(Mon(ability),Mon(),[MoveId.Withdraw],[MoveId.Withdraw]);var rng=new Sfc32Random(1);var before=rng.Capture();
        Assert.Throws<NotSupportedException>(()=>state.SwitchPlayer(Member(1,39,ability)));Assert.Equal(79,state.PlayerHp);Assert.Null(state.PlayerHeldItem);Assert.Equal(before,rng.Capture());
    }
    [Fact]public void MultihitConsumesAfterFirstThresholdCrossingBeforeTheSecondStrike()
    {
        var user=PartyPokemon.Create(1,Mon(),[new((int)MoveId.DoubleKick,30,30)]);var state=State(user,Member(2,40));var rng=new Sfc32Random(1);
        var turn=state.ResolveTurn(MoveId.DoubleKick,ref rng,MoveId.Withdraw);var hits=turn.Player.FixedStrikes!.Strikes;
        Assert.Equal(2,hits.Count);Assert.Equal(40,hits[0].TargetHpBefore);Assert.Equal(40-hits[0].Result.Damage!.Value.Damage+10,hits[0].TargetHpAfter);Assert.Equal(hits[0].TargetHpAfter,hits[1].TargetHpBefore);
        Assert.Equal("BetweenHits",Assert.Single(state.HpItemEvents097).Timing);Assert.Null(state.OpponentHeldItem);
    }
    [Theory][InlineData(ItemId.OranBerry)][InlineData(ItemId.SitrusBerry)]public void AKoDoesNotConsumeOrReviveTheFaintedHolder(ItemId item)
    {
        var userMon=Mon() with{Species=SpeciesId.Treecko};var user=PartyPokemon.Create(1,userMon,[new((int)MoveId.WoodHammer,15,15)]);
        var state=State(user,Member(2,40,item:item));var rng=new Sfc32Random(1);state.ResolveTurn(MoveId.WoodHammer,ref rng,MoveId.Withdraw);
        Assert.Equal(0,state.OpponentHp);Assert.Equal(item,state.OpponentHeldItem);Assert.Empty(state.HpItemEvents097);
    }
    [Fact]public void IncomingPartyHolderSynchronizesItsConsumptionBeforeOpponentResponse()
    {
        var party=new PartyState([Member(1,79,item:null),Member(2,39)]);party.SelectActive(0);var session=new PartyBattleSession(party,Mon(),[MoveId.Tackle]);var rng=new Sfc32Random(1);
        var result=session.SwitchActive(1,ref rng);Assert.Null(party.Active!.HeldItem);Assert.Equal(session.Battle.PlayerHp,party.Active.CurrentHp);Assert.Equal(49-result.Opponent.Damage!.Value.Damage,party.Active.CurrentHp);Assert.Single(session.Battle.HpItemEvents097);
    }
    [Fact]public void TrainerSessionUsesSharedPlayerAndOpponentEquipmentOwners()
    {
        var player=new PartyState([Member(1,39)]);player.SelectActive(0);var foeMember=Member(2,39) with{Moves=[new((int)MoveId.Tackle,35,35)]};var foe=new PartyState([foeMember]);foe.SelectActive(0);var rng=new Sfc32Random(1);var before=rng.Capture();
        var projection=new TrainerPartyProjection(foe,before,before,"Private M97 owner fixture, not native trainer creation");var session=new TrainerBattleSession(player,projection,new FirstAvailableDamagingMovePolicy());session.PrepareEntryEvents109(ref rng);session.ResolveTurn(MoveId.Withdraw,ref rng);
        Assert.Null(player.Active!.HeldItem);Assert.Null(foe.Active!.HeldItem);Assert.Equal(2,session.Battle.HpItemEvents097.Count);Assert.Single(session.ItemTrace);Assert.Contains("recovered=10",session.ItemTrace[0]);
    }

    [Fact]public void AnUnrelatedOpponentConsumeAbilityDoesNotBlockTheHolder()
    {var state=State(Member(1,39),Member(2,79,167,item:null));var rng=new Sfc32Random(1);state.ResolveEntryEvents067(ref rng);Assert.Equal(49,state.PlayerHp);Assert.Null(state.PlayerHeldItem);}
    [Fact]public void ADonatingSymbiosisAllyIsGuardedBeforeEntryMutations()
    {
        var state=new BattleState(new[]{Member(1,39),Member(2,79,item:null),Member(3,79,180,ItemId.ProtectivePads),Member(4,79,item:null)});var rng=new Sfc32Random(1);var before=rng.Capture();
        Assert.Throws<NotSupportedException>(()=>state.ResolveEntryEvents067(ref rng));Assert.Equal(before,rng.Capture());Assert.Equal(39,state.ParticipantSnapshots()[0].Member.CurrentHp);Assert.Equal(ItemId.OranBerry,state.ParticipantSnapshots()[0].Member.HeldItem);Assert.Empty(state.HpItemEvents097);
    }

}

using Emerald.Core;
using System.Text.Json;
using Xunit;
namespace Emerald.Battle.Tests;

public sealed class TrainerEntry109Tests
{
    private sealed class Policy:ITrainerActionPolicy
    {public int Calls;public ushort Hp;public MoveId SelectMove(BattleState b){Calls++;Hp=b.PlayerHp;return MoveId.Withdraw;}}
    private static (TrainerBattleSession Session,Policy Policy) Fixture()
    {
        var mon=new PersistentPokemon(SpeciesId.Mudkip,30,21760,NatureId.Hardy,IndividualValues.Max,new(),0);
        PartyPokemon Member(uint id,ushort hp=79,ItemId? item=null)=>PartyPokemon.Create(id,mon,[new((int)MoveId.Withdraw,40,40)],currentHp:hp,heldItem:item);
        var party=new PartyState([Member(100,39,ItemId.SitrusBerry),Member(101)]);party.SelectActive(0);var foe=new PartyState([Member(200)]);foe.SelectActive(0);var state=new Sfc32Random(1).Capture();var policy=new Policy();
        return(new(party,new TrainerPartyProjection(foe,state,state,"Private entry controller fixture"),policy),policy);
    }
    [Theory][InlineData("Fight")][InlineData("Bag")][InlineData("Switch")]
    public void UnresolvedEffectiveEntryRejectsCommandsBeforePolicyOrMutationAndCanBePreparedOnce(string action)
    {
        var(s,policy)=Fixture();var random=new Sfc32Random(1);var state=random.Capture();var before=JsonSerializer.Serialize(s.PlayerParty.Snapshot());var bag=new InventoryState();bag.TryAdd(ItemId.Potion,2);
        Assert.Throws<NotSupportedException>(()=>{if(action=="Fight")s.ResolveTurn(MoveId.Withdraw,ref random);else if(action=="Bag")s.UsePlayerItem(bag,ItemId.Potion,0,-1,ref random);else s.SwitchPlayer(1,ref random);});
        Assert.Equal(0,policy.Calls);Assert.Equal(before,JsonSerializer.Serialize(s.PlayerParty.Snapshot()));Assert.Equal(2,bag.Count(ItemId.Potion));Assert.Equal(state,random.Capture());Assert.Null(s.LastTrainerDecision);
        Assert.Single(s.PrepareEntryEvents109(ref random));Assert.Empty(s.PrepareEntryEvents109(ref random));Assert.Equal(58,s.PlayerParty.Active!.CurrentHp);Assert.Null(s.PlayerParty.Active.HeldItem);Assert.Equal(state,random.Capture());Assert.Single(s.EntryHistory109);
        s.ResolveTurn(MoveId.Withdraw,ref random);Assert.Equal(1,policy.Calls);Assert.Equal(58,policy.Hp);Assert.False(s.Battle.HasPendingEntryEffects109);
    }
    [Fact]public void TrainerEntryHazardKoChainsToHealthyReserveBeforeAnotherPolicyAndDoesNotReviveABerryHolder()
    {
        // Controlled geometry/team/moves fixture: actual Spikes setup and KO,
        // then between-turn source replacement phases. Not a real trainer team.
        var mon=new PersistentPokemon(SpeciesId.Mudkip,30,21760,NatureId.Hardy,IndividualValues.Max,new(),0);
        var player=new PartyState([PartyPokemon.Create(100,mon,[new((int)MoveId.Spikes,20,20),new((int)MoveId.Tackle,35,35)])]);player.SelectActive(0);
        PartyPokemon Enemy(uint id,ushort hp,ItemId? item=null)=>PartyPokemon.Create(id,mon,[new((int)MoveId.Withdraw,40,40)],currentHp:hp,heldItem:item);
        var foe=new PartyState([Enemy(200,1),Enemy(201,1,ItemId.SitrusBerry),Enemy(202,39,ItemId.SitrusBerry)]);foe.SelectActive(0);var initial=new Sfc32Random(1).Capture();var policy=new Policy();
        var session=new TrainerBattleSession(player,new TrainerPartyProjection(foe,initial,initial,"Private source replacement/hazard fixture"),policy);var random=new Sfc32Random(1);session.PrepareEntryEvents109(ref random);
        session.ResolveTurn(MoveId.Spikes,ref random);Assert.Equal(1,session.Battle.SpikesLayers067(1));session.ResolveTurn(MoveId.Tackle,ref random);
        Assert.Equal(1,session.TrainerActiveSlot);Assert.Equal(1,foe.Active!.CurrentHp);var before=random.Capture();var phases=session.PrepareEntryEvents109(ref random);
        Assert.Equal(2,phases.Count);Assert.Equal(3,session.EntryHistory109.Count);Assert.Equal(before,random.Capture());Assert.Equal(2,session.TrainerActiveSlot);Assert.Equal(202u,foe.Active!.Personality);
        Assert.Equal(0,foe.Slots[1]!.CurrentHp);Assert.Equal(ItemId.SitrusBerry,foe.Slots[1]!.HeldItem);Assert.Equal(49,foe.Active.CurrentHp);Assert.Null(foe.Active.HeldItem); //39-Spikes9+Sitrus19
        Assert.Equal(40,foe.Active.Moves[0].CurrentPp);Assert.Equal(2,policy.Calls);Assert.False(session.Battle.RequiresEntryEvents067);Assert.Equal(TrainerBattlePhase.Active,session.Phase);
        Assert.Equal(new[]{0,1},session.ExperienceAwardedByTrainerSlot.Keys.Order());Assert.Equal("SitrusBerry:slot=2:recovered=19",Assert.Single(session.ItemTrace));Assert.Equal(19,player.Active!.Moves[0].CurrentPp);Assert.Equal(34,player.Active.Moves[1].CurrentPp);
    }
}

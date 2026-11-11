using Emerald.Core;
using System.Text.Json;
using Xunit;
namespace Emerald.Battle.Tests;

public sealed class TrainerIntent107Tests
{
    private sealed class RecordingPolicy(MoveId move):ITrainerActionPolicy
    {
        public int Calls;public SpeciesId? ObservedPlayer;public uint? ObservedHp;
        public MoveId SelectMove(BattleState battle){Calls++;ObservedPlayer=battle.Player.Species;ObservedHp=battle.PlayerHp;return move;}
    }
    private static PartyPokemon Member(uint id,SpeciesId species=SpeciesId.Mudkip,ushort hp=30)
        =>PartyPokemon.Create(id,new(species,30,21760,NatureId.Hardy,IndividualValues.Max,new(),0),[new((int)MoveId.Growl,7,64)],currentHp:hp);
    private static TrainerBattleSession Session(ITrainerActionPolicy policy)
    {
        var players=new PartyState([Member(100),Member(200,SpeciesId.Torchic)]);players.SelectActive(0);
        var foe=Member(300) with{Moves=[new((int)MoveId.Tackle,35,35),new((int)MoveId.Growl,40,40)]};var foes=new PartyState([foe]);foes.SelectActive(0);var state=new Sfc32Random(77).Capture();
        return new(players,new TrainerPartyProjection(foes,state,state,"Explicit private intent fixture; not native team generation."),policy);
    }
    [Theory][InlineData("Fight")][InlineData("Bag")][InlineData("Switch")]
    public void AllPlayerActionsUseTheConfiguredIntentOnceAgainstTheOutgoingPlayer(string action)
    {
        var policy=new RecordingPolicy(MoveId.Growl);var session=Session(policy);var random=new Sfc32Random(1);int expectedSlot=0;
        if(action=="Fight")session.ResolveTurn(MoveId.Growl,ref random);
        else if(action=="Bag"){var bag=new InventoryState();bag.TryAdd(ItemId.Potion,1);Assert.True(session.UsePlayerItem(bag,ItemId.Potion,0,-1,ref random).Accepted);Assert.Equal(0,bag.Count(ItemId.Potion));}
        else{var turn=session.SwitchPlayer(1,ref random);Assert.Equal(MoveId.Growl,turn.Opponent.Move);Assert.False(turn.Player.Executed);expectedSlot=1;Assert.Equal(30,session.Battle.PlayerHp);
            // Current tie + opponent QuickDraw preparation + next tie.100% accuracy
            // is deterministic. Independent existing M08 SFC transcription after3draws.
            Assert.Equal(new Sfc32State(194465194,3056105906,2349964327,20,1),random.Capture());}
        Assert.Equal(1,policy.Calls);Assert.Equal(SpeciesId.Mudkip,policy.ObservedPlayer);Assert.Equal(30u,policy.ObservedHp);Assert.Equal(expectedSlot,session.PlayerActiveSlot);
        Assert.Equal(35,session.TrainerParty.Active!.Moves.Single(m=>m.MoveId==(int)MoveId.Tackle).CurrentPp);Assert.Equal(39,session.TrainerParty.Active.Moves.Single(m=>m.MoveId==(int)MoveId.Growl).CurrentPp);Assert.Equal(100u,session.PlayerParty.Slots[0]!.Personality);Assert.Equal(200u,session.PlayerParty.Slots[1]!.Personality);
    }
    [Fact]public void SourcePolicyOnSwitchChoosesTheScoredMoveInsteadOfFirstDamagingFallback()
    {
        var session=Session(new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove));
        session.PlayerParty.SetSlot(0,Member(100,SpeciesId.Torchic));session.PlayerParty.SetSlot(1,Member(200));session.Battle.SwitchPlayer(session.PlayerParty.Active!);
        var foe=session.TrainerParty.Active! with{Moves=[new((int)MoveId.Tackle,35,35),new((int)MoveId.WaterGun,25,25)]};session.TrainerParty.SetSlot(0,foe);session.Battle.SwitchOpponent(foe);
        var random=new Sfc32Random(1);session.SwitchPlayer(1,ref random);
        Assert.NotNull(session.LastTrainerDecision);Assert.Equal(MoveId.WaterGun,session.LastTrainerDecision!.Value.Move);Assert.Equal(35,session.TrainerParty.Active!.Moves[0].CurrentPp);Assert.Equal(24,session.TrainerParty.Active.Moves[1].CurrentPp);
    }
    [Fact]public void UnsupportedSelectedIntentIsRejectedBeforeSwitchingIdentityHpPpOrRng()
    {
        var policy=new RecordingPolicy(MoveId.SelfDestruct);var session=Session(policy);var foe=session.TrainerParty.Active! with{Moves=[new((int)MoveId.Tackle,35,35),new((int)MoveId.SelfDestruct,20,20)]};session.TrainerParty.SetSlot(0,foe);session.Battle.SwitchOpponent(foe);
        var before=JsonSerializer.Serialize(session.PlayerParty.Snapshot());var enemy=JsonSerializer.Serialize(session.TrainerParty.Snapshot());var random=new Sfc32Random(1);var state=random.Capture();
        Assert.Throws<NotSupportedException>(()=>session.SwitchPlayer(1,ref random));Assert.Equal(1,policy.Calls);Assert.Equal(before,JsonSerializer.Serialize(session.PlayerParty.Snapshot()));Assert.Equal(enemy,JsonSerializer.Serialize(session.TrainerParty.Snapshot()));Assert.Equal(state,random.Capture());Assert.Equal(0,session.PlayerActiveSlot);Assert.Equal(SpeciesId.Mudkip,session.Battle.Player.Species);Assert.Null(session.LastTrainerDecision);
    }
    [Theory][InlineData(0)][InlineData(5)]public void InvalidSwitchTargetDoesNotInvokePolicyOrAdvanceRandom(int slot)
    {
        var policy=new RecordingPolicy(MoveId.Growl);var session=Session(policy);var random=new Sfc32Random(1);var before=random.Capture();
        Assert.Throws<InvalidOperationException>(()=>session.SwitchPlayer(slot,ref random));Assert.Equal(0,policy.Calls);Assert.Equal(before,random.Capture());Assert.Equal(0,session.PlayerActiveSlot);
    }
    [Fact]public void FailedPlayerMoveDoesNotPublishANewDecisionOrChangeHpPpPartyOrRandom()
    {
        var session=Session(new SourceBackedTrainerActionPolicy());var random=new Sfc32Random(1);var state=random.Capture();var before=JsonSerializer.Serialize(session.PlayerParty.Snapshot());
        Assert.Throws<InvalidOperationException>(()=>session.ResolveTurn(MoveId.WaterGun,ref random));
        Assert.Null(session.LastTrainerDecision);Assert.Equal(state,random.Capture());Assert.Equal(before,JsonSerializer.Serialize(session.PlayerParty.Snapshot()));Assert.Equal(35,session.Battle.OpponentPp[MoveId.Tackle]);
    }
}

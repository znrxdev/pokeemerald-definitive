using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class AiDamageContext093Tests
{
    private static PersistentPokemon Mon(ushort ability=0)=>new(SpeciesId.Mudkip,30,ExperienceTables.For(GrowthRate.MediumSlow,30),NatureId.Hardy,IndividualValues.Max,new(),ability);
    [Theory]
    [InlineData(MoveId.Tackle,0,PrimaryStatusCondition.None,PrimaryStatusCondition.None,null,16)]
    [InlineData(MoveId.Tackle,0,PrimaryStatusCondition.Burn,PrimaryStatusCondition.None,null,8)]
    [InlineData(MoveId.Tackle,62,PrimaryStatusCondition.Burn,PrimaryStatusCondition.None,null,23)]
    [InlineData(MoveId.Facade,0,PrimaryStatusCondition.Burn,PrimaryStatusCondition.None,null,51)]
    [InlineData(MoveId.Facade,62,PrimaryStatusCondition.Burn,PrimaryStatusCondition.None,null,76)]
    [InlineData(MoveId.Hex,0,PrimaryStatusCondition.None,PrimaryStatusCondition.Poison,null,38)]
    [InlineData(MoveId.Venoshock,0,PrimaryStatusCondition.None,PrimaryStatusCondition.Poison,null,38)]
    [InlineData(MoveId.Venoshock,0,PrimaryStatusCondition.None,PrimaryStatusCondition.Burn,null,20)]
    [InlineData(MoveId.Acrobatics,0,PrimaryStatusCondition.None,PrimaryStatusCondition.None,null,41)]
    [InlineData(MoveId.Acrobatics,0,PrimaryStatusCondition.None,PrimaryStatusCondition.None,ItemId.ProtectivePads,21)]
    public void CurrentOwnersSupplyEveryReviewedDamageConditionWithoutMutation(MoveId move,ushort ability,PrimaryStatusCondition userStatus,PrimaryStatusCondition targetStatus,ItemId? item,int expected)
    {
        var state=new BattleState(Mon(),Mon(ability),[MoveId.Withdraw],[move]);
        var target=PartyPokemon.Create(1,Mon(),[new((int)MoveId.Withdraw,40,40)],status:new(targetStatus));
        var data=MoveCatalog.Get(move);var user=PartyPokemon.Create(2,Mon(ability),[new((int)move,data.Pp,data.Pp)],status:new(userStatus),heldItem:item);
        state.SwitchPlayer(target);state.SwitchOpponent(user);
        var before=System.Text.Json.JsonSerializer.Serialize(state.ParticipantSnapshots());
        var decision=new SourceBackedTrainerActionPolicy((TrainerAiFlags)0).Decide(state);
        Assert.Equal(expected,decision.CandidateScores[move]);
        Assert.Equal(before,System.Text.Json.JsonSerializer.Serialize(state.ParticipantSnapshots()));
        Assert.Null(state.CurrentTurnTieIndex);Assert.Empty(state.LastOrderPreparation);
    }
    [Theory]
    [InlineData(0,PrimaryStatusCondition.None,MoveId.Tackle)]
    [InlineData(0,PrimaryStatusCondition.Burn,MoveId.WaterGun)]
    [InlineData(62,PrimaryStatusCondition.Burn,MoveId.Tackle)]
    public void BurnAndGutsCanChangeTheActualDecision(ushort ability,PrimaryStatusCondition status,MoveId expected)
    {
        var state=new BattleState(Mon(),Mon(ability),[MoveId.Withdraw],[MoveId.Tackle,MoveId.WaterGun]);
        state.OpponentStatus.Restore(new(status));
        var decision=new SourceBackedTrainerActionPolicy((TrainerAiFlags)0).Decide(state);
        Assert.Equal(expected,decision.Move);Assert.Equal(35,state.OpponentPp[MoveId.Tackle]);Assert.Equal(25,state.OpponentPp[MoveId.WaterGun]);
    }

}

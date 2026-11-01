using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class TargetHpPower067Tests
{
    private static PersistentPokemon Mon(SpeciesId species=SpeciesId.Treecko,ushort ability=0)=>new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability);
    private static DamageInput Input(MoveId move,ushort hp)=>new(Mon(),Mon(SpeciesId.Mudkip),move,Randomize:false,CurrentHp:1,DefenderHp:hp);
    [Theory][InlineData(MoveId.WringOut,79,120)][InlineData(MoveId.CrushGrip,40,60)][InlineData(MoveId.CrushGrip,41,62)][InlineData(MoveId.HardPress,48,60)][InlineData(MoveId.HardPress,49,62)][InlineData(MoveId.HardPress,79,100)][InlineData(MoveId.WringOut,1,1)][InlineData(MoveId.CrushGrip,0,1)]
    public void CurrentTargetHpFloorsAndUsesMinimumOne(MoveId move,ushort hp,ushort expected)
    {Assert.Equal(expected,SourceConditionalPower067.Intrinsic(MoveCatalog.Get(move),Input(move,hp)).Power);}
    [Theory][InlineData(MoveId.WringOut,40,90)][InlineData(MoveId.WringOut,41,62)][InlineData(MoveId.HardPress,48,90)][InlineData(MoveId.HardPress,49,62)]
    public void DeclaredLargePowerUsesActualTechnicianThreshold(MoveId move,ushort hp,ushort expected)
    {Assert.Equal(expected,SourcePowerRules067.Apply(SourceConditionalPower067.Intrinsic(MoveCatalog.Get(move),Input(move,hp)),101).Power);}
    [Fact]public void TargetDamageContextNeverUsesUsersCurrentHp()
    {var a=Input(MoveId.WringOut,40);Assert.Equal(SourceConditionalPower067.Intrinsic(MoveCatalog.Get(a.Move),a),SourceConditionalPower067.Intrinsic(MoveCatalog.Get(a.Move),a with{CurrentHp=73}));}
    [Fact]public void SpecialWringOutStillTriggersNativeContactDamage()
    {
        var state=new BattleState(Mon(),Mon(SpeciesId.Mudkip,24),[MoveId.WringOut],[MoveId.Withdraw]);var random=new Sfc32Random(0);var turn=state.ResolveTurn(MoveId.WringOut,ref random,MoveId.Withdraw);
        Assert.Equal(MoveCategory.Special,MoveCatalog.Get(MoveId.WringOut).Category);Assert.Equal(64,state.PlayerHp);Assert.NotEmpty(turn.Player.ContactReactions!);
    }
    [Fact]public void TargetHpEstimateUsesCurrentPlayerStateAndDoesNotMutateIt()
    {
        var player=Mon(SpeciesId.Mudkip);var state=new BattleState(player,Mon(ability:101),[MoveId.Withdraw],[MoveId.WringOut]);state.SwitchPlayer(PartyPokemon.Create(1,player,[new((int)MoveId.Withdraw,40,40)],currentHp:40));
        var decision=new SourceBackedTrainerActionPolicy((TrainerAiFlags)0).Decide(state);Assert.Equal(32,decision.CandidateScores[MoveId.WringOut]);Assert.Equal(40,state.PlayerHp);Assert.Equal(5,state.OpponentPp[MoveId.WringOut]);
    }
    [Theory][InlineData(MoveId.WringOut)][InlineData(MoveId.CrushGrip)][InlineData(MoveId.HardPress)]
    public void ReviewedPadsComposeWithTechnicianWithoutPowerOrRngChange(MoveId move)
    {
        var user=Mon(ability:101);var foe=Mon(SpeciesId.Mudkip,24);
        BattleState State(ItemId? item){var state=new BattleState(user,foe,[move],[MoveId.Withdraw]);state.SwitchPlayer(PartyPokemon.Create(1,user,[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:item));return state;}
        var naked=State(null);var padded=State(ItemId.ProtectivePads);var left=new Sfc32Random(0);var right=new Sfc32Random(0);
        var a=naked.ResolveTurn(move,ref left,MoveId.Withdraw);var b=padded.ResolveTurn(move,ref right,MoveId.Withdraw);
        Assert.Equal(a.Player.Damage!.Value.Damage,b.Player.Damage!.Value.Damage);Assert.Equal(left.Capture(),right.Capture());Assert.Equal(64,naked.PlayerHp);Assert.Equal(73,padded.PlayerHp);Assert.Equal(ItemId.ProtectivePads,padded.PlayerHeldItem);
    }
}

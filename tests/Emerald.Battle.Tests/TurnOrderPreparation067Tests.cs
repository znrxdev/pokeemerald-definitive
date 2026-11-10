using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class TurnOrderPreparation067Tests
{
    private static PersistentPokemon Mon(byte level=30,ushort ability=0)=>new(SpeciesId.Mudkip,level,ExperienceTables.MediumSlow(level),NatureId.Hardy,IndividualValues.Max,new(),ability);
    [Theory]
    [InlineData(null,0,1)]
    [InlineData(ItemId.BigRoot,30,2)]
    [InlineData(ItemId.QuickClaw,20,2)]
    [InlineData(ItemId.OranBerry,10,2)]
    [InlineData(ItemId.SitrusBerry,25,2)]
    [InlineData(ItemId.SuperPotion,60,2)]
    [InlineData(ItemId.Repel,100,1)]
    [InlineData(ItemId.XAttack,2,2)]
    [InlineData(ItemId.XDefense,2,2)]
    [InlineData(ItemId.XSpeed,2,2)]
    [InlineData(ItemId.OrangeMail,0,1)]
    [InlineData(ItemId.CheriBerry,0,1)]
    [InlineData((ItemId)516,0,1)] // Pecha Berry
    [InlineData((ItemId)519,10,2)] // Leppa Berry
    [InlineData((ItemId)524,3,2)] // Figy Berry, effective GEN9 healing fraction
    [InlineData((ItemId)550,11,2)] // Occa Berry, TYPE_FIRE
    [InlineData(ItemId.WailmerPail,0,1)]
    public void PreparationConsumesSourceItemThenAbilityDrawEvenWhenNeitherEffectActivates(ItemId? item,byte parameter,int count)
    {
        // include/random.h short-circuits both 0% and 100%.
        var random=new Sfc32Random(36);var oracle=random;byte itemRoll=parameter is 0 or 100?(byte)0:(byte)(100u*oracle.Next16()>>16);byte abilityRoll=(byte)(100u*oracle.Next16()>>16);
        var prepared=SourceTurnOrderRules067.Prepare(0,0,item,MoveId.Tackle,ref random);
        Assert.Equal(parameter,prepared.ItemParameter);Assert.Equal(itemRoll,prepared.ItemRoll);Assert.Equal(abilityRoll,prepared.AbilityRoll);
        Assert.Equal(parameter>0&&itemRoll>=100-parameter,prepared.ItemRollPassed);Assert.Equal(abilityRoll>=70,prepared.AbilityRollPassed);
        Assert.False(prepared.QuickDrawActivated);Assert.Equal(item==ItemId.QuickClaw&&itemRoll>=80,prepared.QuickClawActivated);
        Assert.Equal(oracle.Capture(),random.Capture());Assert.Equal(17u+(uint)count,random.Capture().Counter);
    }
    [Fact]
    public void SitrusIdentityAndEffectiveParameterMatchTheOriginalRatherThanPamtre()
    {
        Assert.Equal(523,(ushort)ItemId.SitrusBerry);Assert.Equal(25,SourceTurnOrderRules067.Parameter(ItemId.SitrusBerry));Assert.Equal(462,(ushort)ItemId.QuickClaw);
    }
    [Fact]
    public void QuickDrawUsesFullHighAbilityIdAndCannotActivateOnStatusMoveButStillDraws()
    {
        bool saw=false;
        for(uint seed=0;seed<100&&!saw;seed++)
        {
            var a=new Sfc32Random(seed);var damage=SourceTurnOrderRules067.Prepare(0,259,null,MoveId.Tackle,ref a);
            var b=new Sfc32Random(seed);var status=SourceTurnOrderRules067.Prepare(0,259,null,MoveId.WorkUp,ref b);
            Assert.Equal(a.Capture(),b.Capture());Assert.False(status.QuickDrawActivated);
            if(damage.AbilityRollPassed){saw=true;Assert.True(damage.QuickDrawActivated);Assert.True(damage.Quick);}
        }
        Assert.True(saw);
    }
    [Fact]
    public void QuickDrawTakesActivationPrecedenceOverClawWithoutSkippingEitherProbabilityDraw()
    {
        bool found=false;
        for(uint seed=0;seed<512&&!found;seed++)
        {
            var random=new Sfc32Random(seed);var oracle=random;oracle.Next16();oracle.Next16();
            var result=SourceTurnOrderRules067.Prepare(0,259,ItemId.QuickClaw,MoveId.Tackle,ref random);Assert.Equal(oracle.Capture(),random.Capture());
            if(result.ItemRollPassed&&result.AbilityRollPassed){found=true;Assert.True(result.QuickDrawActivated);Assert.False(result.QuickClawActivated);}
        }
        Assert.True(found);
    }
    [Theory]
    [InlineData(259,null)]
    [InlineData(0,ItemId.QuickClaw)]
    public void ActualTurnActivationLetsSlowerBattlerActFirstButNeverBeatsHigherMovePriority(ushort ability,ItemId? held)
    {
        bool found=false;
        for(uint seed=0;seed<512&&!found;seed++)
        {
            BattleState Create(MoveId foeMove)
            {
                var battle=new BattleState(Mon(5,ability),Mon(50),[MoveId.Tackle],[foeMove],deferVictoryRewards:true);
                battle.SwitchPlayer(PartyPokemon.Create(1,Mon(5,ability),[new((int)MoveId.Tackle,35,35)],heldItem:held));
                battle.SwitchOpponent(PartyPokemon.Create(2,Mon(50),[new((int)foeMove,MoveCatalog.Get(foeMove).Pp,MoveCatalog.Get(foeMove).Pp)],currentHp:1));return battle;
            }
            var battle=Create(MoveId.Tackle);var random=new Sfc32Random(seed);var turn=battle.ResolveTurn(MoveId.Tackle,ref random,MoveId.Tackle);
            if(!battle.LastOrderPreparation[0].Quick)continue;
            found=true;Assert.Equal(BattleStatus.Won,turn.Status);Assert.True(turn.Player.Executed);Assert.False(turn.Opponent.Executed);Assert.Equal(held,battle.PlayerHeldItem);
            var priority=Create(MoveId.QuickAttack);random=new(seed);var higher=priority.ResolveTurn(MoveId.Tackle,ref random,MoveId.QuickAttack);
            Assert.True(priority.LastOrderPreparation[0].Quick);Assert.Equal(BattleStatus.Lost,higher.Status);Assert.False(higher.Player.Executed);Assert.True(higher.Opponent.Executed);
        }
        Assert.True(found);
    }
    [Fact]
    public void EqualPriorityQuickEffectsUseSpeedWhenBothActivate()
    {
        Assert.True(ActionOrderResolver.PlayerFirst(0,0,20,10,0,playerQuick:true,opponentQuick:true));
        Assert.False(ActionOrderResolver.PlayerFirst(0,0,10,20,0,playerQuick:true,opponentQuick:true));
        Assert.False(ActionOrderResolver.PlayerFirst(0,1,200,10,0,playerQuick:true));
    }
    [Fact]
    public void NonMoveResponseSamplesOnlyTheOpponentsMoveBeforeItsAction()
    {
        var battle=new BattleState(Mon(50),Mon(10),[MoveId.WorkUp],[MoveId.WorkUp]);var random=new Sfc32Random(36);var oracle=random;for(int i=0;i<3;i++)oracle.Next16();
        var turn=battle.ResolveOpponentResponse(MoveId.WorkUp,ref random);Assert.Equal(oracle.Capture(),random.Capture());Assert.Equal(1,Assert.Single(battle.LastOrderPreparation).Actor);Assert.True(turn.Opponent.Executed);Assert.False(turn.Player.Executed);
    }
    [Fact]
    public void UnknownHeldParameterRejectsBeforeAnyTurnRngOrMutation()
    {
        var battle=new BattleState(Mon(),Mon(),[MoveId.WorkUp],[MoveId.WorkUp]);battle.SwitchPlayer(PartyPokemon.Create(1,Mon(),[new((int)MoveId.WorkUp,30,30)],heldItem:(ItemId)65535));
        var random=new Sfc32Random(36);var before=random.Capture();Assert.Throws<KeyNotFoundException>(()=>battle.ResolveTurn(MoveId.WorkUp,ref random,MoveId.WorkUp));
        Assert.Equal(before,random.Capture());Assert.Equal(30,battle.PlayerPp[MoveId.WorkUp]);Assert.Equal(BattleStatus.AwaitingAction,battle.Status);
    }
}

using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class DrainEffects067Tests
{
    private static PersistentPokemon Mon(SpeciesId species,byte level,ushort ability=0)
        =>new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability);
    private static BattleState Duel(MoveId move,ushort playerHp,ushort opponentHp,ItemId? item=null,
        ushort ability=0,SpeciesId opponent=SpeciesId.Zigzagoon,SpeciesId playerSpecies=SpeciesId.Treecko,ushort playerAbility=0)
    {
        var player=Mon(playerSpecies,50,playerAbility);var enemy=Mon(opponent,2,ability);
        var battle=new BattleState(player,enemy,[move],[MoveId.Growl],deferVictoryRewards:true,criticalOptions:new(FirstBattle:true));
        battle.SwitchPlayer(PartyPokemon.Create(1,player,[new MoveState((int)move,10,MoveCatalog.Get(move).Pp)],currentHp:playerHp,heldItem:item));
        battle.SwitchOpponent(PartyPokemon.Create(2,enemy,[new MoveState(45,40,40)],currentHp:opponentHp));
        return battle;
    }
    [Theory]
    [InlineData(MoveId.Absorb)] [InlineData(MoveId.MegaDrain)] [InlineData(MoveId.LeechLife)]
    public void DrainingUsesActualHpLostEvenIfTargetFaints(MoveId move)
    {
        var battle=Duel(move,10,9);var rng=new Sfc32Random(67);
        var turn=battle.ResolveTurn(move,ref rng);
        Assert.Equal(BattleStatus.Won,turn.Status);Assert.True(turn.Player.Damage!.Value.Damage>9);
        Assert.Equal(4,turn.Player.DrainHealHp);Assert.Equal(0,turn.Player.DrainDamageHp);Assert.Equal(14,turn.PlayerHp);
        Assert.Equal(0,turn.OpponentHp);Assert.False(turn.Opponent.Executed);
    }
    [Fact]
    public void BigRootAppliesAfterTheHalfDamageFloor()
    {
        // 9 HP lost => floor(9/2)=4; floor(4*1300/1000)=5.
        var battle=Duel(MoveId.MegaDrain,10,9,ItemId.BigRoot);var rng=new Sfc32Random(67);
        var turn=battle.ResolveTurn(MoveId.MegaDrain,ref rng);
        Assert.Equal(5,turn.Player.DrainHealHp);Assert.Equal(15,turn.PlayerHp);Assert.Equal(ItemId.BigRoot,battle.PlayerHeldItem);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RunAwayDoesNotBlockDamageOrHealingFromDrain(bool userHasAbility)
    {
        ushort ability=BattleConfiguration067.Ability("ABILITY_RUN_AWAY");
        var random=new Sfc32Random(67);
        var controlRandom=new Sfc32Random(67);
        var user=userHasAbility?SpeciesId.Poochyena:SpeciesId.Treecko;
        var control=Duel(MoveId.MegaDrain,10,9,opponent:SpeciesId.Poochyena,playerSpecies:user);
        var battle=Duel(MoveId.MegaDrain,10,9,ability:userHasAbility?(ushort)0:ability,
            opponent:SpeciesId.Poochyena,playerSpecies:user,playerAbility:userHasAbility?ability:(ushort)0);
        var expected=control.ResolveTurn(MoveId.MegaDrain,ref controlRandom);
        var actual=battle.ResolveTurn(MoveId.MegaDrain,ref random);
        Assert.Equal(expected.Player.Damage,actual.Player.Damage);
        Assert.Equal(4,actual.Player.DrainHealHp);
        Assert.Equal(expected.Status,actual.Status);
        Assert.Equal(controlRandom.Capture(),random.Capture());
    }
    [Fact]
    public void OneHpDamageDrainsAtLeastOneAndHealingNeverExceedsMaximum()
    {
        var battle=Duel(MoveId.Absorb,10,1);var rng=new Sfc32Random(67);
        var turn=battle.ResolveTurn(MoveId.Absorb,ref rng);Assert.Equal(1,turn.Player.DrainHealHp);Assert.Equal(11,turn.PlayerHp);
        ushort max=Mon(SpeciesId.Treecko,50).CalculateStats().Hp;
        var capped=Duel(MoveId.MegaDrain,(ushort)(max-1),9);var capTurn=capped.ResolveTurn(MoveId.MegaDrain,ref rng);
        Assert.Equal(1,capTurn.Player.DrainHealHp);Assert.Equal(max,capTurn.PlayerHp);
    }
    [Fact]
    public void LiquidOozeDamagesTheAttackerAndSimultaneousFaintCannotAwardExp()
    {
        var battle=Duel(MoveId.MegaDrain,1,1,ability:64,opponent:SpeciesId.Gulpin);var rng=new Sfc32Random(67);
        var turn=battle.ResolveTurn(MoveId.MegaDrain,ref rng);
        Assert.Equal(0,turn.Player.DrainHealHp);Assert.Equal(1,turn.Player.DrainDamageHp);
        Assert.Equal(BattleStatus.Draw,turn.Status);Assert.Equal(0,turn.PlayerHp);Assert.Equal(0,turn.OpponentHp);Assert.Equal(0u,battle.ExperienceGained);
    }
    [Fact]
    public void MissedDrainDoesNotHealOrSpendExtraRandomDrawsForTheEffect()
    {
        for(uint seed=0;seed<100;seed++)
        {
            var battle=Duel(MoveId.Absorb,10,9);battle.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;
            var rng=new Sfc32Random(seed);var turn=battle.ResolveTurn(MoveId.Absorb,ref rng);
            if(turn.Player.Hit)continue;
            Assert.Equal(0,turn.Player.DrainHealHp);Assert.Equal(0,turn.Player.DrainDamageHp);Assert.Equal(10,turn.PlayerHp);
            Assert.Equal(9,battle.PlayerPp[MoveId.Absorb]);
            var expected=new Sfc32Random(seed);for(int i=0;i<5;i++)expected.Next16();
            Assert.Equal(expected.Capture(),rng.Capture());return;
        }
        throw new Exception("No source accuracy miss found in the fixed seed range.");
    }
    [Fact]
    public void ModernLeechLifeStatsComeFromTheActiveConfiguration()
    {
        var move=MoveCatalog.Get(MoveId.LeechLife);Assert.Equal(80,move.Power);Assert.Equal(10,move.Pp);Assert.Equal(50,move.DrainPercent);
        Assert.True(BattleState.HasPrimaryHandler(MoveId.Absorb));Assert.True(BattleState.HasPrimaryHandler(MoveId.LeechLife));Assert.True(BattleState.HasPrimaryHandler(MoveId.MegaDrain));
    }
}

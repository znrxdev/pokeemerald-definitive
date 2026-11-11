using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class Bounce002Tests
{
    private static PartyPokemon Member(uint id,byte level,MoveId[] moves,
        ushort ability=0,ItemId? item=null,ushort? hp=null)
    {
        var mon=new PersistentPokemon(SpeciesId.Zigzagoon,level,ExperienceTables.MediumFast(level),
            NatureId.Hardy,new(29,31,31,31,31,31),new(),ability);
        return PartyPokemon.Create(id,mon,moves.Select(m=>
            new MoveState((int)m,MoveCatalog.Get(m).Pp,MoveCatalog.Get(m).Pp)),currentHp:hp,heldItem:item);
    }
    private static BattleState Singles(PartyPokemon player,PartyPokemon opponent)
    {
        var battle=new BattleState(player.Pokemon,opponent.Pokemon,player.Moves.Select(m=>(MoveId)m.MoveId),
            opponent.Moves.Select(m=>(MoveId)m.MoveId),deferVictoryRewards:true);
        battle.SwitchPlayer(player);battle.SwitchOpponent(opponent);return battle;
    }

    [Fact]
    public void ChargingUsesPpOnceAvoidsAlwaysHitMovesAndContinuesWithoutPrivateRng()
    {
        var battle=Singles(Member(1,58,[MoveId.Bounce,MoveId.FocusEnergy]),
            Member(2,40,[MoveId.AerialAce,MoveId.QuickAttack]));
        var random=new Sfc32Random(2);
        var charge=battle.ResolveTurn(MoveId.Bounce,ref random,MoveId.AerialAce);
        Assert.Equal(new TwoTurnAction002(true),charge.Player.TwoTurn002);
        Assert.Null(charge.Player.Accuracy);Assert.Null(charge.Player.Damage);
        Assert.True(charge.Opponent.AvoidedAirborne002);
        Assert.Null(charge.Opponent.Accuracy);Assert.Null(charge.Opponent.Damage);
        Assert.Equal(MoveId.Bounce,battle.RequiredMove(true));Assert.True(battle.PlayerAirborne002);
        Assert.Equal((byte)4,battle.PlayerPp[MoveId.Bounce]);
        // Independent STREAM1 recurrence: tie, two Quick Draw preparation,
        // next tie. Charging/airborne target failure have no accuracy/crit draws.
        Assert.Equal(new Sfc32State(624650126,2128936094,3870792716,21,1),random.Capture());
        Assert.Throws<InvalidOperationException>(()=>battle.ValidateVoluntarySwitch002());
        var before=random.Capture();
        Assert.Throws<InvalidOperationException>(()=>battle.ResolveTurn(MoveId.FocusEnergy,ref random,MoveId.AerialAce));
        Assert.Equal(before,random.Capture());
        var strike=battle.ResolveTurn(MoveId.Bounce,ref random,MoveId.QuickAttack);
        Assert.True(strike.Opponent.AvoidedAirborne002); // faster-priority attack comes before landing
        Assert.Equal(new TwoTurnAction002(false),strike.Player.TwoTurn002);
        Assert.True(strike.Player.Hit);Assert.NotNull(strike.Player.Damage);
        var damage=strike.Player.Damage!.Value;
        // Source base power85, level58, Atk57, target Defense50:
        // floor(85*57*25/50/50)+2 = 50, no Flying STAB.
        Assert.Equal((ushort)57,battle.Player.CalculateStats().Attack);
        Assert.Equal((ushort)50,battle.Opponent.CalculateStats().Defense);
        Assert.False(damage.IsCritical);Assert.Equal((uint)(50*damage.RollPercent/100),damage.Damage);
        Assert.False(battle.PlayerAirborne002);Assert.Null(battle.RequiredMove(true));
        Assert.Equal((byte)4,battle.PlayerPp[MoveId.Bounce]);
    }

    [Theory]
    [InlineData(0,true,false)]
    [InlineData(103,false,true)]
    public void PowerHerbIsConsumedOnlyForAnUnsuppressedInitialCharge(ushort ability,bool consumed,bool airborne)
    {
        var battle=Singles(Member(1,58,[MoveId.Bounce],ability:ability,item:ItemId.PowerHerb),
            Member(2,58,[MoveId.FocusEnergy]));
        var random=new Sfc32Random(2);
        var first=battle.ResolveTurn(MoveId.Bounce,ref random,MoveId.FocusEnergy);
        Assert.Equal(consumed,first.Player.TwoTurn002!.UsedPowerHerb);
        Assert.Equal(airborne,first.Player.TwoTurn002.Charging);
        Assert.Equal(airborne,battle.PlayerAirborne002);
        Assert.Equal(consumed?null:ItemId.PowerHerb,battle.PlayerHeldItem);
        Assert.Equal((byte)4,battle.PlayerPp[MoveId.Bounce]);
        Assert.Equal(consumed,first.Player.Damage is not null);
        Assert.Equal(consumed?null:ItemId.PowerHerb,battle.ParticipantSnapshots()[0].Member.HeldItem);
    }

    [Fact]
    public void ProtectOnlyChecksTheStrikeAndNeverPreventsChargingOrDoubleChargesPp()
    {
        var battle=Singles(Member(1,58,[MoveId.Bounce]),Member(2,40,[MoveId.Protect,MoveId.FocusEnergy],ability:46));
        var random=new Sfc32Random(2);
        var first=battle.ResolveTurn(MoveId.Bounce,ref random,MoveId.FocusEnergy);
        Assert.True(first.Player.TwoTurn002!.Charging);
        Assert.Equal((byte)3,battle.PlayerPp[MoveId.Bounce]);
        var second=battle.ResolveTurn(MoveId.Bounce,ref random,MoveId.Protect);
        Assert.True(second.Player.BlockedByProtection);Assert.False(second.Player.TwoTurn002!.Charging);
        Assert.Null(second.Player.Damage);Assert.Null(battle.RequiredMove(true));
        Assert.Equal((byte)3,battle.PlayerPp[MoveId.Bounce]);
    }

    [Fact]
    public void ASecondTurnFlinchReturnsTheBattlerAndPreservesTheAlreadyDeductedPp()
    {
        var battle=Singles(Member(1,58,[MoveId.Bounce]),Member(2,40,[MoveId.FocusEnergy]));
        var random=new Sfc32Random(2);
        battle.ResolveTurn(MoveId.Bounce,ref random,MoveId.FocusEnergy);
        battle.PlayerVolatile.TryApplyFlinch(false);
        var cancel=battle.ResolveTurn(MoveId.Bounce,ref random,MoveId.FocusEnergy);
        Assert.True(cancel.Player.PreventedByFlinch);Assert.False(cancel.Player.Executed);
        Assert.False(cancel.Player.TwoTurn002!.Charging);Assert.False(battle.PlayerAirborne002);
        Assert.Null(battle.RequiredMove(true));Assert.Equal((byte)4,battle.PlayerPp[MoveId.Bounce]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NoGuardOnEitherParticipantStillAllowsHitsAgainstTheAirborneTarget(bool user)
    {
        var battle=Singles(Member(1,58,[MoveId.Bounce],ability:user?(ushort)0:(ushort)99),
            Member(2,40,[MoveId.AerialAce],ability:user?(ushort)99:(ushort)0));
        var random=new Sfc32Random(2);
        var first=battle.ResolveTurn(MoveId.Bounce,ref random,MoveId.AerialAce);
        Assert.False(first.Opponent.AvoidedAirborne002);
        Assert.True(first.Opponent.Hit);Assert.True(first.Opponent.Damage!.Value.Damage>0);
    }

    [Fact]
    public void TheOpponentUsesTheSameLockAndAChargeCanFinishAtZeroPp()
    {
        var enemy=Member(2,58,[MoveId.Bounce]) with { Moves=[new((int)MoveId.Bounce,1,5)] };
        var battle=Singles(Member(1,40,[MoveId.FocusEnergy]),enemy);
        var random=new Sfc32Random(2);
        battle.ResolveTurn(MoveId.FocusEnergy,ref random,MoveId.Bounce);
        Assert.Equal((byte)0,battle.OpponentPp[MoveId.Bounce]);
        Assert.Equal(MoveId.Bounce,battle.RequiredMove(false));
        var next=battle.ResolveTurn(MoveId.FocusEnergy,ref random);
        Assert.True(next.Opponent.Executed);Assert.False(next.Opponent.TwoTurn002!.Charging);
        Assert.Null(battle.RequiredMove(false));Assert.False(battle.OpponentAirborne002);
    }

    [Fact]
    public void CapturePreparationIsRejectedBeforeAnyTurnOrRandomConsumption()
    {
        var battle=Singles(Member(1,40,[MoveId.FocusEnergy]),Member(2,58,[MoveId.Bounce]));
        var random=new Sfc32Random(2);
        battle.ResolveTurn(MoveId.FocusEnergy,ref random,MoveId.Bounce);
        var before=random.Capture();
        Assert.Throws<InvalidOperationException>(()=>battle.PrepareCaptureTurn(ItemId.PokeBall,new(0,0),random));
        Assert.Equal(before,random.Capture());Assert.True(battle.OpponentAirborne002);
        Assert.Equal(BattleStatus.AwaitingAction,battle.Status);
    }

    [Theory]
    [InlineData(54)]
    [InlineData(100)]
    [InlineData(177)]
    [InlineData(185)]
    [InlineData(256)]
    public void UnreviewedOrderExtraStrikeOrSuppressionIsAtomic(ushort ability)
    {
        var battle=Singles(Member(1,58,[MoveId.Bounce],ability:ability,item:ItemId.PowerHerb),
            Member(2,40,[MoveId.FocusEnergy]));
        var random=new Sfc32Random(2);var before=random.Capture();
        Assert.Throws<NotSupportedException>(()=>battle.ResolveTurn(MoveId.Bounce,ref random,MoveId.FocusEnergy));
        Assert.Equal(before,random.Capture());Assert.Equal(ItemId.PowerHerb,battle.PlayerHeldItem);
        Assert.Equal((byte)5,battle.PlayerPp[MoveId.Bounce]);Assert.Null(battle.RequiredMove(true));
    }

    [Fact]
    public void SpitUpRejectsSourceParentalBond185AndDoesNotConfuseItWithToughClaws181()
    {
        foreach(ushort ability in new ushort[]{185,181})
        {
            var battle=Singles(Member(1,40,[MoveId.Stockpile,MoveId.SpitUp],ability:ability),
                Member(2,58,[MoveId.FocusEnergy]));
            var random=new Sfc32Random(2);
            battle.ResolveTurn(MoveId.Stockpile,ref random,MoveId.FocusEnergy);
            var before=random.Capture();
            if(ability==185)
            {
                Assert.Throws<NotSupportedException>(()=>battle.ResolveTurn(MoveId.SpitUp,ref random,MoveId.FocusEnergy));
                Assert.Equal(before,random.Capture());Assert.Equal((byte)10,battle.PlayerPp[MoveId.SpitUp]);
            }
            else Assert.True(battle.ResolveTurn(MoveId.SpitUp,ref random,MoveId.FocusEnergy).Player.Hit);
        }
    }
}

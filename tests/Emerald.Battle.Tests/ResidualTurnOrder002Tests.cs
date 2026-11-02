using Emerald.Core;

namespace Emerald.Battle.Tests;

/// <summary>
/// Independent contracts for battle_end_turn.c HandleEndTurnOrder/Poison/Burn,
/// battle_scripts_1.s BattleScript_DoTurnDmg's immediate checkteamslost, and
/// battle_main.c sBattlerOrders. These are controlled domain inputs, not campaign
/// or autonomous-play evidence. Expected RNG states were calculated with scalar
/// uint SFC32 arithmetic, not by asking the battle under test for its answer.
/// </summary>
public sealed class ResidualTurnOrder002Tests
{
    private static PersistentPokemon Mon() => new(SpeciesId.Mudkip,20,
        ExperienceTables.For(GrowthRate.MediumSlow,20),NatureId.Hardy,
        IndividualValues.Max,new(),0);

    private static PartyPokemon Member(uint identity,ushort hp=1,
        PrimaryStatusCondition status=PrimaryStatusCondition.Poison)
        =>PartyPokemon.Create(identity,Mon(),[new((int)MoveId.FocusEnergy,30,30)],
            status:new(status),currentHp:hp);

    private static BattleState Battle(ushort playerHp=1,ushort opponentHp=1,
        PrimaryStatusCondition playerStatus=PrimaryStatusCondition.Poison,
        PrimaryStatusCondition opponentStatus=PrimaryStatusCondition.Poison)
    {
        var battle=new BattleState(Mon(),Mon(),[MoveId.FocusEnergy],[MoveId.FocusEnergy],deferVictoryRewards:true);
        battle.SwitchPlayer(Member(1,playerHp,playerStatus));
        battle.SwitchOpponent(Member(2,opponentHp,opponentStatus));
        return battle;
    }

    private static Sfc32Random Random(uint c=0)
    {
        var random=new Sfc32Random(0);
        random.Restore(new Sfc32State(0,0,c,1,1));
        return random;
    }

    private static void AssertFourDraws(Sfc32Random random)
    {
        // No items: action tie + Quick Draw chance for each actor + end-turn tie.
        // Focus Energy, Poison/Burn and checkteamslost add no random draws.
        // From(0,0,0,1), outputs are1,2,12,18874399; state after draw4 below.
        Assert.Equal(new Sfc32State(18911250,37758060,2191525919,5,1),random.Capture());
        Assert.Equal(56669315u,random.Next32());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FirstPoisonFaintEndsACompleteSideBeforeTheOtherResidual(bool playerFaster)
    {
        var battle=Battle();
        if(playerFaster)battle.PlayerStages[Stat.Speed]=7;
        else battle.OpponentStages[Stat.Speed]=7;
        var random=Random();

        var turn=battle.ResolveTurn(MoveId.FocusEnergy,ref random,MoveId.FocusEnergy);

        // Mudkip L20 IV31 has56HP and27Speed; +1Speed is40. Both moves are
        // self-targeted and harmless. First poison tick is floor(56/8)=7.
        Assert.Equal(playerFaster?BattleStatus.Lost:BattleStatus.Won,turn.Status);
        Assert.Equal((ushort)(playerFaster?0:1),turn.PlayerHp);
        Assert.Equal((ushort)(playerFaster?1:0),turn.OpponentHp);
        Assert.Equal(playerFaster?PrimaryStatusCondition.None:PrimaryStatusCondition.Poison,battle.PlayerStatus.Condition);
        Assert.Equal(playerFaster?PrimaryStatusCondition.Poison:PrimaryStatusCondition.None,battle.OpponentStatus.Condition);
        Assert.True(turn.Player.Executed);Assert.True(turn.Opponent.Executed);
        Assert.Equal((byte)29,battle.PlayerPp[MoveId.FocusEnergy]);
        Assert.Equal((byte)29,battle.OpponentPp[MoveId.FocusEnergy]);
        AssertFourDraws(random);
    }

    [Theory]
    [InlineData(true,PrimaryStatusCondition.Poison)]
    [InlineData(false,PrimaryStatusCondition.Poison)]
    [InlineData(true,PrimaryStatusCondition.ToxicPoison)]
    [InlineData(false,PrimaryStatusCondition.ToxicPoison)]
    public void PoisonPhasePrecedesBurnEvenWhenBurnedBattlerIsFaster(bool playerPoisoned,PrimaryStatusCondition poison)
    {
        var battle=Battle(playerStatus:playerPoisoned?poison:PrimaryStatusCondition.Burn,
            opponentStatus:playerPoisoned?PrimaryStatusCondition.Burn:poison);
        if(playerPoisoned)battle.OpponentStages[Stat.Speed]=7;
        else battle.PlayerStages[Stat.Speed]=7;
        var random=Random();

        var turn=battle.ResolveTurn(MoveId.FocusEnergy,ref random,MoveId.FocusEnergy);

        Assert.Equal(playerPoisoned?BattleStatus.Lost:BattleStatus.Won,turn.Status);
        Assert.Equal((ushort)(playerPoisoned?0:1),turn.PlayerHp);
        Assert.Equal((ushort)(playerPoisoned?1:0),turn.OpponentHp);
        Assert.Equal(playerPoisoned?PrimaryStatusCondition.None:PrimaryStatusCondition.Burn,battle.PlayerStatus.Condition);
        Assert.Equal(playerPoisoned?PrimaryStatusCondition.Burn:PrimaryStatusCondition.None,battle.OpponentStatus.Condition);
        AssertFourDraws(random);
    }

    [Fact]
    public void NonlethalResidualsPreservePrimaryStatusAndUseTruncatedSourceDamage()
    {
        var battle=Battle(50,50,PrimaryStatusCondition.ToxicPoison,PrimaryStatusCondition.Burn);
        battle.PlayerStatus.Restore(new(PrimaryStatusCondition.ToxicPoison,ToxicCounter:2));
        var random=Random();

        var turn=battle.ResolveTurn(MoveId.FocusEnergy,ref random,MoveId.FocusEnergy);

        // 56HP: Toxic tick3 = floor(56/16)*3=9, not floor(56*3/16)=10.
        // Configured GEN9 burn = floor(56/16)=3. Neither status is cured.
        Assert.Equal(BattleStatus.AwaitingAction,turn.Status);
        Assert.Equal((ushort)41,turn.PlayerHp);Assert.Equal((ushort)47,turn.OpponentHp);
        Assert.Equal(new PersistentStatus(PrimaryStatusCondition.ToxicPoison,3),battle.PlayerPersistentStatus);
        Assert.Equal(new PersistentStatus(PrimaryStatusCondition.Burn),battle.OpponentPersistentStatus);
        AssertFourDraws(random);
    }

    [Theory]
    [InlineData(0u,0,BattleStatus.Lost)]
    [InlineData(56u,6,BattleStatus.Won)]
    public void EqualSpeedResidualUsesNewEndTurnTieInsteadOfTheEarlierActionTie(uint initialC,int nextTie,BattleStatus status)
    {
        var battle=Battle();var random=Random(initialC);

        var turn=battle.ResolveTurn(MoveId.FocusEnergy,ref random,MoveId.FocusEnergy);

        // sBattlerOrders[0]={0,1,2,3}; [6]={1,0,2,3}. Both initial action
        // ties are0. With c56, draw4 is1078424023, so floor(24*16455/65536)=6.
        Assert.Equal(0,battle.CurrentTurnTieIndex);
        Assert.Equal(nextTie,battle.NextTurnTieIndex);
        Assert.Equal(status,turn.Status);
        Assert.Equal((ushort)(status==BattleStatus.Lost?0:1),turn.PlayerHp);
        Assert.Equal((ushort)(status==BattleStatus.Lost?1:0),turn.OpponentHp);
        if(initialC==0)AssertFourDraws(random);
        else
        {
            Assert.Equal(new Sfc32State(19358258,1883256608,72825303,5,1),random.Capture());
            Assert.Equal(1902614871u,random.Next32());
        }
    }

    private sealed class FocusPolicy : ITrainerActionPolicy
    {
        public MoveId SelectMove(BattleState battle)=>MoveId.FocusEnergy;
    }

    [Fact]
    public void LivingReservesAllowBothResidualFaintsAndOneSimultaneousReplacementBoundary()
    {
        var player=new PartyState([Member(1),Member(2,56,PrimaryStatusCondition.None)]);
        var opponent=new PartyState([Member(3),Member(4,56,PrimaryStatusCondition.None)]);
        player.SelectActive(0);opponent.SelectActive(0);
        var state=new Sfc32State(0,0,0,1,1);
        var projected=new TrainerPartyProjection(opponent,state,state,"Controlled residual boundary, not authentic trainer generation");
        var session=new TrainerBattleSession(player,projected,new FocusPolicy(),playerLevelUpLearnset:[]);
        session.Battle.PlayerStages[Stat.Speed]=7;
        var beforeExperience=player.Slots[1]!.Pokemon.Experience;var random=Random();

        var turn=session.ResolveTurn(MoveId.FocusEnergy,ref random);

        // The first active's faint is not a team loss while its healthy reserve
        // remains. The other poison tick therefore still resolves this turn.
        Assert.Equal(BattleStatus.Draw,turn.Status);
        Assert.Equal((ushort)0,turn.PlayerHp);Assert.Equal((ushort)0,turn.OpponentHp);
        Assert.Equal(TrainerBattlePhase.AwaitingSimultaneousReplacement,session.Phase);
        Assert.True(player.Slots[0]!.IsFainted);Assert.True(opponent.Slots[0]!.IsFainted);
        Assert.Equal(PersistentStatus.Healthy,player.Slots[0]!.Status);
        Assert.Equal(PersistentStatus.Healthy,opponent.Slots[0]!.Status);
        Assert.Equal((byte)29,player.Slots[0]!.Moves[0].CurrentPp);
        Assert.Equal((byte)29,opponent.Slots[0]!.Moves[0].CurrentPp);
        Assert.Equal(beforeExperience,player.Slots[1]!.Pokemon.Experience);
        AssertFourDraws(random);

        var beforeReplacement=random.Capture();session.ForceSwitchPlayer(1);
        Assert.Equal(TrainerBattlePhase.Active,session.Phase);
        Assert.Equal(BattleStatus.AwaitingAction,session.Battle.Status);
        Assert.Equal(1,player.ActiveSlot);Assert.Equal(1,opponent.ActiveSlot);
        Assert.Equal(2u,player.Active!.Personality);Assert.Equal(4u,opponent.Active!.Personality);
        Assert.Equal((ushort)56,session.Battle.PlayerHp);Assert.Equal((ushort)56,session.Battle.OpponentHp);
        session.PrepareEntryEvents109(ref random);
        Assert.Equal(beforeReplacement,random.Capture());
        Assert.Equal(beforeExperience,player.Slots[1]!.Pokemon.Experience);
        Assert.Single(session.ExperienceAwardedByTrainerSlot);
        Assert.Equal(0u,session.ExperienceAwardedByTrainerSlot[0]);
    }
}

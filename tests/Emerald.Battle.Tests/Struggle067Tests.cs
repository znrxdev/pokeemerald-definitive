using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class Struggle067Tests
{
    private static PersistentPokemon Mon(SpeciesId species=SpeciesId.Mudkip,byte level=10)
        =>new(species,level,ExperienceTables.MediumSlow(level),NatureId.Hardy,IndividualValues.Max,new(0,0,0,0,0,0),0);
    private static BattleState Duel(byte level=10)=>new(Mon(level:level),Mon(SpeciesId.Nosepass,100),[MoveId.Tackle],[MoveId.Growl],deferVictoryRewards:true,criticalOptions:new(FirstBattle:true));

    // Reviewed source vectors: Mudkip base HP=50, IV=31/EV=0/Hardy; recoil
    // battle_set_effect.c HandleSetEffectRecoilHp25 with B_STRUGGLE_RECOIL=9.
    [Theory]
    [InlineData(5,21,5)] [InlineData(6,23,6)] [InlineData(7,26,7)]
    [InlineData(8,28,7)] [InlineData(9,30,8)] [InlineData(10,33,8)]
    public void ExhaustedMovesUseTypelessStruggleWithSourceRoundedRecoil(byte level,ushort maxHp,ushort recoil)
    {
        var battle=Duel(level);battle.PlayerPp[MoveId.Tackle]=0;
        Assert.Equal(maxHp,battle.PlayerHp);
        Assert.Equal(new[]{MoveId.Struggle},battle.PlayerActionMoves);
        var damage=battle.UseMove(MoveId.Struggle,new Sfc32Random(67));
        Assert.Equal(1,damage.TypeMultiplier);
        Assert.Equal(maxHp-recoil,battle.PlayerHp);
        Assert.True(damage.Damage>0);
        Assert.Equal(0,battle.PlayerPp[MoveId.Tackle]);
        Assert.False(battle.PlayerPp.ContainsKey(MoveId.Struggle));
    }

    [Fact]
    public void StruggleIsRejectedWhileAnyKnownMoveHasPpAndConsumesNothing()
    {
        var battle=Duel();var rng=new Sfc32Random(67);var before=rng.Capture();
        Assert.Throws<InvalidOperationException>(()=>battle.ResolveTurn(MoveId.Struggle,ref rng));
        Assert.Equal(before,rng.Capture());Assert.Equal(BattleStatus.AwaitingAction,battle.Status);
        Assert.Equal(35,battle.PlayerPp[MoveId.Tackle]);
    }

    [Fact]
    public void ExhaustedOpponentFallsBackAndPreservesActualLearnedPp()
    {
        var battle=new BattleState(Mon(),Mon(SpeciesId.Nosepass),[MoveId.Tackle],[MoveId.Growl]);battle.OpponentPp[MoveId.Growl]=0;var rng=new Sfc32Random(67);
        var result=battle.ResolveTurn(MoveId.Tackle,ref rng);
        Assert.Equal(MoveId.Struggle,result.Opponent.Move);
        Assert.True(result.Opponent.RecoilHp>0);
        Assert.Equal(0,battle.OpponentPp[MoveId.Growl]);
        Assert.Equal(34,battle.PlayerPp[MoveId.Tackle]);
    }

    [Fact]
    public void StatusOnlyOpponentIsAValidActionAndDoesNotTriggerStruggle()
    {
        var battle=Duel();var rng=new Sfc32Random(67);
        var result=battle.ResolveTurn(MoveId.Tackle,ref rng);
        Assert.Equal(MoveId.Growl,result.Opponent.Move);
        Assert.Equal(39,battle.OpponentPp[MoveId.Growl]);
    }

    [Fact]
    public void StruggleAccuracyConsumesNoRngAndNoStabOrTypeResistanceApplies()
    {
        var battle=Duel();battle.PlayerPp[MoveId.Tackle]=0;
        battle.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;battle.OpponentAccuracyStages[AccuracyStat.Evasion]=12;
        var rng=new Sfc32Random(67);var expected=rng;expected.Next16();
        var damage=battle.UseMove(MoveId.Struggle,rng);
        Assert.Equal(expected.State,damage.RandomState);
        var raw=DamageCalculator.CalculateRaw(10,battle.Player.CalculateStats().Attack,battle.Opponent.CalculateStats().Defense,MoveCatalog.Get(MoveId.Struggle),false,false,1,rng);
        Assert.Equal(raw.Damage,damage.Damage);
    }

    [Fact]
    public void RecoilOnTargetFaintResolvesSimultaneousFaintAsDrawWithoutRewards()
    {
        var battle=new BattleState(Mon(level:100),Mon(SpeciesId.Zigzagoon,1),[MoveId.Tackle],[MoveId.Growl]);
        battle.SwitchPlayer(PartyPokemon.Create(1,battle.Player,[new MoveState(33,0,35)],currentHp:1));
        var rng=new Sfc32Random(67);var turn=battle.ResolveTurn(MoveId.Struggle,ref rng);
        Assert.Equal(BattleStatus.Draw,turn.Status);Assert.Equal(0,turn.PlayerHp);Assert.Equal(0,turn.OpponentHp);
        Assert.Equal(1,turn.Player.RecoilHp);Assert.False(turn.Opponent.Executed);
        Assert.Equal(0u,battle.ExperienceGained);Assert.False(battle.CurrentOpponentRewarded);
    }

    [Fact]
    public void PartyStruggleKeepsIdentityAndNeverAddsFallbackMoveToSave()
    {
        var member=PartyPokemon.Create(0x670067,Mon(),[new MoveState(33,0,35)]);
        var party=new PartyState([member]);party.SelectActive(0);
        var session=new PartyBattleSession(party,Mon(SpeciesId.Nosepass,100),[MoveId.Growl]);
        var rng=new Sfc32Random(67);session.ResolveTurn(MoveId.Struggle,ref rng);
        var result=session.Snapshot().Slots[0]!;
        Assert.Equal(member.Personality,result.Personality);
        Assert.Equal(33,result.Moves.Single().MoveId);Assert.Equal(0,result.Moves.Single().CurrentPp);
        Assert.True(result.Hp<member.CurrentHp);
    }

    [Fact]
    public void SleepingStruggleUserDoesNotPayRecoilOrPp()
    {
        var battle=Duel();battle.PlayerPp[MoveId.Tackle]=0;var rng=new Sfc32Random(67);
        battle.PlayerStatus.Restore(new(PrimaryStatusCondition.Sleep,SleepTurns:2));
        var hp=battle.PlayerHp;var turn=battle.ResolveTurn(MoveId.Struggle,ref rng);
        Assert.False(turn.Player.Executed);Assert.Equal(0,turn.Player.RecoilHp);Assert.Equal(hp,battle.PlayerHp);
    }

    [Fact]
    public void SwitchingUpdatesMoveMenuAndPreservesPpUpCapacity()
    {
        var first=PartyPokemon.Create(1,Mon(),[new MoveState(33,40,56)]);
        var second=PartyPokemon.Create(2,Mon(SpeciesId.Torchic),[new MoveState(52,20,40)]);
        var party=new PartyState([first,second]);party.SelectActive(0);
        var session=new PartyBattleSession(party,Mon(SpeciesId.Nosepass),[MoveId.Growl]);
        var rng=new Sfc32Random(67);session.SwitchActive(1,ref rng);
        Assert.Equal(new[]{MoveId.Ember},session.Battle.PlayerMoves);
        session.ResolveTurn(MoveId.Ember,ref rng);
        var slots=session.Snapshot().Slots;
        Assert.Equal(56,slots[0]!.Moves[0].MaxPp);Assert.Equal(40,slots[0]!.Moves[0].CurrentPp);
        Assert.Equal(40,slots[1]!.Moves[0].MaxPp);Assert.Equal(19,slots[1]!.Moves[0].CurrentPp);
    }

    [Fact]
    public void BothTrainerPoliciesSelectFallbackWhenOpponentPpIsEmpty()
    {
        var battle=Duel();battle.OpponentPp[MoveId.Growl]=0;
        Assert.Equal(MoveId.Struggle,new FirstAvailableDamagingMovePolicy().SelectMove(battle));
        Assert.Equal(MoveId.Struggle,new SourceBackedTrainerActionPolicy().SelectMove(battle));
    }
}

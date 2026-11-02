using Emerald.Core;
using System.Text.Json;

namespace Emerald.Battle.Tests;

/// <summary>
/// Directed state fixtures for the source ALL_MOVES_BAD branch. They do not
/// claim native trainer generation, complete switch AI, or campaign gameplay.
/// </summary>
public sealed class TrainerVoluntarySwitch002Tests
{
    private static PartyPokemon Member(uint identity,SpeciesId species,params MoveId[] moves)
    {
        var mon=new PersistentPokemon(species,30,21760,NatureId.Hardy,IndividualValues.Max,new(),0);
        return PartyPokemon.Create(identity,mon,moves.Select(move=>new MoveState((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)))
            with{OriginalTrainerId=0x12345678};
    }

    private static (TrainerBattleSession Session,SourceBackedTrainerActionPolicy Policy) Create(
        bool usefulCurrentStatus=false,bool healthyReserve=true,bool twoReserves=false)
    {
        // Tackle cannot affect Ghost. Peck can; Water Gun can hit either
        // outgoing Zigzagoon or incoming Taillow, identifying the real target.
        var players=new PartyState([
            Member(100,SpeciesId.Duskull,MoveId.WaterGun),
            Member(101,SpeciesId.Mudkip,MoveId.WaterGun)]);
        players.SelectActive(0);
        var outgoing=Member(200,SpeciesId.Zigzagoon,MoveId.Tackle)with{CurrentHp=31};
        if(usefulCurrentStatus)outgoing=outgoing with{Moves=[..outgoing.Moves,new((int)MoveId.Growl,40,40)]};
        var incoming=Member(201,SpeciesId.Taillow,MoveId.Peck);
        if(!healthyReserve)incoming=incoming with{CurrentHp=0};
        var trainers=new PartyState(twoReserves?[outgoing,incoming,Member(202,SpeciesId.Taillow,MoveId.Peck)]:[outgoing,incoming]);
        trainers.SelectActive(0);
        var state=new Sfc32Random(17).Capture();
        var projection=new TrainerPartyProjection(trainers,state,state,"Directed ALL_MOVES_BAD fixture, not source trainer generation.");
        var policy=new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove,sourceCheckBadMoveV2:true);
        var session=new TrainerBattleSession(players,projection,policy);
        var random=new Sfc32Random(18);session.PrepareEntryEvents109(ref random);
        return(session,policy);
    }

    [Fact]
    public void SwitchReadChoosesTheOnlyEffectiveReserveWithoutMutatingOrDrawing()
    {
        var(session,policy)=Create();
        var players=JsonSerializer.Serialize(session.PlayerParty.Snapshot());
        var trainers=JsonSerializer.Serialize(session.TrainerParty.Snapshot());
        var active=JsonSerializer.Serialize(session.Battle.ParticipantSnapshots());
        var random=new Sfc32Random(12);var initial=random.Capture();
        for(int repeat=0;repeat<3;repeat++)Assert.Equal(1,policy.SelectSingleReserveSwitch002(session.Battle,session.TrainerParty));
        Assert.Equal(initial,random.Capture());
        Assert.Equal(players,JsonSerializer.Serialize(session.PlayerParty.Snapshot()));
        Assert.Equal(trainers,JsonSerializer.Serialize(session.TrainerParty.Snapshot()));
        Assert.Equal(active,JsonSerializer.Serialize(session.Battle.ParticipantSnapshots()));
        Assert.Null(session.LastTrainerSwitch002);
        Assert.Null(session.LastTrainerDecision);
    }

    [Fact]
    public void TrainerSwitchesBeforeThePlayerAttackAndSpendsNoOutgoingMovePp()
    {
        var(session,_)=Create();
        var outgoing=session.TrainerParty.Slots[0]!;
        var incoming=session.TrainerParty.Slots[1]!;
        var player=session.PlayerParty.Active!;
        var random=new Sfc32Random(21);
        var turn=session.ResolveTurn(MoveId.WaterGun,ref random);

        Assert.Equal(1,session.TrainerActiveSlot);
        Assert.Equal(SpeciesId.Taillow,session.Battle.Opponent.Species);
        Assert.Equal(outgoing.Personality,session.TrainerParty.Slots[0]!.Personality);
        Assert.Equal(outgoing.OriginalTrainerId,session.TrainerParty.Slots[0]!.OriginalTrainerId);
        Assert.Equal(outgoing.Pokemon,session.TrainerParty.Slots[0]!.Pokemon);
        Assert.Equal(outgoing.CurrentHp,session.TrainerParty.Slots[0]!.CurrentHp);
        Assert.Equal(35,session.TrainerParty.Slots[0]!.Moves[0].CurrentPp);
        Assert.Equal(incoming.Personality,session.TrainerParty.Active!.Personality);
        Assert.Equal(incoming.OriginalTrainerId,session.TrainerParty.Active.OriginalTrainerId);
        Assert.Equal(incoming.Pokemon,session.TrainerParty.Active.Pokemon);
        Assert.True(turn.Player.Executed);
        Assert.Equal(MoveId.WaterGun,turn.Player.Move);
        Assert.True(turn.Player.Damage!.Value.Damage>0);
        Assert.Equal(incoming.CurrentHp-turn.Player.Damage.Value.Damage,(uint)session.TrainerParty.Active.CurrentHp);
        Assert.True(session.TrainerParty.Active.CurrentHp>0);
        Assert.False(turn.Opponent.Executed);
        Assert.Null(turn.Opponent.Move);
        Assert.Equal(35,session.TrainerParty.Active.Moves[0].CurrentPp);
        Assert.Equal(player.CurrentHp,session.PlayerParty.Active!.CurrentHp);
        Assert.Equal(24,session.PlayerParty.Active.Moves[0].CurrentPp);
        Assert.Equal(TrainerBattlePhase.Active,session.Phase);
        Assert.Equal(BattleStatus.AwaitingAction,turn.Status);
        Assert.Null(session.LastTrainerDecision);
        Assert.Equal(new TrainerSwitchDecision002(0,1,"source-all-moves-bad-single-reserve-known-state-v2"),session.LastTrainerSwitch002);
        Assert.Empty(session.ExperienceAwardedByTrainerSlot);
    }

    [Fact]
    public void IncomingCombatLocalStateDoesNotInheritTheOutgoingBoostsOrVolatiles()
    {
        var(session,_)=Create();
        session.Battle.OpponentStages[Stat.Defense]=12;
        session.Battle.OpponentAccuracyStages[AccuracyStat.Evasion]=12;
        session.Battle.OpponentVolatile.TryApplyFocusEnergy();
        session.Battle.OpponentVolatile.TryApplyConfusion(4);
        var random=new Sfc32Random(22);
        session.ResolveTurn(MoveId.WaterGun,ref random);
        Assert.Equal(1,session.TrainerActiveSlot);
        Assert.Equal((byte)6,session.Battle.OpponentStages[Stat.Defense]);
        Assert.Equal((byte)6,session.Battle.OpponentAccuracyStages[AccuracyStat.Evasion]);
        Assert.False(session.Battle.OpponentVolatile.FocusEnergy);
        Assert.Equal((byte)0,session.Battle.OpponentVolatile.ConfusionTurns);
    }

    [Fact]
    public void InvalidPlayerCommandDoesNotPartiallySwitchEitherPartyOrCommitRandom()
    {
        var(session,_)=Create();
        var players=JsonSerializer.Serialize(session.PlayerParty.Snapshot());
        var trainers=JsonSerializer.Serialize(session.TrainerParty.Snapshot());
        var active=JsonSerializer.Serialize(session.Battle.ParticipantSnapshots());
        var random=new Sfc32Random(23);var initial=random.Capture();
        Assert.Throws<InvalidOperationException>(()=>session.ResolveTurn(MoveId.Ember,ref random));
        Assert.Equal(initial,random.Capture());
        Assert.Equal(players,JsonSerializer.Serialize(session.PlayerParty.Snapshot()));
        Assert.Equal(trainers,JsonSerializer.Serialize(session.TrainerParty.Snapshot()));
        Assert.Equal(active,JsonSerializer.Serialize(session.Battle.ParticipantSnapshots()));
        Assert.Equal(0,session.TrainerActiveSlot);
        Assert.Null(session.LastTrainerSwitch002);
        Assert.Null(session.LastResolvedTurn);
    }

    [Fact]
    public void AUsefulCurrentStatusPreventsAllMovesBadFromFiring()
    {
        var(session,policy)=Create(usefulCurrentStatus:true);
        Assert.Null(policy.SelectSingleReserveSwitch002(session.Battle,session.TrainerParty));
        Assert.Equal(0,session.TrainerActiveSlot);
    }

    [Fact]
    public void FaintedReserveIsNotEligibleAndDoesNotCauseAFalseSwitch()
    {
        var(session,policy)=Create(healthyReserve:false);
        Assert.Null(policy.SelectSingleReserveSwitch002(session.Battle,session.TrainerParty));
        Assert.False(session.TrainerHasReserve);
        Assert.Equal(0,session.TrainerActiveSlot);
    }

    [Fact]
    public void MultipleReservesRemainOutsideTheReviewedSingleCandidateContract()
    {
        var(session,policy)=Create(twoReserves:true);
        Assert.Null(policy.SelectSingleReserveSwitch002(session.Battle,session.TrainerParty));
        Assert.Equal(0,session.TrainerActiveSlot);
    }

    [Fact]
    public void TwoVoluntarySwitchesRejectBeforeChangingAnyMemberOrRandom()
    {
        var(session,_)=Create();
        var players=JsonSerializer.Serialize(session.PlayerParty.Snapshot());
        var trainers=JsonSerializer.Serialize(session.TrainerParty.Snapshot());
        var random=new Sfc32Random(24);var initial=random.Capture();
        Assert.Throws<NotSupportedException>(()=>session.SwitchPlayer(1,ref random));
        Assert.Equal(initial,random.Capture());
        Assert.Equal(players,JsonSerializer.Serialize(session.PlayerParty.Snapshot()));
        Assert.Equal(trainers,JsonSerializer.Serialize(session.TrainerParty.Snapshot()));
        Assert.Null(session.LastTrainerSwitch002);
        Assert.Null(session.LastTrainerDecision);
    }

    [Fact]
    public void PlayerItemAndTrainerSwitchRejectBeforeConsumingTheItemOrRandom()
    {
        var(session,_)=Create();
        var inventory=new InventoryState();inventory.TryAdd(ItemId.Potion,1);
        var players=JsonSerializer.Serialize(session.PlayerParty.Snapshot());
        var trainers=JsonSerializer.Serialize(session.TrainerParty.Snapshot());
        var random=new Sfc32Random(25);var initial=random.Capture();
        Assert.Throws<NotSupportedException>(()=>session.UsePlayerItem(inventory,ItemId.Potion,0,-1,ref random));
        Assert.Equal(1,inventory.Count(ItemId.Potion));
        Assert.Equal(initial,random.Capture());
        Assert.Equal(players,JsonSerializer.Serialize(session.PlayerParty.Snapshot()));
        Assert.Equal(trainers,JsonSerializer.Serialize(session.TrainerParty.Snapshot()));
        Assert.Null(session.LastTrainerSwitch002);
        Assert.Null(session.LastTrainerDecision);
    }
}

using Emerald.Core;
using System.Text.Json;

namespace Emerald.Battle.Tests;

/// <summary>
/// Independent score and RNG vectors transcribed from battle_ai_main.c:
/// legal base100, CHECK_BAD_MOVE deductions20/10, uniform high-half tie.
/// The known-state profile does not reproduce native AI knowledge setup.
/// </summary>
public sealed class TrainerAiConformance002Tests
{
    private static PersistentPokemon Mon(SpeciesId species=SpeciesId.Mudkip,ushort ability=0)
        =>new(species,30,21760,NatureId.Hardy,IndividualValues.Max,new(),ability);
    private static SourceBackedTrainerActionPolicy SourcePolicy()
        =>new(TrainerAiFlags.CheckBadMove,sourceCheckBadMoveV2:true);
    private static BattleState Battle(params MoveId[] opponentMoves)
        =>new(Mon(),Mon(),[MoveId.Growl],opponentMoves);

    [Fact]
    public void CheckBadMoveDoesNotRankUsefulMovesByDamageAccuracyOrSupereffectiveness()
    {
        // Absorb is super effective against Mudkip; neither damage nor type
        // advantage adds utility when only CHECK_BAD_MOVE is enabled.
        var battle=Battle(MoveId.Tackle,MoveId.Absorb,MoveId.Growl,MoveId.StringShot);
        var policy=SourcePolicy();
        var before=JsonSerializer.Serialize(battle.ParticipantSnapshots());
        var decision=policy.Decide(battle);
        Assert.True(policy.SourceCheckBadMoveV2);
        Assert.False(policy.EditionUniformBestV1);
        Assert.Equal(4,decision.CandidateScores.Count);
        Assert.All(decision.CandidateScores.Values,score=>Assert.Equal(100,score));
        Assert.Equal(before,JsonSerializer.Serialize(battle.ParticipantSnapshots()));
        Assert.Empty(battle.LastOrderPreparation);
    }

    [Theory]
    [InlineData(MoveId.Peck)]
    [InlineData(MoveId.Bite)]
    [InlineData(MoveId.Howl)]
    [InlineData(MoveId.SandAttack)]
    public void SharedEarlyCampaignFamiliesStartAtTheSourceBaseline(MoveId move)
    {
        var decision=SourcePolicy().Decide(Battle(move));
        Assert.Equal(move,decision.Move);
        Assert.Equal(100,decision.Score);
    }

    [Theory]
    [InlineData(MoveId.Tackle,SpeciesId.Duskull,0)]
    [InlineData(MoveId.MudShot,SpeciesId.Mudkip,26)]
    [InlineData(MoveId.WaterGun,SpeciesId.Mudkip,11)]
    public void OrdinaryTypeAndAbilityImmunitiesSubtractTwentyWithoutChangingLegality(
        MoveId move,SpeciesId species,ushort ability)
    {
        var battle=new BattleState(Mon(species,ability),Mon(),[MoveId.Growl],[move]);
        var before=JsonSerializer.Serialize(battle.ParticipantSnapshots());
        var decision=SourcePolicy().Decide(battle);
        Assert.Equal(move,decision.Move);
        Assert.Equal(80,decision.Score);
        Assert.Equal(80,decision.CandidateScores[move]);
        Assert.True(battle.CanSelectMove(move,false));
        Assert.Equal(before,JsonSerializer.Serialize(battle.ParticipantSnapshots()));
    }

    [Fact]
    public void ImmuneAttackLosesToAUsefulStatusInsteadOfBecomingUnselectable()
    {
        var battle=new BattleState(Mon(SpeciesId.Duskull),Mon(),[MoveId.Growl],[MoveId.Tackle,MoveId.Growl]);
        var decision=SourcePolicy().Decide(battle);
        Assert.Equal(80,decision.CandidateScores[MoveId.Tackle]);
        Assert.Equal(100,decision.CandidateScores[MoveId.Growl]);
        Assert.Equal(MoveId.Growl,decision.Move);
    }

    [Theory]
    [InlineData(MoveId.Growl)]
    [InlineData(MoveId.StringShot)]
    [InlineData(MoveId.SandAttack)]
    [InlineData(MoveId.Howl)]
    public void StatLimitDeductionUsesTenRatherThanAnAbsoluteMoveBan(MoveId move)
    {
        var battle=Battle(move,MoveId.Tackle);
        switch(move)
        {
            case MoveId.Growl:battle.PlayerStages[Stat.Attack]=0;break;
            case MoveId.StringShot:battle.PlayerStages[Stat.Speed]=0;break;
            case MoveId.SandAttack:battle.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;break;
            case MoveId.Howl:battle.OpponentStages[Stat.Attack]=12;break;
        }
        var before=JsonSerializer.Serialize(battle.ParticipantSnapshots());
        var decision=SourcePolicy().Decide(battle);
        Assert.Equal(90,decision.CandidateScores[move]);
        Assert.Equal(100,decision.CandidateScores[MoveId.Tackle]);
        Assert.Equal(MoveId.Tackle,decision.Move);
        Assert.True(battle.CanSelectMove(move,false));
        Assert.Equal(before,JsonSerializer.Serialize(battle.ParticipantSnapshots()));
    }

    [Fact]
    public void ContraryIsStrategicallyBadEvenWhenItsInvertedStatChangeCouldSucceed()
    {
        var battle=new BattleState(Mon(ability:126),Mon(),[MoveId.Growl],[MoveId.Growl,MoveId.Tackle]);
        var decision=SourcePolicy().Decide(battle);
        Assert.Equal(80,decision.CandidateScores[MoveId.Growl]);
        Assert.Equal(100,decision.CandidateScores[MoveId.Tackle]);
        Assert.Equal(MoveId.Tackle,decision.Move);
        Assert.Equal((byte)6,battle.PlayerStages[Stat.Attack]);
    }

    [Fact]
    public void PreviewKeepsAllPpAndTheOwnedRandomStateUnchanged()
    {
        var battle=Battle(MoveId.Tackle,MoveId.Growl,MoveId.SandAttack);
        battle.OpponentPp[MoveId.Tackle]=0;
        var pp=JsonSerializer.Serialize(battle.OpponentPp);
        var random=new Sfc32Random(18);var initial=random.Capture();
        var policy=SourcePolicy();
        for(int repeat=0;repeat<3;repeat++)
        {
            var decision=policy.Decide(battle);
            Assert.DoesNotContain(MoveId.Tackle,decision.CandidateScores.Keys);
            Assert.Equal(100,decision.CandidateScores[MoveId.Growl]);
            Assert.Equal(100,decision.CandidateScores[MoveId.SandAttack]);
        }
        Assert.Equal(pp,JsonSerializer.Serialize(battle.OpponentPp));
        Assert.Equal(initial,random.Capture());
    }

    [Fact]
    public void TauntAndExhaustedPpUseTheExistingMoveLegalityAndStruggleContracts()
    {
        var battle=Battle(MoveId.Growl,MoveId.Tackle);
        battle.OpponentVolatile.TryApplyTaunt(false);
        var decision=SourcePolicy().Decide(battle);
        Assert.DoesNotContain(MoveId.Growl,decision.CandidateScores.Keys);
        Assert.Equal(MoveId.Tackle,decision.Move);
        battle.OpponentPp[MoveId.Tackle]=0;
        var random=new Sfc32Random(44);var before=random.Capture();
        var struggle=SourcePolicy().SelectWithOwnedRandom(battle,ref random);
        Assert.Equal(MoveId.Struggle,struggle.Move);
        Assert.Equal(before,random.Capture());
    }

    [Theory]
    [InlineData(0,MoveId.Tackle)]
    [InlineData(21845,MoveId.Tackle)]
    [InlineData(21846,MoveId.Growl)]
    [InlineData(43690,MoveId.Growl)]
    [InlineData(43691,MoveId.SandAttack)]
    [InlineData(65535,MoveId.SandAttack)]
    public void ThreeWaySourceTieHasIndependentHighHalfBoundaryVectors(ushort sample,MoveId expected)
    {
        var battle=Battle(MoveId.Tackle,MoveId.Growl,MoveId.SandAttack);
        var before=JsonSerializer.Serialize(battle.ParticipantSnapshots());
        var random=new Sfc32Random(0);
        random.Restore(new Sfc32State((uint)sample<<16,0,0,0,1));
        var decision=SourcePolicy().SelectWithOwnedRandom(battle,ref random);
        Assert.Equal(expected,decision.Move);
        Assert.StartsWith("source-bad-move-known-state-v2",decision.Reason);
        Assert.Equal(new Sfc32State(0,0,(uint)sample<<16,1,1),random.Capture());
        Assert.Equal((ushort)0,random.Next16());
        Assert.Equal(before,JsonSerializer.Serialize(battle.ParticipantSnapshots()));
    }

    [Fact]
    public void AUniqueBestMoveStillConsumesExactlyOneSourceTieDraw()
    {
        var battle=Battle(MoveId.Tackle,MoveId.Growl);
        battle.PlayerStages[Stat.Attack]=0;
        var random=new Sfc32Random(0);random.Restore(new Sfc32State(0x80000000,0,0,0,1));
        var decision=SourcePolicy().SelectWithOwnedRandom(battle,ref random);
        Assert.Equal(MoveId.Tackle,decision.Move);
        Assert.Equal(new Sfc32State(0,0,0x80000000,1,1),random.Capture());
    }

    [Theory]
    [InlineData((TrainerAiFlags)0)]
    [InlineData(TrainerAiFlags.BasicTrainer)]
    [InlineData(TrainerAiFlags.CheckBadMove|TrainerAiFlags.TryToFaint)]
    public void NewProfileDoesNotSilentlyAcceptUnimplementedScoringFlagCombinations(TrainerAiFlags flags)
    {
        var battle=Battle(MoveId.Tackle);
        Assert.Throws<NotSupportedException>(()=>new SourceBackedTrainerActionPolicy(flags,sourceCheckBadMoveV2:true).Decide(battle));
    }

    [Theory]
    [InlineData(43,0,MoveId.Growl)]
    [InlineData(26,104,MoveId.MudShot)]
    public void UnsupportedKnowledgeOrAbilityBypassContextsFailBeforeSpendingChoiceRng(
        ushort playerAbility,ushort trainerAbility,MoveId move)
    {
        var battle=new BattleState(Mon(ability:playerAbility),Mon(ability:trainerAbility),[MoveId.Growl],[move]);
        var before=JsonSerializer.Serialize(battle.ParticipantSnapshots());
        var random=new Sfc32Random(39);var initial=random.Capture();
        Assert.Throws<NotSupportedException>(()=>SourcePolicy().SelectWithOwnedRandom(battle,ref random));
        Assert.Equal(initial,random.Capture());
        Assert.Equal(before,JsonSerializer.Serialize(battle.ParticipantSnapshots()));
    }

    [Fact]
    public void InvalidTrainerTurnDoesNotCommitTheTentativeSourceAiChoice()
    {
        var party=new PartyState([PartyPokemon.Create(1,Mon(),[new((int)MoveId.Tackle,35,35)])]);
        party.SelectActive(0);
        var team=SourceTrainerRick067.GenerateFromVerifiedLocalState(new Sfc32Random(1).Capture());
        var session=new TrainerBattleSession(party,team,SourcePolicy());
        var random=new Sfc32Random(4);session.PrepareEntryEvents109(ref random);
        var before=random.Capture();var snapshot=JsonSerializer.Serialize(party.Snapshot());
        Assert.Throws<InvalidOperationException>(()=>session.ResolveTurn(MoveId.Ember,ref random));
        Assert.Equal(before,random.Capture());
        Assert.Equal(snapshot,JsonSerializer.Serialize(party.Snapshot()));
        Assert.Null(session.LastTrainerDecision);
    }
}

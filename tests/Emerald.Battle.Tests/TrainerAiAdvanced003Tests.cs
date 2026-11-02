using System.Text.Json;
using Emerald.Core;
namespace Emerald.Battle.Tests;

/// <summary>Literal independent source stats/damage/score vectors; no expectations
/// are produced by the policy or damage calculator under test.</summary>
public sealed class TrainerAiAdvanced003Tests
{
    private const TrainerAiFlags Flags3=TrainerAiFlags.CheckBadMove|TrainerAiFlags.TryToFaint;
    private const TrainerAiFlags Flags11=Flags3|TrainerAiFlags.ForceSetupFirstTurn;
    private static PersistentPokemon Mon(SpeciesId species,ushort ability=0)
        =>new(species,5,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,5),NatureId.Hardy,new(),new(),ability);
    private static SourceBackedTrainerActionPolicy Policy(TrainerAiFlags flags=Flags3)
        =>new(flags,sourceTryToFaintV3:true);
    private static BattleState Duel(SpeciesId trainer,SpeciesId player,ushort hp,params MoveId[] moves)
    {
        var battle=new BattleState(Mon(player),Mon(trainer),[MoveId.Pound],moves);
        battle.SwitchPlayer(PartyPokemon.Create(1,Mon(player),[new((int)MoveId.Pound,35,35)],currentHp:hp));
        return battle;
    }

    [Theory]
    [InlineData(13,104,true)]
    [InlineData(14,104,true)]
    [InlineData(15,100,false)]
    public void EffectiveAttackingConfigUsesMaxFourteenNotMedianTwelveForEmber(ushort hp,int score,bool ko)
    {
        // Torchic5 SpA12 vs Treecko5 SpD10: raw5, maxSTAB7*2=14;
        // median floor(5*.93)=4 then STAB6*2=12. Torchic9speed < Treecko12.
        var decision=Policy(Flags11).Decide(Duel(SpeciesId.Torchic,SpeciesId.Treecko,hp,MoveId.Scratch,MoveId.Growl,MoveId.Ember));
        Assert.Equal(score,decision.CandidateScores[MoveId.Ember]);Assert.Equal(100,decision.CandidateScores[MoveId.Growl]);
        Assert.Equal(100,decision.CandidateScores[MoveId.Scratch]);
        if(ko){Assert.Equal(MoveId.Ember,decision.Move);Assert.True(decision.CanFaint);}
    }

    [Fact]
    public void FastKoAddsSixAndDoesNotInventViabilityOrAccuracyBonus()
    {
        // Treecko5 Atk9 vs Mudkip5 Def10: raw4, Leafage STAB6*2=12;
        // Pound4. Speed12>9. No CHECK_VIABILITY flag and no +1 comparison.
        var battle=Duel(SpeciesId.Treecko,SpeciesId.Mudkip,12,MoveId.Pound,MoveId.Leer,MoveId.Leafage);
        var decision=Policy().Decide(battle);
        Assert.Equal(106,decision.CandidateScores[MoveId.Leafage]);
        Assert.Equal(100,decision.CandidateScores[MoveId.Pound]);Assert.Equal(100,decision.CandidateScores[MoveId.Leer]);
        Assert.Equal(MoveId.Leafage,decision.Move);Assert.True(decision.CanFaint);
    }

    [Fact]
    public void EqualSpeedIsOptimisticallyFastForScoringWithoutDrawingBattleOrderRng()
    {
        // Torchic and Mudkip both speed9. Scratch damage5 versus MudkipHP5.
        var battle=Duel(SpeciesId.Torchic,SpeciesId.Mudkip,5,MoveId.Scratch,MoveId.Growl);
        var decision=Policy().Decide(battle);
        Assert.Equal(106,decision.CandidateScores[MoveId.Scratch]);Assert.True(decision.CanFaint);
        Assert.Null(battle.CurrentTurnTieIndex);Assert.Null(battle.NextTurnTieIndex);
    }

    [Fact]
    public void KnownCurrentHpAppliesBlazeBeforeTheSourceKoEstimate()
    {
        var battle=Duel(SpeciesId.Torchic,SpeciesId.Treecko,19,MoveId.Scratch,MoveId.Growl,MoveId.Ember);
        var trainer=Mon(SpeciesId.Torchic,66);
        battle.SwitchOpponent(PartyPokemon.Create(2,trainer,[new((int)MoveId.Scratch,35,35),new((int)MoveId.Growl,40,40),new((int)MoveId.Ember,25,25)],currentHp:6));
        var decision=Policy(Flags11).Decide(battle);
        // Blaze: stagedSpA12 ->18; raw7 -> STAB10 -> super-effective20.
        Assert.Equal(104,decision.CandidateScores[MoveId.Ember]);Assert.True(decision.CanFaint);
        Assert.Equal(MoveId.Ember,decision.Move);Assert.Equal(6,battle.OpponentHp);
    }

    [Fact]
    public void StatStagesBurnAndPpFeedTheExistingSharedDamageAndLegality()
    {
        var battle=Duel(SpeciesId.Treecko,SpeciesId.Mudkip,3,MoveId.Pound,MoveId.Growl);
        Assert.Equal(106,Policy().Decide(battle).CandidateScores[MoveId.Pound]);
        battle.OpponentStatus.Restore(new(PrimaryStatusCondition.Burn));
        Assert.Equal(100,Policy().Decide(battle).CandidateScores[MoveId.Pound]);
        battle.OpponentPp[MoveId.Pound]=0;
        Assert.DoesNotContain(MoveId.Pound,Policy().Decide(battle).CandidateScores.Keys);
        battle.OpponentVolatile.TryApplyTaunt(false);
        Assert.Equal(MoveId.Struggle,Policy().Decide(battle).Move);
    }

    [Fact]
    public void PurePreviewKeepsSnapshotsPpStagesAndRandomUntouched()
    {
        var battle=Duel(SpeciesId.Torchic,SpeciesId.Treecko,13,MoveId.Scratch,MoveId.Growl,MoveId.Ember);
        var random=new Sfc32Random(23);var before=random.Capture();
        string state=JsonSerializer.Serialize(new{Parts=battle.ParticipantSnapshots(),battle.PlayerVolatile,battle.OpponentVolatile});
        for(int i=0;i<3;i++)Assert.Equal(MoveId.Ember,Policy(Flags11).Decide(battle).Move);
        Assert.Equal(before,random.Capture());
        Assert.Equal(state,JsonSerializer.Serialize(new{Parts=battle.ParticipantSnapshots(),battle.PlayerVolatile,battle.OpponentVolatile}));
    }

    [Theory]
    [InlineData(0,MoveId.Scratch)]
    [InlineData(21845,MoveId.Scratch)]
    [InlineData(21846,MoveId.Growl)]
    [InlineData(43690,MoveId.Growl)]
    [InlineData(43691,MoveId.Ember)]
    [InlineData(65535,MoveId.Ember)]
    public void OwnedSelectionUsesOneIndependentHighHalfDraw(ushort sample,MoveId expected)
    {
        var battle=Duel(SpeciesId.Torchic,SpeciesId.Treecko,19,MoveId.Scratch,MoveId.Growl,MoveId.Ember);
        var random=new Sfc32Random(0);random.Restore(new Sfc32State((uint)sample<<16,0,0,0,1));
        var decision=Policy(Flags11).SelectWithOwnedRandom(battle,ref random);
        Assert.Equal(expected,decision.Move);Assert.StartsWith("source-try-to-faint-known-state-v3:",decision.Reason);
        Assert.Equal(new Sfc32State(0,0,(uint)sample<<16,1,1),random.Capture());Assert.Equal((ushort)0,random.Next16());
    }

    [Fact]
    public void UniqueKoChoiceStillConsumesOneFinalChoiceDraw()
    {
        var battle=Duel(SpeciesId.Torchic,SpeciesId.Treecko,13,MoveId.Scratch,MoveId.Growl,MoveId.Ember);
        var random=new Sfc32Random(0);random.Restore(new Sfc32State(0x80000000,0,0,0,1));
        var decision=Policy(Flags11).SelectWithOwnedRandom(battle,ref random);
        Assert.Equal(MoveId.Ember,decision.Move);Assert.Equal(new Sfc32State(0,0,0x80000000,1,1),random.Capture());
    }

    [Theory]
    [InlineData(TrainerAiFlags.CheckBadMove)]
    [InlineData(TrainerAiFlags.BasicTrainer)]
    [InlineData(TrainerAiFlags.CheckViability)]
    public void UnimplementedScoringStagesAreExplicitlyRejected(TrainerAiFlags flags)
        =>Assert.Throws<NotSupportedException>(()=>Policy(flags).Decide(Duel(SpeciesId.Torchic,SpeciesId.Treecko,19,MoveId.Ember)));

    [Fact]
    public void ForcedFirstTurnSetupDoesNotSilentlyExpandBeyondTheVerifiedTorchicFamily()
        =>Assert.Throws<NotSupportedException>(()=>Policy(Flags11).Decide(Duel(SpeciesId.Treecko,SpeciesId.Mudkip,20,MoveId.Pound,MoveId.Leer,MoveId.Leafage)));

    [Theory]
    [InlineData(256)]
    [InlineData(43)]
    [InlineData(5)]
    public void UnreviewedKnowledgeOrEnduranceContextsRejectBeforeChoiceRng(ushort ability)
    {
        var battle=Duel(SpeciesId.Torchic,SpeciesId.Treecko,13,MoveId.Scratch,MoveId.Growl,MoveId.Ember);
        var target=Mon(SpeciesId.Treecko,ability);
        battle.SwitchPlayer(PartyPokemon.Create(1,target,[new((int)MoveId.Pound,35,35)],currentHp:13));
        var random=new Sfc32Random(23);var before=random.Capture();
        Assert.Throws<NotSupportedException>(()=>Policy(Flags11).SelectWithOwnedRandom(battle,ref random));Assert.Equal(before,random.Capture());
    }
}

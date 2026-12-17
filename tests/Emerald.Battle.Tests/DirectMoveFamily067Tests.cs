using Emerald.BattleImport;
using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class DirectMoveFamily067Tests
{
    private static PersistentPokemon Mon(SpeciesId species,byte level)=>new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),0);
    [Fact]
    public void HigherPriorityImportedMoveUsesSharedOrderAndPpBeforeFasterOpponentCanFaintPlayer()
    {
        var player=Mon(SpeciesId.Mudkip,5);var opponent=Mon(SpeciesId.Zigzagoon,40);
        var battle=new BattleState(player,opponent,[MoveId.ExtremeSpeed],[MoveId.QuickAttack],deferVictoryRewards:true);
        battle.SwitchOpponent(PartyPokemon.Create(2,opponent,[new((int)MoveId.QuickAttack,30,30)],currentHp:1));
        var random=new Sfc32Random(29);var result=battle.ResolveTurn(MoveId.ExtremeSpeed,ref random,MoveId.QuickAttack);
        Assert.Equal(BattleStatus.Won,result.Status);Assert.False(result.Opponent.Executed);
        Assert.Equal(2,BattleSourceRules.Priority(MoveId.ExtremeSpeed));Assert.Equal(MoveCatalog.Get(MoveId.ExtremeSpeed).Pp-1,battle.PlayerPp[MoveId.ExtremeSpeed]);
    }
    [Fact]
    public void EveryImportedDefinitionRunsThroughActualSharedTurnAndOrdinaryOrPressurePpBoundary()
    {
        foreach(var row in SourceDirectMoveCatalog.Rows)
        foreach(byte ability in new byte[]{0,46})
        {
            var move=(MoveId)row.Id;var player=Mon(SpeciesId.Mudkip,30);var foe=Mon(SpeciesId.Zigzagoon,30) with{AbilityId=ability};
            var battle=new BattleState(player,foe,[move],[MoveId.Growl],deferVictoryRewards:true);
            var random=new Sfc32Random((uint)(row.Id+ability));var before=random.Capture();
            var turn=battle.ResolveTurn(move,ref random,MoveId.Growl);
            Assert.True(turn.Player.Executed);Assert.Equal(move,turn.Player.Move);
            if(row.Category!="DAMAGE_CATEGORY_STATUS")Assert.NotEqual(before,random.Capture());
            // TARGET_ALLY falls back to self in the supported singles profile.
            int cost=ability==46&&row.Target is not("TARGET_USER" or "TARGET_USER_AND_ALLY" or "TARGET_ALLY")?2:1;
            Assert.Equal(Math.Max(0,row.Pp-cost),battle.PlayerPp[move]);
        }
    }
    [Fact]
    public void ImportedAlwaysAndHighCriticalFlagsUseExistingRngContract()
    {
        var random=new Sfc32Random(29);var before=random.Capture();var player=Mon(SpeciesId.Mudkip,20);var opponent=Mon(SpeciesId.Zigzagoon,20);
        var always=CriticalHitResolver.RollMove(MoveId.FrostBreath,player,opponent,false,new(),ref random);
        Assert.True(always.IsCritical);Assert.Equal(before,random.Capture());
        var high=CriticalHitResolver.RollMove(MoveId.Aeroblast,player,opponent,false,new(),ref random);
        Assert.Equal(1,high.Stage);Assert.Equal(8,high.Denominator);Assert.NotEqual(before,random.Capture());
    }
    [Fact]
    public void SourceRowsAreExecutableWithoutPromotingInteractionFlagsOrUnsupportedFamilies()
    {
        Assert.NotEmpty(SourceDirectMoveCatalog.Rows);
        Assert.Equal(110,MoveCatalog.Get(MoveId.HydroPump).Power);Assert.Equal(80,MoveCatalog.Get(MoveId.HydroPump).Accuracy);
        Assert.Equal(0,MoveCatalog.Get(MoveId.AerialAce).Accuracy);Assert.Equal(-1,BattleSourceRules.Priority(MoveId.VitalThrow));
        Assert.All(SourceDirectMoveCatalog.Rows,row=>{Assert.True(BattleState.HasPrimaryHandler((MoveId)row.Id));Assert.Contains(BattleSourceRules.Target((MoveId)row.Id),new[]{"TARGET_SELECTED","TARGET_BOTH","TARGET_FOES_AND_ALLY","TARGET_USER","TARGET_USER_AND_ALLY","TARGET_ALLY","TARGET_FIELD"});});
        Assert.True(BattleState.HasPrimaryHandler(MoveId.DoubleSlap)); // Explicit M65 ordinary multihit import.
        Assert.False(BattleState.HasPrimaryHandler((MoveId)594)); // Species override Water Shuriken remains excluded.
        Assert.False(BattleState.HasPrimaryHandler((MoveId)819));
        Assert.Contains(SourceDirectMoveCatalog.Rows.Single(r=>r.Id==(ushort)MoveId.MachPunch).InteractionFlags,f=>f=="punchingMove");
    }
    private static DirectMoveImporter.Result Import(string extra)
    {
        string text="[MOVE_TEST] = {\n.name = COMPOUND_STRING(\"Test\"),\n.effect = EFFECT_HIT,\n.power = B_UPDATED_MOVE_DATA >= GEN_6 ? 80 : 40,\n.type = TYPE_WATER,\n.accuracy = 100,\n.pp = 20,\n.target = TARGET_SELECTED,\n.priority = 0,\n.category = DAMAGE_CATEGORY_SPECIAL,\n"+extra+"\n},";
        return DirectMoveImporter.Import(text,"MOVE_TEST = 123,","#define B_UPDATED_MOVE_DATA GEN_LATEST\n#define B_UPDATED_MOVE_TYPES GEN_LATEST\n#define B_UPDATED_MOVE_FLAGS GEN_LATEST",new Dictionary<string,long>{{"GEN_LATEST",8},{"GEN_6",5},{"TRUE",1},{"FALSE",0}});
    }
    [Theory]
    [InlineData(".multiHit = TRUE,","multiHit")]
    [InlineData(".cantUseTwice = TRUE,","cantUseTwice")]
    [InlineData(".newUnreviewedBehavior = TRUE,","newUnreviewedBehavior")]
    [InlineData(".additionalEffects = SOME_EFFECT,","additionalEffects")]
    public void SourceImporterRejectsUnimplementedMoveRulesRatherThanSilentlyLoweringToDamage(string field,string reason)
    {
        var result=Import(field);Assert.Empty(result.Moves);Assert.Contains(reason,Assert.Single(result.Excluded).Reason);
    }
    [Fact]
    public void SourceImporterResolvesEffectiveGenerationAndKeepsInteractionFlagProvenance()
    {
        var result=Import(".pulseMove = TRUE,");var move=Assert.Single(result.Moves);
        Assert.Equal(80,move.Power);Assert.Contains("pulseMove",move.InteractionFlags);Assert.Empty(result.Excluded);
    }
}

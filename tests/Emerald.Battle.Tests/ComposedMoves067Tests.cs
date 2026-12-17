using Emerald.BattleImport;
using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class ComposedMoves067Tests
{
    private static PersistentPokemon Mon(SpeciesId species,byte level,byte ability=0)=>new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability);
    private static TurnResult Knockout(MoveId move,uint seed,out BattleState battle)
    {
        var player=Mon(SpeciesId.Mudkip,50);var target=Mon(SpeciesId.Zigzagoon,1);
        battle=new(player,target,[move],[MoveId.Growl],deferVictoryRewards:true);
        battle.SwitchOpponent(PartyPokemon.Create(2,target,[new((int)MoveId.Growl,40,40)],currentHp:1));
        var random=new Sfc32Random(seed);return battle.ResolveTurn(move,ref random,MoveId.Growl);
    }
    [Fact]
    public void AncientPowerOneRollUpdatesFiveStatsInSourceOrderAfterTargetFaints()
    {
        bool found=false;
        for(uint seed=0;seed<256&&!found;seed++)
        {
            var turn=Knockout(MoveId.AncientPower,seed,out var battle);var effect=Assert.Single(turn.Player.SecondaryEffects!);
            if(!effect.Applied)continue;found=true;
            Assert.Equal(BattleStatus.Won,turn.Status);Assert.Equal(SecondaryEffectKind.StatGroup,effect.Kind);
            Assert.Equal(new Stat?[]{Stat.Attack,Stat.Defense,Stat.SpecialAttack,Stat.SpecialDefense,Stat.Speed},effect.Changes!.Select(c=>c.Stat));
            Assert.All(effect.Changes!,c=>{Assert.Equal(6,c.Before);Assert.Equal(7,c.After);});
            var oracle=new Sfc32Random(0);oracle.Restore(turn.Player.Damage!.Value.RandomState);oracle.Next16();Assert.Equal(oracle.State,turn.RandomState);
            Assert.All(new[]{Stat.Attack,Stat.Defense,Stat.SpecialAttack,Stat.SpecialDefense,Stat.Speed},stat=>Assert.Equal(7,battle.PlayerStages[stat]));
        }
        Assert.True(found);
    }
    [Fact]
    public void GuaranteedSelfStatDropRunsAfterKoWithoutAnAdditionalDraw()
    {
        var turn=Knockout(MoveId.Superpower,0,out var battle);var effect=Assert.Single(turn.Player.SecondaryEffects!);
        Assert.True(effect.Applied);Assert.Equal(5,battle.PlayerStages[Stat.Attack]);Assert.Equal(5,battle.PlayerStages[Stat.Defense]);
        Assert.Equal(turn.Player.Damage!.Value.RandomState,turn.RandomState);Assert.Equal(2,effect.Changes!.Count);
    }
    [Fact]
    public void TwoAdditionalEffectsKeepSourceOrderAndTwoIndependentProbabilityDrawsAfterKo()
    {
        var turn=Knockout(MoveId.TripleArrows,0,out _);var effects=turn.Player.SecondaryEffects!;
        Assert.Equal(new[]{SecondaryEffectKind.StatGroup,SecondaryEffectKind.Flinch},effects.Select(e=>e.Kind));
        var oracle=new Sfc32Random(0);oracle.Restore(turn.Player.Damage!.Value.RandomState);
        byte first=(byte)(100u*oracle.Next16()>>16),second=(byte)(100u*oracle.Next16()>>16);
        Assert.Equal(first,effects[0].Roll);Assert.Equal(second,effects[1].Roll);Assert.Equal(oracle.State,turn.RandomState);Assert.All(effects,e=>Assert.False(e.Applied));
    }
    [Theory]
    [InlineData(40,PrimaryStatusCondition.Freeze,MoveId.IceBeam)]
    [InlineData(17,PrimaryStatusCondition.Poison,MoveId.SludgeBomb)]
    [InlineData(7,PrimaryStatusCondition.Paralysis,MoveId.Thunderbolt)]
    public void OriginalStatusImmunityBlocksAfterProbabilityWithoutInventingExtraRng(byte ability,PrimaryStatusCondition status,MoveId move)
    {
        bool found=false;
        for(uint seed=0;seed<512&&!found;seed++)
        {
            BattleState Create(byte id)=>new(Mon(SpeciesId.Mudkip,20),Mon(SpeciesId.Zigzagoon,50,id),[move],[MoveId.Growl],deferVictoryRewards:true);
            var normal=Create(0);var rng=new Sfc32Random(seed);var a=normal.ResolveTurn(move,ref rng,MoveId.Growl);
            if(normal.OpponentStatus.Condition!=status)continue;found=true;
            var immune=Create(ability);rng=new(seed);var b=immune.ResolveTurn(move,ref rng,MoveId.Growl);
            Assert.Equal(PrimaryStatusCondition.None,immune.OpponentStatus.Condition);Assert.Equal(a.RandomState,b.RandomState);
            Assert.Equal(SecondaryEffectFailure.AbilityBlocked,Assert.Single(b.Player.SecondaryEffects!).Failure);
        }
        Assert.True(found);
    }
    [Fact]
    public void ImportedSpreadTargetIsExplicitlyPreservedForOrdinarySingles()
    {
        Assert.Equal("TARGET_BOTH",BattleSourceRules.Target(MoveId.IcyWind));
        var battle=new BattleState(Mon(SpeciesId.Mudkip,30),Mon(SpeciesId.Zigzagoon,50),[MoveId.IcyWind],[MoveId.Growl]);
        var rng=new Sfc32Random(1);var turn=battle.ResolveTurn(MoveId.IcyWind,ref rng,MoveId.Growl);
        Assert.True(turn.Player.Executed);Assert.Equal(MoveCatalog.Get(MoveId.IcyWind).Pp-1,battle.PlayerPp[MoveId.IcyWind]);
    }
    private static DirectMoveImporter.Result Import(string effect,string tail="",bool frostbite=false)
    {
        string source="[MOVE_TEST] = {\n.name = COMPOUND_STRING(\"Test\"),\n.effect = EFFECT_HIT,\n.power = 60,\n.type = TYPE_ICE,\n.accuracy = 100,\n.pp = 20,\n.target = TARGET_SELECTED,\n.priority = 0,\n.category = DAMAGE_CATEGORY_SPECIAL,\n.additionalEffects = ADDITIONAL_EFFECTS({\n.moveEffect = "+effect+",\n.chance = 10,\n"+tail+"\n}),\n},";
        return DirectMoveImporter.Import(source,"MOVE_TEST = 123,","#define B_UPDATED_MOVE_DATA GEN_LATEST\n#define B_UPDATED_MOVE_TYPES GEN_LATEST\n#define B_UPDATED_MOVE_FLAGS GEN_LATEST\n#define B_USE_FROSTBITE "+(frostbite?"TRUE":"FALSE"),new Dictionary<string,long>{{"GEN_LATEST",8},{"TRUE",1},{"FALSE",0}},true);
    }
    [Fact]
    public void ImportKeepsOneStatGroupAndRejectsUnimplementedEffectConditions()
    {
        var move=Assert.Single(Import("MOVE_EFFECT_STAT_PLUS",".attack = 1,\n.defense = 1,\n.self = TRUE,").Moves);var effect=Assert.Single(move.SecondaryEffects!);
        Assert.Equal(2,effect.Changes!.Count);Assert.True(effect.Self);
        var blocked=Import("MOVE_EFFECT_BURN",".onlyIfTargetRaisedStats = TRUE,");Assert.Empty(blocked.Moves);Assert.Contains("onlyIfTargetRaisedStats",Assert.Single(blocked.Excluded).Reason);
    }
    [Fact]
    public void FreezeAliasRequiresMatchingEffectiveSourceConfiguration()
    {
        Assert.Equal(SecondaryEffectKind.Freeze,Assert.Single(Assert.Single(Import("MOVE_EFFECT_FREEZE_OR_FROSTBITE").Moves).SecondaryEffects!).Kind);
        Assert.Empty(Import("MOVE_EFFECT_FREEZE_OR_FROSTBITE",frostbite:true).Moves);
    }
}

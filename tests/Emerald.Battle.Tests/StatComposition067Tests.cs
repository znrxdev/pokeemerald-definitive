using Emerald.BattleImport;
using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class StatComposition067Tests
{
    private static PersistentPokemon Mon(ushort ability=0)=>new(SpeciesId.Mudkip,30,ExperienceTables.MediumSlow(30),NatureId.Hardy,IndividualValues.Max,new(),ability);
    private static BattleState Duel(MoveId move,ushort ability=0,ItemId? held=null)
    {
        var target=Mon(ability) with{Species=SpeciesId.Zigzagoon,Level=50};
        var battle=new BattleState(Mon(),target,[move],[MoveId.Growl],deferVictoryRewards:true);
        battle.SwitchOpponent(PartyPokemon.Create(2,target,[new((int)MoveId.Growl,40,40)],heldItem:held));return battle;
    }
    [Theory]
    [InlineData(86,10)]
    [InlineData(126,4)]
    public void SwordsDanceAppliesSimpleOrContraryToSelfWithoutAccuracyOrChanceDraw(ushort ability,byte expected)
    {
        var battle=new BattleState(Mon(ability),Mon() with{Level=50},[MoveId.SwordsDance],[MoveId.Growl]);
        battle.PlayerAccuracyStages[AccuracyStat.Accuracy]=0;battle.OpponentAccuracyStages[AccuracyStat.Evasion]=12;
        // Faster Growl first changes own Attack: Simple6-2=4, Contrary6+1=7.
        var random=new Sfc32Random(33);var oracle=random;for(int i=0;i<4;i++)oracle.Next16();var turn=battle.ResolveTurn(MoveId.SwordsDance,ref random,MoveId.Growl);
        byte final=ability==86?(byte)8:(byte)5;
        Assert.Equal(final,battle.PlayerStages[Stat.Attack]);Assert.Equal(oracle.Capture(),random.Capture());
        Assert.True(turn.Player.Executed);Assert.Single(turn.Player.SecondaryEffects!);
        Assert.Equal(ability==86?4:-2,Assert.Single(turn.Player.SecondaryEffects![0].Changes!).Delta);
        // Independent pure vector verifies default6 → expected10/4.
        Assert.Equal(expected,SourceStatRules.Resolve(new(Stat.Attack,2),6,ability,null,true).After);
    }
    [Theory]
    [InlineData(29,null,Stat.Attack,SecondaryEffectFailure.AbilityBlocked)]
    [InlineData(73,null,Stat.Attack,SecondaryEffectFailure.AbilityBlocked)]
    [InlineData(230,null,Stat.Attack,SecondaryEffectFailure.AbilityBlocked)]
    [InlineData(52,null,Stat.Attack,SecondaryEffectFailure.AbilityBlocked)]
    [InlineData(145,null,Stat.Defense,SecondaryEffectFailure.AbilityBlocked)]
    [InlineData(0,ItemId.ClearAmulet,Stat.Attack,SecondaryEffectFailure.ItemBlocked)]
    public void IncomingStatLossIsBlockedWithoutConsumingHeldItem(ushort ability,ItemId? held,Stat stat,SecondaryEffectFailure failure)
    {
        MoveId move=stat==Stat.Attack?MoveId.Growl:MoveId.Leer;var battle=Duel(move,ability,held);
        var random=new Sfc32Random(33);var turn=battle.ResolveTurn(move,ref random,MoveId.Growl);
        var effect=Assert.Single(turn.Player.SecondaryEffects!);Assert.False(effect.Applied);Assert.Equal(failure,effect.Failure);
        Assert.Equal(6,battle.OpponentStages[stat]);Assert.Equal(held,battle.OpponentHeldItem);
    }
    [Theory]
    [InlineData(35)]
    [InlineData(51)]
    [InlineData(300)]
    public void AccuracyProtectionIncludesEffectiveGen9IlluminateAndHighIdMindsEye(ushort ability)
    {
        var battle=Duel(MoveId.SandAttack,ability);var random=new Sfc32Random(33);var turn=battle.ResolveTurn(MoveId.SandAttack,ref random,MoveId.Growl);
        Assert.Equal(6,battle.OpponentAccuracyStages[AccuracyStat.Accuracy]);Assert.Null(turn.Player.Accuracy);
        Assert.Equal(SecondaryEffectFailure.AbilityBlocked,Assert.Single(turn.Player.SecondaryEffects!).Failure);
    }
    [Fact]
    public void PreflightAtLimitOrBlockedSkipsInaccurateMoveRollButStillConsumesPp()
    {
        foreach(bool abilityBlocked in new[]{false,true})
        {
            var battle=Duel(MoveId.Screech,abilityBlocked?(ushort)29:(ushort)0);if(!abilityBlocked)battle.OpponentStages[Stat.Defense]=0;
            var random=new Sfc32Random(33);var oracle=random;for(int i=0;i<4;i++)oracle.Next16();var turn=battle.ResolveTurn(MoveId.Screech,ref random,MoveId.Growl);
            Assert.Equal(oracle.Capture(),random.Capture());Assert.Null(turn.Player.Accuracy);
            Assert.Equal(MoveCatalog.Get(MoveId.Screech).Pp-1,battle.PlayerPp[MoveId.Screech]);
            Assert.Equal(abilityBlocked?SecondaryEffectFailure.AbilityBlocked:SecondaryEffectFailure.StageAtLimit,Assert.Single(turn.Player.SecondaryEffects!).Failure);
        }
    }
    [Fact]
    public void ContraryTurnsIncomingLossIntoGainAndClearAmuletDoesNotBlockIt()
    {
        var battle=Duel(MoveId.Growl,126,ItemId.ClearAmulet);var random=new Sfc32Random(33);var turn=battle.ResolveTurn(MoveId.Growl,ref random,MoveId.Growl);
        Assert.Equal(7,battle.OpponentStages[Stat.Attack]);Assert.True(Assert.Single(turn.Player.SecondaryEffects!).Applied);
        Assert.Equal(1,Assert.Single(turn.Player.SecondaryEffects![0].Changes!).Delta);
    }
    [Fact]
    public void MixedSourceShellSmashRetainsOrderedGroupsAndSelfItemBypass()
    {
        var battle=new BattleState(Mon(),Mon() with{Level=50},[MoveId.ShellSmash],[MoveId.Growl]);
        battle.SwitchPlayer(PartyPokemon.Create(1,Mon(),[new((int)MoveId.ShellSmash,15,15)],heldItem:ItemId.ClearAmulet));
        var random=new Sfc32Random(33);var turn=battle.ResolveTurn(MoveId.ShellSmash,ref random,MoveId.Growl);
        Assert.Equal(5,battle.PlayerStages[Stat.Defense]);Assert.Equal(5,battle.PlayerStages[Stat.SpecialDefense]);
        Assert.Equal(8,battle.PlayerStages[Stat.Attack]);Assert.Equal(8,battle.PlayerStages[Stat.SpecialAttack]);Assert.Equal(8,battle.PlayerStages[Stat.Speed]);
        Assert.Equal(ItemId.ClearAmulet,battle.PlayerHeldItem);Assert.All(turn.Player.SecondaryEffects!,e=>Assert.True(e.Applied));
    }
    [Fact]
    public void AdjustedDeltaClampsAtBothLimitsAndSpecificProtectionDoesNotProtectOtherStats()
    {
        Assert.Equal(12,SourceStatRules.Resolve(new(Stat.Attack,2),11,86,null,true).After);
        Assert.Equal(0,SourceStatRules.Resolve(new(Stat.Attack,2),1,126,null,true).After);
        Assert.Equal(5,SourceStatRules.Resolve(new(Stat.Defense,-1),6,52,null,false).After);
        Assert.Equal(5,SourceStatRules.Resolve(new(null,-1,AccuracyStat.Evasion),6,300,null,false).After);
        Assert.Equal(SecondaryEffectFailure.StageAtLimit,SourceStatRules.Resolve(new(Stat.Attack,-1),0,29,ItemId.ClearAmulet,false,true).Failure);
    }
    [Theory]
    [InlineData(86,4)]
    [InlineData(126,7)]
    public void SharedSecondaryPathAdjustsSelfDropsAfterKnockout(ushort ability,byte expected)
    {
        var battle=new BattleState(Mon(ability),Mon() with{Level=1},[MoveId.Superpower],[MoveId.Growl],deferVictoryRewards:true);
        battle.SwitchOpponent(PartyPokemon.Create(2,Mon() with{Level=1},[new((int)MoveId.Growl,40,40)],currentHp:1));
        var random=new Sfc32Random(33);var turn=battle.ResolveTurn(MoveId.Superpower,ref random,MoveId.Growl);
        Assert.Equal(BattleStatus.Won,turn.Status);Assert.Equal(expected,battle.PlayerStages[Stat.Attack]);Assert.Equal(expected,battle.PlayerStages[Stat.Defense]);
    }
    [Fact]
    public void PrimaryStatImporterDerivesRecipientResolvesTargetAndRejectsConditionalVector()
    {
        string text="[MOVE_TEST] = {\n.name = COMPOUND_STRING(\"Test\"),\n.effect = EFFECT_STAT_CHANGE,\n.power = 0,\n.type = TYPE_NORMAL,\n.accuracy = 0,\n.pp = 20,\n.target = B_UPDATED_MOVE_DATA >= GEN_8 ? TARGET_USER_AND_ALLY : TARGET_USER,\n.category = DAMAGE_CATEGORY_STATUS,\n.additionalEffects = ADDITIONAL_EFFECTS({\n.moveEffect = STAT_CHANGE_EFFECT_PLUS,\n.attack = 2,\n}),\n},";
        const string config="#define B_UPDATED_MOVE_DATA GEN_LATEST\n#define B_UPDATED_MOVE_TYPES GEN_LATEST\n#define B_UPDATED_MOVE_FLAGS GEN_LATEST\n#define B_USE_FROSTBITE FALSE";
        var symbols=new Dictionary<string,long>{{"GEN_LATEST",8},{"GEN_8",7},{"TRUE",1},{"FALSE",0}};
        var result=DirectMoveImporter.Import(text,"MOVE_TEST = 123,",config,symbols,true,true);var row=Assert.Single(result.Moves);
        Assert.Equal("TARGET_USER_AND_ALLY",row.Target);Assert.Equal("EFFECT_STAT_CHANGE",row.PrimaryEffect);Assert.True(Assert.Single(row.SecondaryEffects!).Self);
        var rejected=DirectMoveImporter.Import(text.Replace(".attack = 2,",".attack = 2,\n.onlyIfTargetRaisedStats = TRUE,"),"MOVE_TEST = 123,",config,symbols,true,true);
        Assert.Empty(rejected.Moves);Assert.Contains("onlyIfTargetRaisedStats",Assert.Single(rejected.Excluded).Reason);
        Assert.Empty(DirectMoveImporter.Import(text,"MOVE_TEST = 123,",config,symbols,true).Moves);
    }
}

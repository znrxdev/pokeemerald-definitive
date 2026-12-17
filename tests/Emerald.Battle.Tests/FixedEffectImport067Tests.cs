using Emerald.BattleImport;
namespace Emerald.Battle.Tests;
public sealed class FixedEffectImport067Tests
{
    private static DirectMoveImporter.Result Import(string extra,bool enable)
    {
        string text="[MOVE_TEST]={\n.name=COMPOUND_STRING(\"Test\"),\n.effect=EFFECT_HIT,\n.power=25,\n.type=TYPE_BUG,\n.accuracy=100,\n.pp=20,\n.target=TARGET_SELECTED,\n.category=DAMAGE_CATEGORY_PHYSICAL,\n.strikeCount=2,\n.additionalEffects=ADDITIONAL_EFFECTS({\n.moveEffect=MOVE_EFFECT_POISON,\n.chance=20,\n}),\n"+extra+"\n},";
        return DirectMoveImporter.Import(text,"MOVE_TEST = 123,","#define B_UPDATED_MOVE_DATA GEN_LATEST\n#define B_UPDATED_MOVE_TYPES GEN_LATEST\n#define B_UPDATED_MOVE_FLAGS GEN_LATEST\n#define B_USE_FROSTBITE FALSE",new Dictionary<string,long>{{"GEN_LATEST",8},{"GEN_6",5},{"TRUE",1},{"FALSE",0}},composed:true,fixedStrikes:enable);
    }
    [Fact] public void ExistingAdditionalParserRequiresExplicitFixedFamilyOptIn()
    {Assert.Empty(Import("",false).Moves);var row=Assert.Single(Import("",true).Moves);Assert.Equal(2,row.StrikeCount);var effect=Assert.Single(row.SecondaryEffects!);Assert.Equal(SecondaryEffectKind.Poison,effect.Kind);Assert.Equal(20,effect.Chance);}
    [Theory][InlineData(".multiHit=TRUE,")][InlineData(".minimizeDoubleDamage=TRUE,")][InlineData(".newBehavior=TRUE,")]
    public void OtherFlagsStillRejectRatherThanSilentlyLowerToTwoHits(string extra)=>Assert.Empty(Import(extra,true).Moves);
}

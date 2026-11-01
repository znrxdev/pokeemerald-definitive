using System.Text.Json;
using Emerald.Core;
namespace Emerald.Battle;

/// <summary>AdjustStatStage followed by the ordinary stat-loss item/ability phase.
/// Self changes are certain. Mist, Flower Veil, reflection and ability suppression remain separate gaps.</summary>
public static class SourceStatRules067
{
    private sealed record Profile(Dictionary<string,ushort> Abilities,ushort ClearAmulet,bool IlluminatePreventsAccuracyLoss);
    private sealed record Document(Profile StatRules);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceStatRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.secondary-rules-067.json")!;
        return JsonSerializer.Deserialize<Document>(stream)!.StatRules;
    }
    public static SecondaryStatResult Resolve(SecondaryStatModifier change,byte before,ushort ability,ItemId? item,bool self,bool availabilityCheck=false,bool intimidate=false,bool stickyWeb=false)
    {
        bool Has(string name)=>ability==Data.Abilities[name];
        sbyte delta=Has("ABILITY_CONTRARY")?(sbyte)-change.Delta:Has("ABILITY_SIMPLE")?(sbyte)(2*change.Delta):change.Delta;
        if(availabilityCheck&&BattleStages.Change(before,delta)==before)
            return new(change.Stat,change.Accuracy,delta,before,before,SecondaryEffectFailure.StageAtLimit);
        SecondaryEffectFailure failure=SecondaryEffectFailure.None;
        if(delta<0&&!self)
        {
            if(intimidate&&(SourceEntryRules067.BlocksIntimidate(ability)||ability==SourceEntryRules067.GuardDogAbility&&before>BattleStages.Min))failure=SecondaryEffectFailure.AbilityBlocked;
            else if(item is{} held&&(ushort)held==Data.ClearAmulet&&SourceEntryItemRules067.Active(ability))failure=SecondaryEffectFailure.ItemBlocked;
            else if(stickyWeb&&ability==SourceHazardRules067.Ability("ABILITY_MIRROR_ARMOR"))failure=SecondaryEffectFailure.AbilityBlocked;
            else if(Has("ABILITY_CLEAR_BODY")||Has("ABILITY_WHITE_SMOKE")||Has("ABILITY_FULL_METAL_BODY")
                ||change.Stat==Stat.Attack&&Has("ABILITY_HYPER_CUTTER")
                ||change.Stat==Stat.Defense&&Has("ABILITY_BIG_PECKS")
                ||change.Accuracy==AccuracyStat.Accuracy&&(Has("ABILITY_KEEN_EYE")||Has("ABILITY_MINDS_EYE")||Data.IlluminatePreventsAccuracyLoss&&Has("ABILITY_ILLUMINATE")))
                failure=SecondaryEffectFailure.AbilityBlocked;
        }
        byte after=failure==SecondaryEffectFailure.None?BattleStages.Change(before,delta):before;
        if(after==before&&failure==SecondaryEffectFailure.None)failure=SecondaryEffectFailure.StageAtLimit;
        return new(change.Stat,change.Accuracy,delta,before,after,failure);
    }
}

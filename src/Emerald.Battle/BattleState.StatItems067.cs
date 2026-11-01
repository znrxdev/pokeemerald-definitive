using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public sealed record StatItemEvent067(int Actor,ItemId Item,string Timing,IReadOnlyList<SecondaryStatResult> Changes,int? TriggerActor=null,ushort? AfterAbility=null);
public static class SourceEntryItemRules067
{
    private sealed record Profile(int Schema,int Generation,ushort AdrenalineOrb,ushort WhiteHerb,ushort Klutz,sbyte OrbSpeedDelta);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceEntryItemRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.entry-items-067.json")!;
        var data=JsonSerializer.Deserialize<Profile>(stream)!;
        if(data.Schema!=1||data.Generation!=9||data.AdrenalineOrb!=(ushort)ItemId.AdrenalineOrb||data.WhiteHerb!=(ushort)ItemId.WhiteHerb||data.OrbSpeedDelta!=1)throw new InvalidDataException("Unreviewed source item profile.");return data;
    }
    public static bool Active(ushort ability)=>ability!=Data.Klutz;
    public static sbyte OrbDelta=>Data.OrbSpeedDelta;
}
public sealed partial class BattleState
{
    private int[] RawSpeedOrder067()
    {
        int[] raw=Enumerable.Range(0,_participants.Length).ToArray();
        for(int i=0;i<raw.Length;i++)for(int j=0;j<raw.Length;j++)
            if(_participants[raw[i]].Pokemon.CalculateStats().Speed>=_participants[raw[j]].Pokemon.CalculateStats().Speed)(raw[i],raw[j])=(raw[j],raw[i]);
        return raw;
    }
    private void TryAdrenalineOrb067(int triggerActor,int id,ushort? afterAbility,ref bool activated,List<StatItemEvent067> events)
    {
        var target=_participants[id];
        if(activated||target.Hp==0||target.HeldItem!=ItemId.AdrenalineOrb||!SourceEntryItemRules067.Active(target.Pokemon.AbilityId))return;
        // The caller is an Intimidate message. Source sets the shared guard before
        // its second queue, even if Speed is capped. removeitem follows the queue.
        activated=true;
        var change=SourceStatRules067.Resolve(new(Stat.Speed,SourceEntryItemRules067.OrbDelta),target.Stages[Stat.Speed],target.Pokemon.AbilityId,target.HeldItem,true);
        target.Stages[Stat.Speed]=change.After;target.HeldItem=null;
        events.Add(new(id,ItemId.AdrenalineOrb,"Intimidate",Array.AsReadOnly(new[]{change}),triggerActor,afterAbility));
    }
    private IReadOnlyList<StatItemEvent067> RestoreWhiteHerbs067(IEnumerable<int> order,string timing)
    {
        var events=new List<StatItemEvent067>();
        foreach(int id in order)
        {
            var p=_participants[id];if(p.Hp==0||p.HeldItem!=ItemId.WhiteHerb||!SourceEntryItemRules067.Active(p.Pokemon.AbilityId))continue;
            var changes=new List<SecondaryStatResult>();
            // Source walks battle stat indices; restoring is assignment, not an
            // ordinary boost (no Simple/Contrary or ability-stat-loss response).
            foreach(var stat in new[]{Stat.Hp,Stat.Attack,Stat.Defense,Stat.SpecialAttack,Stat.SpecialDefense,Stat.Speed})
                if(p.Stages[stat]<BattleStages.Default)
                {
                    byte before=p.Stages[stat];p.Stages[stat]=BattleStages.Default;
                    changes.Add(new(stat,null,(sbyte)(BattleStages.Default-before),before,BattleStages.Default,SecondaryEffectFailure.None));
                }
            foreach(var stat in Enum.GetValues<AccuracyStat>())
                if(p.AccuracyStages[stat]<BattleStages.Default)
                {
                    byte before=p.AccuracyStages[stat];p.AccuracyStages[stat]=BattleStages.Default;
                    changes.Add(new(null,stat,(sbyte)(BattleStages.Default-before),before,BattleStages.Default,SecondaryEffectFailure.None));
                }
            if(changes.Count==0)continue;
            p.HeldItem=null;events.Add(new(id,ItemId.WhiteHerb,timing,changes.AsReadOnly()));
        }
        return events.AsReadOnly();
    }
    internal void ConsumeOpponentOranBerry067()
    {
        RequireSingles();if(OpponentHeldItem!=ItemId.OranBerry)throw new InvalidOperationException("Opponent no longer holds the expected berry.");OpponentHeldItem=null;
    }
}

using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public sealed record Strike067(int Number,ushort ActorHpBefore,ushort ActorHpAfter,ushort TargetHpBefore,ushort TargetHpAfter,Sfc32State Before,Sfc32State After,ActionResult Result,ushort? Power=null);
public sealed record FixedStrikes067(int Actor,int Target,int Planned,int Applied,int HpDamage,string StopReason,IReadOnlyList<Strike067> Strikes,AccuracyResult? MissedAccuracy=null);
public static class SourceFixedStrikes067
{
    private sealed record Row(ushort Id,int Count);
    private sealed record Profile(int Schema,int Generation,Row[] Moves,Dictionary<string,ushort> SupportedAbilities,ushort[] EscalatingMoves,ushort[] PopulationMoves);
    private static readonly Profile Data=Load();
    private static readonly IReadOnlyDictionary<MoveId,int> Counts=Data.Moves.ToDictionary(r=>(MoveId)r.Id,r=>r.Count);
    public static bool SupportsAbility(ushort ability) => ability is SourceSpeciesAbilityRules110.Moxie
        or SourceSpeciesAbilityRules110.CompoundEyes
        || ability == SourceContactRules067.EffectSpore || Data.SupportedAbilities.Values.Contains(ability);
    private static Profile Load()
    {
        using var stream=typeof(SourceFixedStrikes067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.fixed-strikes-067.json")!;
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||d.Moves.Length!=15||d.Moves.Any(r=>r.Id==(ushort)MoveId.PopulationBomb?r.Count!=10:r.Count is <2 or >3)||!d.EscalatingMoves.Order().SequenceEqual(new ushort[]{167,741})||!d.PopulationMoves.SequenceEqual(new[]{(ushort)MoveId.PopulationBomb}))throw new InvalidDataException("Unreviewed fixed strike profile.");
        return d;
    }
    public static int Count(MoveId move)=>Counts.GetValueOrDefault(move,1);
    public static bool Escalates(MoveId move)=>Data.EscalatingMoves.Contains((ushort)move);
    public static bool IsPopulation(MoveId move)=>Data.PopulationMoves.Contains((ushort)move);
    public static bool ChecksEachHit(MoveId move)=>Escalates(move)||IsPopulation(move);
}
public sealed partial class BattleState
{
    // This bounded wave must not silently skip native per-hit abilities/items.
    private static readonly HashSet<ItemId> FixedStrikeItems067=[ItemId.OranBerry,ItemId.SitrusBerry,ItemId.LoadedDice,ItemId.ProtectivePads,ItemId.WhiteHerb,ItemId.AdrenalineOrb,ItemId.ClearAmulet,ItemId.CovertCloak,ItemId.SafetyGoggles,ItemId.HeavyDutyBoots,ItemId.QuickClaw];
    private void PreflightFixedStrikes067(int actor,MoveId move)
    {
        bool hasHitStat=_participants.Any(p=>p.Hp>0&&SourceHitStatRules067.Has(p.Pokemon.AbilityId))||_doublesReserves.SelectMany(side=>side).Any(p=>!p.IsFainted&&SourceHitStatRules067.Has(p.Pokemon.AbilityId));
        bool unsupported=_participants.Any(p=>p.Hp>0&&SourceHitStatRules067.UnsupportedAbilityContext(p.Pokemon.AbilityId))||_doublesReserves.SelectMany(side=>side).Any(p=>!p.IsFainted&&SourceHitStatRules067.UnsupportedAbilityContext(p.Pokemon.AbilityId));
        if(hasHitStat&&unsupported)throw new NotSupportedException("Hit-stat suppression/bypass requires separate source review; no turn committed.");
        if(SourceFixedStrikes067.Count(move)==1&&!SourceVariableStrikes067.Contains(move))return;
        if(_participants.Any(p=>p.Hp>0&&(!SourceFixedStrikes067.SupportsAbility(p.Pokemon.AbilityId)||p.HeldItem is{} item&&!FixedStrikeItems067.Contains(item)))
            ||_doublesReserves.SelectMany(side=>side).Any(p=>!p.IsFainted&&(!SourceFixedStrikes067.SupportsAbility(p.Pokemon.AbilityId)||p.HeldItem is{} item&&!FixedStrikeItems067.Contains(item))))
            throw new NotSupportedException("Multistrike sequence requires separate per-hit ability/item review; no turn committed.");
    }
    private ActionResult ExecuteStrikeSequence067(MoveData data,bool player,AccuracyResult accuracy,bool targetHasActed,int count,ref Sfc32Random random)
    {
        int actor=player?_attackerIndex:_defenderIndex,target=player?_defenderIndex:_attackerIndex;
        var hits=new List<Strike067>();var contacts=new List<ContactReaction067>();
        string stop="Completed";AccuracyResult? missed=null;
        for(int i=0;i<count;i++)
        {
            var user=_participants[actor];var victim=_participants[target];
            if(user.Hp==0){stop="ActorFainted";break;}
            if(victim.Hp==0){stop="TargetFainted";break;}
            if(user.Status.Condition is PrimaryStatusCondition.Sleep or PrimaryStatusCondition.Freeze){stop="ActorStatus";break;}
            var hitAccuracy=accuracy;
            if(i>0&&SourceFixedStrikes067.ChecksEachHit(data.Id)&&!SourceVariableStrikes067.SkipsLaterAccuracy(user.Pokemon.AbilityId,user.HeldItem))
            {
                hitAccuracy=RollAccuracy067(data,actor,target,ref random);
                if(!hitAccuracy.Hit){missed=hitAccuracy;stop="Miss";break;}
            }
            ushort actorBefore=user.Hp,targetBefore=victim.Hp;var before=random.Capture();
            int synchronizeBefore=_synchronizeReactions067.Count;
            ushort? power=SourceFixedStrikes067.Escalates(data.Id)?checked((ushort)(data.Power*(i+1))):null;
            var hit=ExecuteSelectedDamage067(data,player,hitAccuracy,targetHasActed,ref random,power,multihit:true);
            if(_synchronizeReactions067.Count>synchronizeBefore)hit=hit with{SynchronizeReactions=_synchronizeReactions067.Skip(synchronizeBefore).ToArray()};
            if(hit.ContactReactions is{} reactions)contacts.AddRange(reactions);
            hits.Add(new(i+1,actorBefore,user.Hp,targetBefore,victim.Hp,before,random.Capture(),hit,power));
        }
        var result=new FixedStrikes067(actor,target,count,hits.Count,hits.Sum(h=>checked((int)Math.Min(h.Result.Damage?.Damage??0,h.TargetHpBefore))),stop,hits.AsReadOnly(),missed);
        var effects=hits.SelectMany(h=>h.Result.SecondaryEffects??[]).ToArray();
        LastSecondaryEffects=effects;
        LastMessage=$"{data.Name} hit {hits.Count} times";
        // Per-strike damage/critical/survival are authoritative, just as spread
        // actions retain target results instead of inventing one damage roll.
        return new(true,true,data.Id,null,accuracy,SecondaryEffects:effects.Length==0?null:effects,ContactReactions:contacts.AsReadOnly(),FixedStrikes:result,StatItems:AggregateHitItems067(hits),HitStats:AggregateHitStats067(hits));
    }
}

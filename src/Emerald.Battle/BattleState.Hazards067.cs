using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public sealed record HazardPlacement067(int Actor,int Side,byte Before,byte After,bool Applied,string Hazard="Spikes");
public sealed record HazardRemoval067(int Actor,int Side,string Hazard,byte Layers);
public sealed record EntryHazard067(int Actor,string Hazard,byte Layers,ushort HpBefore,ushort HpAfter,string Reason,StatusApplicationResult? StatusEffect=null,SecondaryStatResult? StatChange=null,IReadOnlyList<StatReaction067>? Reactions=null);
public static class SourceHazardRules067
{
    private sealed record MoveRow(ushort Id,string Name,ushort Power,byte Accuracy,byte Pp,string Type,string Category,string Target,string PrimaryEffect);
    private sealed record Profile(int Schema,int Generation,MoveRow Spikes,MoveRow StealthRock,MoveRow ToxicSpikes,byte ToxicMaximumLayers,MoveRow StickyWeb,sbyte WebSpeedDelta,int WebGeneration,Dictionary<double,int> RockDivisors,int RockMinimumDamage,byte MaximumLayers,int DivisorLayerBase,int DivisorFactor,int MinimumDamage,ushort Boots,Dictionary<string,ushort> Abilities);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceHazardRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.hazards-067.json")!;
        var p=JsonSerializer.Deserialize<Profile>(stream)!;
        if(p.StickyWeb.Id!=(ushort)MoveId.StickyWeb||p.StickyWeb.PrimaryEffect!="EFFECT_STICKY_WEB"||p.StickyWeb.Target!="TARGET_OPPONENTS_FIELD"||p.WebSpeedDelta!=-1||p.WebGeneration!=9)throw new InvalidDataException("Unreviewed Sticky Web source profile.");
        if(p.ToxicSpikes.Id!=(ushort)MoveId.ToxicSpikes||p.ToxicSpikes.PrimaryEffect!="EFFECT_TOXIC_SPIKES"||p.ToxicSpikes.Target!="TARGET_OPPONENTS_FIELD"||p.ToxicMaximumLayers!=2)throw new InvalidDataException("Unreviewed Toxic Spikes source profile.");
        if(p.Schema!=1||p.Generation!=9||p.Spikes.Id!=(ushort)MoveId.Spikes||p.Spikes.PrimaryEffect!="EFFECT_SPIKES"||p.Spikes.Target!="TARGET_OPPONENTS_FIELD"||p.Spikes.Category!="DAMAGE_CATEGORY_STATUS"||p.MaximumLayers!=3||p.DivisorLayerBase!=5||p.DivisorFactor!=2||p.MinimumDamage!=1||p.Boots!=(ushort)ItemId.HeavyDutyBoots||p.StealthRock.Id!=(ushort)MoveId.StealthRock||p.StealthRock.PrimaryEffect!="EFFECT_STEALTH_ROCK"||p.StealthRock.Target!="TARGET_OPPONENTS_FIELD"||p.StealthRock.Type!="TYPE_ROCK"||p.RockMinimumDamage!=1||p.RockDivisors.Count!=5)throw new InvalidDataException("Unreviewed ordinary hazard source profile.");return p;
    }
    public static MoveData SpikesDefinition=>new(MoveId.Spikes,Data.Spikes.Name,Data.Spikes.Power,Data.Spikes.Accuracy,Data.Spikes.Pp,SourcePokemonData.ParseType(Data.Spikes.Type),MoveCategory.Status);
    public static MoveData StealthRockDefinition=>new(MoveId.StealthRock,Data.StealthRock.Name,Data.StealthRock.Power,Data.StealthRock.Accuracy,Data.StealthRock.Pp,SourcePokemonData.ParseType(Data.StealthRock.Type),MoveCategory.Status);
    public static MoveData ToxicSpikesDefinition=>new(MoveId.ToxicSpikes,Data.ToxicSpikes.Name,Data.ToxicSpikes.Power,Data.ToxicSpikes.Accuracy,Data.ToxicSpikes.Pp,SourcePokemonData.ParseType(Data.ToxicSpikes.Type),MoveCategory.Status);
    public static MoveData StickyWebDefinition=>new(MoveId.StickyWeb,Data.StickyWeb.Name,Data.StickyWeb.Power,Data.StickyWeb.Accuracy,Data.StickyWeb.Pp,SourcePokemonData.ParseType(Data.StickyWeb.Type),MoveCategory.Status);
    public static sbyte WebSpeedDelta=>Data.WebSpeedDelta;
    public static byte ToxicMaximumLayers=>Data.ToxicMaximumLayers;
    public static int RockDamage(ushort maxHp,double factor)=>factor==0?0:Math.Max(Data.RockMinimumDamage,maxHp/Data.RockDivisors[factor]);
    public static byte MaximumLayers=>Data.MaximumLayers;
    public static ushort Ability(string name)=>Data.Abilities[name];
    public static int Damage(ushort maxHp,byte layers)=>Math.Max(Data.MinimumDamage,maxHp/((Data.DivisorLayerBase-layers)*Data.DivisorFactor));
}
public sealed partial class BattleState
{
    private readonly byte[] _spikesLayers067=[0,0];
    private readonly byte[] _toxicSpikesLayers067=[0,0];
    private readonly List<MoveId>[] _entryHazards067=[[],[]];
    private IReadOnlyList<HazardRemoval067> RemoveSideHazards067(int actor)
    {
        int side=actor&1;var removed=new List<HazardRemoval067>();
        // Native cleanup visits hazard enum order, independently of placement order.
        foreach(var move in new[]{MoveId.Spikes,MoveId.StickyWeb,MoveId.ToxicSpikes,MoveId.StealthRock})
        {
            if(!_entryHazards067[side].Remove(move))continue;
            byte layers=move switch{MoveId.Spikes=>_spikesLayers067[side],MoveId.ToxicSpikes=>_toxicSpikesLayers067[side],_=>1};
            if(move==MoveId.Spikes)_spikesLayers067[side]=0;if(move==MoveId.ToxicSpikes)_toxicSpikesLayers067[side]=0;
            removed.Add(new(actor,side,move.ToString(),layers));
        }
        return removed.AsReadOnly();
    }
    private static bool IsEntryHazardMove067(MoveId move)=>move is MoveId.Spikes or MoveId.StealthRock or MoveId.ToxicSpikes or MoveId.StickyWeb;
    public bool HasStickyWeb067(int side)=>side is 0 or 1?_entryHazards067[side].Contains(MoveId.StickyWeb):throw new ArgumentOutOfRangeException(nameof(side));
    public byte ToxicSpikesLayers067(int side)=>side is 0 or 1?_toxicSpikesLayers067[side]:throw new ArgumentOutOfRangeException(nameof(side));
    public bool HasStealthRock067(int side)=>side is 0 or 1?_entryHazards067[side].Contains(MoveId.StealthRock):throw new ArgumentOutOfRangeException(nameof(side));
    public byte SpikesLayers067(int side)=>side is 0 or 1?_spikesLayers067[side]:throw new ArgumentOutOfRangeException(nameof(side));
    private void PreflightHazardMove067(int actor,MoveId move)
    {
        if(!IsEntryHazardMove067(move))return;
        if(_participants.Where((p,id)=>p.Hp>0&&(id&1)!=(actor&1)).Any(p=>p.Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_MAGIC_BOUNCE"))
            ||_participants.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_NEUTRALIZING_GAS")))
            throw new NotSupportedException("Hazard reflection/ability suppression requires a separate source phase; no move committed.");
    }
    private void PreflightHazardEntry067(IReadOnlyList<BattleParticipant067> members,IEnumerable<int> entrants)
    {
        int[] affected=entrants.Where(id=>members[id].Hp>0&&_entryHazards067[id&1].Count>0).ToArray();if(affected.Length==0)return;
        if(members.Any(p=>p.Hp>0&&p.Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_NEUTRALIZING_GAS"))
            ||affected.Any(id=>members[id].Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_WIMP_OUT")||members[id].Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_EMERGENCY_EXIT")))
            throw new NotSupportedException("Hazard suppression/EmergencyExit entry phase is not supported; no replacement committed.");
        if(affected.Any(id=>members[id].HeldItem is{} item&&!Enum.IsDefined(item)))throw new NotSupportedException("Unreviewed hazard held-item context; no entry committed.");
        if(affected.Any(id=>HasStickyWeb067(id&1))&&members.Any(p=>p.Hp>0&&(p.Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_FLOWER_VEIL")||p.Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_OPPORTUNIST")||SourceEntryRules067.HasUnsupportedReactionItem067(p.HeldItem))))
            throw new NotSupportedException("Unreviewed Sticky Web allied protection/boost-copy or EjectPack reaction; no entry committed.");
        foreach(int id in affected.Where(id=>_toxicSpikesLayers067[id&1]>0))
        if(members.Where((p,index)=>p.Hp>0&&(index&1)==(id&1)).Any(p=>p.Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_PASTEL_VEIL")||p.Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_FLOWER_VEIL"))
            ||members[id].Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_SHIELDS_DOWN"))
            throw new NotSupportedException("Unreviewed allied/form status immunity during Toxic Spikes; no entry committed.");
    }
    private ActionResult PlaceEntryHazard067(int actor,MoveId move)
    {
        int side=(actor&1)^1;byte before=move switch{MoveId.Spikes=>_spikesLayers067[side],MoveId.ToxicSpikes=>_toxicSpikesLayers067[side],_=>(byte)(_entryHazards067[side].Contains(move)?1:0)};
        int cap=move switch{MoveId.Spikes=>SourceHazardRules067.MaximumLayers,MoveId.ToxicSpikes=>SourceHazardRules067.ToxicMaximumLayers,_=>1};bool applied=before<cap;
        if(applied){if(!_entryHazards067[side].Contains(move))_entryHazards067[side].Add(move);if(move==MoveId.Spikes)_spikesLayers067[side]++;if(move==MoveId.ToxicSpikes)_toxicSpikesLayers067[side]++;}
        string name=move.ToString();
        LastMessage=applied?name+" placed on the opposing field":name+" already at the source cap";
        return new(true,true,move,null,null,Hazard:new(actor,side,before,(byte)(applied?before+1:before),applied,name));
    }
    private static bool IsGroundedForHazards067(BattleParticipant067 p)
        =>p.Pokemon.AbilityId!=SourceHazardRules067.Ability("ABILITY_LEVITATE")&&p.Pokemon.AbilityId!=SourceHazardRules067.Ability("ABILITY_EELEVATE")&&!SpeciesCatalog.Get(p.Pokemon.Species).Types.Contains(PokemonType.Flying);
    private IReadOnlyList<EntryHazard067> ApplyEntryHazards067(int actor,BattleParticipant067 p,bool projectHpOnly=false)
    {
        var events=new List<EntryHazard067>();
        foreach(var move in _entryHazards067[actor&1].ToArray())
        {
            if(p.Hp==0)break;
            if(move==MoveId.StickyWeb)
            {
                if(projectHpOnly)continue;
                string webReason;SecondaryStatResult? change=null;IReadOnlyList<StatReaction067>? reactions=null;
                if(p.HeldItem==ItemId.HeavyDutyBoots&&SourceEntryItemRules067.Active(p.Pokemon.AbilityId))webReason="HeavyDutyBoots";
                else if(!IsGroundedForHazards067(p))webReason="Ungrounded";
                else
                {
                    // The source opcode uses a self battler context but a non-certain
                    // loss: stat blockers apply and Gen9 explicitly allows Defiant.
                    change=SourceStatRules067.Resolve(new(Stat.Speed,SourceHazardRules067.WebSpeedDelta),p.Stages[Stat.Speed],p.Pokemon.AbilityId,p.HeldItem,false,stickyWeb:true);
                    p.Stages[Stat.Speed]=change.After;
                    reactions=ResolveStatReaction067(actor,actor,change,stickyWeb:true);
                    webReason=change.Failure==SecondaryEffectFailure.None?"Applied":change.Failure.ToString();
                }
                events.Add(new(actor,"StickyWeb",1,p.Hp,p.Hp,webReason,StatChange:change,Reactions:reactions));continue;
            }
            if(move==MoveId.ToxicSpikes)
            {
                // Voluntary-switch preflight projects immediate HP only. Status and
                // absorption must not mutate the live field while examining choices.
                if(projectHpOnly)continue;
                byte toxicLayers=_toxicSpikesLayers067[actor&1];string toxicReason;StatusApplicationResult? status=null;
                var types=SpeciesCatalog.Get(p.Pokemon.Species).Types;
                if(!IsGroundedForHazards067(p))toxicReason="Ungrounded";
                else if(types.Contains(PokemonType.Poison))
                {_toxicSpikesLayers067[actor&1]=0;_entryHazards067[actor&1].Remove(move);toxicReason="Absorbed";}
                else if(p.HeldItem==ItemId.HeavyDutyBoots&&SourceEntryItemRules067.Active(p.Pokemon.AbilityId))toxicReason="HeavyDutyBoots";
                else
                {
                    var condition=toxicLayers>=2?PrimaryStatusCondition.ToxicPoison:PrimaryStatusCondition.Poison;
                    // Poison applications use the shared status boundary and draw no RNG.
                    status=p.Status.TryApply(condition,types[0],types.Count>1?types[1]:null,SourceSecondaryRules067.StatusImmune(condition,p.Pokemon.AbilityId));
                    toxicReason=status.Value.Applied?"Applied":status.Value.Failure.ToString();
                }
                events.Add(new(actor,"ToxicSpikes",toxicLayers,p.Hp,p.Hp,toxicReason,status));continue;
            }
            ushort before=p.Hp;ushort ability=p.Pokemon.AbilityId;string reason="Applied";bool spikes=move==MoveId.Spikes;byte layers=spikes?_spikesLayers067[actor&1]:(byte)1;
            if(ability==SourceHazardRules067.Ability("ABILITY_MAGIC_GUARD"))reason="MagicGuard";
            else if(p.HeldItem==ItemId.HeavyDutyBoots&&SourceEntryItemRules067.Active(ability))reason="HeavyDutyBoots";
            else if(spikes&&!IsGroundedForHazards067(p))reason="Ungrounded";
            else
            {
                int damage=spikes?SourceHazardRules067.Damage(p.Pokemon.CalculateStats().Hp,layers):SourceHazardRules067.RockDamage(p.Pokemon.CalculateStats().Hp,TypeEffectiveness.Multiplier(PokemonType.Rock,SpeciesCatalog.Get(p.Pokemon.Species).Types));
                if(damage==0)reason="TypeImmune";else p.Hp=(ushort)Math.Max(0,p.Hp-damage);
            }
            events.Add(new(actor,spikes?"Spikes":"StealthRock",layers,before,p.Hp,reason));
        }
        if(!projectHpOnly)p.ClearPrimaryStatusOnFaint();
        return events.AsReadOnly();
    }
}

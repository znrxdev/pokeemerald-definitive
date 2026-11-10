using Emerald.Battle;
using Emerald.Core;
using System.Text.Json;
namespace Emerald.Application;

public enum WildStepStatus { Immunity,NoEncounter,Encountered,Unsupported }
public sealed record WildStepResult(WildStepStatus Status,string Reason,int? TileRoll,int? RateRoll,int? SlotRoll,int? Slot,PartyPokemon? Opponent,Sfc32State Before,Sfc32State After);
public sealed record LandEncounterCheckpoint001(int Schema,Sfc32State Random,int ImmunitySteps,int PreviousBehavior);

/// <summary>Source-backed land encounter tables. A single owned RNG crosses world, creation and battle.
/// This profile is limited to fresh-game conditions and source-reviewed non-modifying lead abilities/items.</summary>
public sealed class LandWildEncounter067
{
    private sealed record SlotData(ushort SpeciesId,string Symbol,byte MinLevel,byte MaxLevel);
    private sealed record MapData(string Map,int EncounterRate,SlotData[] Slots,ushort RegionMapSection);
    private sealed record HeldData(ushort Species,ushort Common,ushort Rare);
    private sealed record Document(int Schema,MapData[] Maps,HeldData[] HeldItems,int RateMultiplier,int RateMax,
        int ImmunitySteps,int[] SlotWeights,int[] LandBehaviors,Dictionary<string,string> SourceHashes,
        string SourcePlanSha256,string Route102SourcePlanSha256);
    private static readonly Document Data=Load();
    // GEN_LATEST is GEN_9. sSynchronizeModes[WILDMON_ORIGIN] uses IsFalse.
    private static readonly HashSet<ushort> SupportedLeadAbilities=[19,22,27,28,33,34,36,44,48,50,51,53,62,65,66,67,82,90,93,95,155];
    private readonly ApplicationGameState _state;
    private ref Sfc32Random _random=>ref _state.Random;
    private int _steps;
    private int _previousBehavior;
    public Sfc32State RandomState=>_random.Capture();
    public int ImmunitySteps=>_steps;
    public LandWildEncounter067(ApplicationGameState state) => _state=state;
    private static Document Load()
    {
        using var stream=typeof(LandWildEncounter067).Assembly.GetManifestResourceStream("Emerald.Application.Data.land-encounters-001.json")??throw new InvalidDataException("Missing verified land encounter data.");
        var data=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty land encounter data.");
        if (data.Schema != 3 || data.Maps.Length == 0 || data.Maps.Select(map => map.Map).Distinct().Count() != data.Maps.Length ||
            data.Maps.Any(map => map.EncounterRate is <= 0 or > 180 || map.Slots.Length != 12 || map.RegionMapSection == 0 ||
                map.Slots.Any(slot => slot.MinLevel is 0 || slot.MaxLevel > 100 || slot.MinLevel > slot.MaxLevel)) ||
            data.RateMultiplier != 16 || data.RateMax != 2880 || data.ImmunitySteps != 4 || data.SlotWeights.Length != 12 ||
            data.SlotWeights.Any(weight => weight <= 0) || data.SlotWeights.Sum() != 100 || data.LandBehaviors.Length == 0 ||
            data.SourcePlanSha256.Length != 64 || data.Route102SourcePlanSha256.Length != 64 ||
            data.SourceHashes.Any(pair => pair.Value.Length != 64) ||
            data.HeldItems.Select(item => item.Species).Distinct().Count() != data.HeldItems.Length ||
            data.Maps.SelectMany(map => map.Slots).Any(slot => !data.HeldItems.Any(item => item.Species == slot.SpeciesId)))
            throw new InvalidDataException("Unreviewed land encounter projection.");
        return data;
    }

    internal static ushort RegionMapSection(string map) => Data.Maps.Single(entry => entry.Map == map).RegionMapSection;

    public WildStepResult Step(string map,int behavior,PartyPokemon lead,bool specialFieldState=false,int repelSteps=0)
    {
        var before=_random.Capture();int? tile=null,rate=null,slotRoll=null,slotIndex=null;
        WildStepResult Result(WildStepStatus status,string reason,PartyPokemon? opponent=null)=>new(status,reason,tile,rate,slotRoll,slotIndex,opponent,before,_random.Capture());
        var profile=Data.Maps.SingleOrDefault(m=>m.Map==map);
        if(repelSteps is <0 or >=0x8000 || specialFieldState||!SupportedLeadAbilities.Contains(lead.Pokemon.AbilityId)||
            lead.HeldItem is not (null or ItemId.BigRoot or ItemId.MentalHerb or ItemId.PowerHerb
                or ItemId.PechaBerry or ItemId.OranBerry or ItemId.BrightPowder or ItemId.Potion or ItemId.Revive or ItemId.PrettyFeather
                or ItemId.GreatBall or ItemId.SuperPotion or ItemId.Repel or ItemId.XAttack or ItemId.XDefense or ItemId.XSpeed))
            return Result(WildStepStatus.Unsupported,"Encounter modifier requires a source-reviewed handler");
        if(_steps<Data.ImmunitySteps){_steps++;_previousBehavior=behavior;return Result(WildStepStatus.Immunity,"Source post-battle encounter immunity");}
        if(profile is null||!Data.LandBehaviors.Contains(behavior)){_previousBehavior=behavior;return Result(WildStepStatus.NoEncounter,"No source land encounter check");}
        // Keep the draw sequence private until the selected species can be built.
        // An unsupported slot on one map must not invalidate the other maps.
        var random=_random;
        if(_previousBehavior!=behavior)
        {
            tile=random.Next16()%100;
            if(tile>=60)
            {
                _random=random;_previousBehavior=behavior;
                return Result(WildStepStatus.NoEncounter,"Source first-metatile encounter check skipped");
            }
        }
        rate=random.Next16()%Data.RateMax;
        if(rate>=profile.EncounterRate*Data.RateMultiplier)
        {
            _random=random;_previousBehavior=behavior;
            return Result(WildStepStatus.NoEncounter,"Source encounter rate did not pass");
        }
        slotRoll=random.Next16()%100;int sum=0;
        for(int i=0;i<Data.SlotWeights.Length;i++){sum+=Data.SlotWeights[i];if(slotRoll<sum){slotIndex=i;break;}}
        var chosen=profile.Slots[slotIndex!.Value];int range=chosen.MaxLevel-chosen.MinLevel+1;
        byte level=(byte)(chosen.MinLevel+random.Next16()%range); // source consumes a draw even for a one-level range
        if(repelSteps>0 && level<lead.Pokemon.Level)
        {
            _random=random;_previousBehavior=behavior;
            return Result(WildStepStatus.NoEncounter,"Repel prevented a lower-level encounter");
        }
        // IsAbilityAllowingEncounter runs after the level roll and before PID/IV.
        if (lead.Pokemon.AbilityId is 22 or 51 && lead.Pokemon.Level > 5 && level <= lead.Pokemon.Level - 5 &&
            random.Next16() % 2 == 0)
        {
            _random=random;_previousBehavior=behavior;
            return Result(WildStepStatus.NoEncounter,"Lead ability repelled a lower-level encounter");
        }
        var wild=SourceProgressionRules067.CreateOrdinaryWild((SpeciesId)chosen.SpeciesId,level,ref random);
        // SetWildMonHeldItem always consumes one draw, including SPECIES with no items.
        int itemRoll=random.Next16()%100;var items=Data.HeldItems.Single(h=>h.Species==chosen.SpeciesId);
        ushort held=itemRoll<45?(ushort)0:itemRoll<95?items.Common:items.Rare;
        wild=wild with{HeldItem=held==0?null:(ItemId)held,OriginalTrainerId=_state.PlayerIdentity?.OriginalTrainerId};
        _random=random;_previousBehavior=behavior;_steps=0;
        return Result(WildStepStatus.Encountered,"Source "+map+" land encounter",wild);
    }
    internal Sfc32Random CurrentRandom=>_random;
    internal void Resume(Sfc32State state)=>_random.Restore(state);
    internal void RestartBattleImmunity102()=>_steps=0;
    public LandEncounterCheckpoint001 CaptureCheckpoint104()=>new(1,RandomState,_steps,_previousBehavior);
    internal void RestoreTransient(LandEncounterCheckpoint001 c){_steps=c.ImmunitySteps;_previousBehavior=c.PreviousBehavior;}
    public void ResetOnEntry()=>_steps=0;
}

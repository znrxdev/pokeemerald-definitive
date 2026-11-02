using Emerald.Battle;
using Emerald.Core;
using System.Text.Json;
namespace Emerald.Application;

public enum WildStepStatus { Immunity,NoEncounter,Encountered,Unsupported }
public sealed record WildStepResult(WildStepStatus Status,string Reason,int? TileRoll,int? RateRoll,int? SlotRoll,int? Slot,PartyPokemon? Opponent,Sfc32State Before,Sfc32State After);
public sealed record LandEncounterCheckpoint001(int Schema,Sfc32State Random,int ImmunitySteps,int PreviousBehavior);

/// <summary>Source-backed Route 101 walking profile. A single owned RNG crosses world, creation and battle.
/// This profile is limited to fresh-game conditions and source-reviewed non-modifying lead abilities/items.</summary>
public sealed class LandWildEncounter067
{
    private sealed record SlotData(ushort SpeciesId,string Symbol,byte MinLevel,byte MaxLevel);
    private sealed record MapData(string Map,int EncounterRate,SlotData[] Slots);
    private sealed record HeldData(ushort Species,ushort Common,ushort Rare);
    private sealed record Document(int Schema,MapData[] Maps,HeldData[] HeldItems,int RateMultiplier,int RateMax,int ImmunitySteps,int[] SlotWeights,int[] LandBehaviors,Dictionary<string,string> SourceHashes,string SourcePlanSha256);
    private static readonly Document Data=Load();
    private static readonly HashSet<ushort> OrdinaryLeadAbilities=[19,50,53,65,66,67,82,95,155];
    private readonly ApplicationGameState _state;
    private ref Sfc32Random _random=>ref _state.Random;
    private int _steps;
    private int _previousBehavior;
    public Sfc32State RandomState=>_random.Capture();
    public int ImmunitySteps=>_steps;
    public LandWildEncounter067(ApplicationGameState state)
    {
        _state=state;
        foreach(var slot in Data.Maps.SelectMany(m=>m.Slots))_=SourceProgressionRules067.InitialMoves((SpeciesId)slot.SpeciesId,slot.MinLevel);
    }
    private static Document Load()
    {
        using var stream=typeof(LandWildEncounter067).Assembly.GetManifestResourceStream("Emerald.Application.Data.land-encounters-001.json")??throw new InvalidDataException("Missing verified Route 101 source data.");
        var data=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty Route 101 source data.");
        if(data.Schema!=2||data.Maps.Length!=2||data.Maps.Any(m=>m.EncounterRate!=20||m.Slots.Length!=12)||data.RateMultiplier!=16||data.RateMax!=2880||data.ImmunitySteps!=4||data.SlotWeights.Length!=12||data.SlotWeights.Sum()!=100||data.LandBehaviors.Length==0||data.SourcePlanSha256.Length!=64||data.SourceHashes.Any(pair=>pair.Value.Length!=64))throw new InvalidDataException("Unreviewed Route 101 profile.");
        return data;
    }
    public WildStepResult Step(string map,int behavior,PartyPokemon lead,bool specialFieldState=false)
    {
        var before=_random.Capture();int? tile=null,rate=null,slotRoll=null,slotIndex=null;
        WildStepResult Result(WildStepStatus status,string reason,PartyPokemon? opponent=null)=>new(status,reason,tile,rate,slotRoll,slotIndex,opponent,before,_random.Capture());
        var profile=Data.Maps.SingleOrDefault(m=>m.Map==map);
        if(specialFieldState||!OrdinaryLeadAbilities.Contains(lead.Pokemon.AbilityId)||lead.HeldItem is not(null or ItemId.BigRoot))
            return Result(WildStepStatus.Unsupported,"Encounter modifier requires a source-reviewed handler");
        if(profile is null&&map=="MAP_ROUTE102")return Result(WildStepStatus.Unsupported,"Route102 land table is outside this reviewed campaign profile.");
        if(_steps<Data.ImmunitySteps){_steps++;_previousBehavior=behavior;return Result(WildStepStatus.Immunity,"Source post-battle encounter immunity");}
        if(profile is null||!Data.LandBehaviors.Contains(behavior)){_previousBehavior=behavior;return Result(WildStepStatus.NoEncounter,"No Route 101 land encounter check");}
        if(specialFieldState||!OrdinaryLeadAbilities.Contains(lead.Pokemon.AbilityId)||lead.HeldItem is not(null or ItemId.BigRoot))
            return Result(WildStepStatus.Unsupported,"Encounter modifier requires a source-reviewed handler");
        if(_previousBehavior!=behavior)
        {
            tile=_random.Next16()%100;_previousBehavior=behavior;
            if(tile>=60)return Result(WildStepStatus.NoEncounter,"Source first-metatile encounter check skipped");
        }
        _previousBehavior=behavior;
        rate=_random.Next16()%Data.RateMax;
        if(rate>=profile.EncounterRate*Data.RateMultiplier)return Result(WildStepStatus.NoEncounter,"Source encounter rate did not pass");
        slotRoll=_random.Next16()%100;int sum=0;
        for(int i=0;i<Data.SlotWeights.Length;i++){sum+=Data.SlotWeights[i];if(slotRoll<sum){slotIndex=i;break;}}
        var chosen=profile.Slots[slotIndex!.Value];int range=chosen.MaxLevel-chosen.MinLevel+1;
        byte level=(byte)(chosen.MinLevel+_random.Next16()%range); // source consumes a draw even for a one-level range
        var wild=SourceProgressionRules067.CreateOrdinaryWild((SpeciesId)chosen.SpeciesId,level,ref _random);
        // SetWildMonHeldItem always consumes one draw, including SPECIES with no items.
        int itemRoll=_random.Next16()%100;var items=Data.HeldItems.Single(h=>h.Species==chosen.SpeciesId);
        ushort held=itemRoll<45?(ushort)0:itemRoll<95?items.Common:items.Rare;
        wild=wild with{HeldItem=held==0?null:(ItemId)held,OriginalTrainerId=_state.PlayerIdentity?.OriginalTrainerId};
        _steps=0;return Result(WildStepStatus.Encountered,"Source "+map+" land encounter",wild);
    }
    internal Sfc32Random CurrentRandom=>_random;
    internal void Resume(Sfc32State state)=>_random.Restore(state);
    internal void RestartBattleImmunity102()=>_steps=0;
    public LandEncounterCheckpoint001 CaptureCheckpoint104()=>new(1,RandomState,_steps,_previousBehavior);
    internal void RestoreTransient(LandEncounterCheckpoint001 c){_steps=c.ImmunitySteps;_previousBehavior=c.PreviousBehavior;}
    public void ResetOnEntry()=>_steps=0;
}

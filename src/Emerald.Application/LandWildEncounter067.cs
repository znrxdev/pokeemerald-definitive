using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using System.Text.Json;
namespace Emerald.Application;

public enum WildStepStatus { Immunity,NoEncounter,Encountered,Unsupported }
public sealed record WildStepResult(WildStepStatus Status,string Reason,int? TileRoll,int? RateRoll,int? SlotRoll,int? Slot,PartyPokemon? Opponent,Sfc32State Before,Sfc32State After);
public sealed record LandEncounterCheckpoint001(int Schema,Sfc32State Random,int ImmunitySteps,int PreviousBehavior);

/// <summary>Source-backed ordinary land and water encounters. A single owned RNG crosses world, creation and battle.
/// This profile is limited to fresh-game conditions and source-reviewed non-modifying lead abilities/items.</summary>
public sealed class LandWildEncounter067
{
    private sealed record SlotData(ushort SpeciesId,string Symbol,byte MinLevel,byte MaxLevel);
    private sealed record MapData(string Map,int EncounterRate,SlotData[] Slots,ushort RegionMapSection);
    private sealed record HeldData(ushort Species,ushort Common,ushort Rare);
    private sealed record Document(int Schema,MapData[] Maps,HeldData[] HeldItems,int RateMultiplier,int RateMax,
        int ImmunitySteps,int[] SlotWeights,int[] LandBehaviors,Dictionary<string,string> SourceHashes,
        string SourcePlanSha256,string Route102SourcePlanSha256);
    private sealed record WaterDocument(int Schema,int Generation,MapData[] Maps,int[] SlotWeights,HeldData[] HeldItems,
        Dictionary<string,string> SourceHashes,string SourcePlanSha256);
    private static readonly Document Data=Load();
    private static readonly WaterDocument Water=LoadWater();
    // GEN_LATEST is GEN_9. sSynchronizeModes[WILDMON_ORIGIN] uses IsFalse.
    // Marill's Huge Power (37), Thick Fat (47) and Sap Sipper (157) have
    // no ordinary lead rate, slot, level, identity or held-item modifier.
    // Drizzle, Damp, Shed Skin and Truant leave the field draws unchanged.
    // Vital Spirit modifies the level roll after selection of the slot.
    private static readonly HashSet<ushort> SupportedLeadAbilities=
        [2,6,19,22,27,28,33,34,36,37,44,47,48,50,51,53,SourceShedSkinRules106.Ability,62,65,66,67,
            SourceTruantRules.Truant, SourceTruantRules.VitalSpirit,
            SourceSpeciesAbilityRules110.CompoundEyes, SourceSpeciesAbilityRules110.Swarm, SourceSpeciesAbilityRules110.Rivalry,
            SourceSpeciesAbilityRules110.Moxie, 82,90,93,95,155,157];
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

    private static WaterDocument LoadWater()
    {
        using var stream=typeof(LandWildEncounter067).Assembly.GetManifestResourceStream("Emerald.Application.Data.water-encounters-002.json")
            ??throw new InvalidDataException("The source water encounter profile is missing.");
        var water=JsonSerializer.Deserialize<WaterDocument>(stream)??throw new InvalidDataException("The source water encounter profile is empty.");
        if(water.Schema!=1 || water.Generation!=9 || water.Maps.Length!=3 ||
            water.Maps.Select(m=>m.Map).Distinct().Count()!=water.Maps.Length ||
            !water.SlotWeights.SequenceEqual(new[]{60,30,5,4,1}) || water.SourcePlanSha256.Length!=64 ||
            water.SourceHashes.Count<10 || water.SourceHashes.Values.Any(h=>h.Length!=64 || !h.All(char.IsAsciiHexDigit)) ||
            water.HeldItems.Select(h=>h.Species).Distinct().Count()!=water.HeldItems.Length ||
            water.Maps.Any(m=>m.EncounterRate is <=0 or >180 || m.RegionMapSection==0 || m.Slots.Length!=5 ||
                m.Slots.Any(slot=>slot.MinLevel==0 || slot.MaxLevel>100 || slot.MinLevel>slot.MaxLevel ||
                    !Data.HeldItems.Concat(water.HeldItems).Any(h=>h.Species==slot.SpeciesId))))
            throw new InvalidDataException("The water encounter profile requires source review.");
        return water;
    }

    internal static ushort? FindRegionMapSection(string map) =>
        Data.Maps.Concat(Water.Maps).FirstOrDefault(entry=>entry.Map==map)?.RegionMapSection;

    internal static ushort RegionMapSection(string map) => FindRegionMapSection(map)
        ?? throw new InvalidDataException($"Map '{map}' has no registered wild encounter region.");

    public WildStepResult Step(string map,int behavior,PartyPokemon lead,bool specialFieldState=false,int repelSteps=0,bool surfing=false,
        WorldEncounterTable? authoredLand = null, WorldEncounterTable? authoredWater = null)
    {
        var before=_random.Capture();int? tile=null,rate=null,slotRoll=null,slotIndex=null;
        WildStepResult Result(WildStepStatus status,string reason,PartyPokemon? opponent=null)=>new(status,reason,tile,rate,slotRoll,slotIndex,opponent,before,_random.Capture());
        var authored = surfing ? authoredWater : authoredLand;
        var profile=(surfing?Water.Maps:Data.Maps).SingleOrDefault(m=>m.Map==map);
        if(repelSteps is <0 or >=0x8000 || specialFieldState||!SupportedLeadAbilities.Contains(lead.Pokemon.AbilityId)||
            lead.HeldItem is not (null or ItemId.BigRoot or ItemId.MentalHerb or ItemId.PowerHerb
                or ItemId.PechaBerry or ItemId.OranBerry or ItemId.BrightPowder or ItemId.Potion or ItemId.Revive or ItemId.PrettyFeather
                or ItemId.MysticWater or ItemId.PoisonBarb
                or ItemId.GreatBall or ItemId.SuperPotion or ItemId.Repel or ItemId.XAttack or ItemId.XDefense or ItemId.XSpeed
                or ItemId.OrangeMail))
            return Result(WildStepStatus.Unsupported,"Encounter modifier requires a source-reviewed handler");
        if(_steps<Data.ImmunitySteps){_steps++;_previousBehavior=behavior;return Result(WildStepStatus.Immunity,"Source post-battle encounter immunity");}
        bool eligible = surfing ? SourceSurfRules002.HasWaterEncounters(behavior) :
            authored is not null ? behavior == 2 : Data.LandBehaviors.Contains(behavior);
        if ((profile is null && authored is null) || !eligible)
        {
            _previousBehavior = behavior;
            string method = surfing ? "water" : "land";
            return Result(WildStepStatus.NoEncounter, $"No source {method} encounter check");
        }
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
        if(rate>=(authored?.Rate ?? profile!.EncounterRate)*Data.RateMultiplier)
        {
            _random=random;_previousBehavior=behavior;
            return Result(WildStepStatus.NoEncounter,"Source encounter rate did not pass");
        }
        slotRoll = random.Next16() % 100;
        var legacyWeights = surfing ? Water.SlotWeights : Data.SlotWeights;
        int sum = 0;
        for (int slot = 0; slot < (authored?.Slots.Count ?? legacyWeights.Length); slot++)
        {
            sum += authored?.Slots[slot].Weight ?? legacyWeights[slot];
            if (slotRoll >= sum) continue;
            slotIndex = slot;
            break;
        }
        int index = slotIndex!.Value;
        var chosen = authored?.Slots[index] ??
            new WorldEncounterSlot((SpeciesId)profile!.Slots[index].SpeciesId, profile.Slots[index].MinLevel, profile.Slots[index].MaxLevel, legacyWeights[index]);
        int range=chosen.MaxLevel-chosen.MinLevel+1;
        int offset = random.Next16() % range; // The source consumes a draw even for a one-level range.
        if (lead.Pokemon.AbilityId == SourceTruantRules.VitalSpirit && lead.Origin005?.IsEgg != true)
            offset = random.Next16() % 2 == 0 ? range - 1 : Math.Max(0, offset - 1);
        byte level = (byte)(chosen.MinLevel + offset);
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
        PartyPokemon wild;
        try{wild=SourceProgressionRules067.CreateOrdinaryWild(chosen.Species,level,ref random);}
        catch(Exception ex) when((surfing || authored is not null) && ex is NotSupportedException or KeyNotFoundException)
        {
            // A projected legal species/level is not proof of executable Battle
            // support. Keep the whole attempted draw prefix uncommitted.
            return Result(WildStepStatus.Unsupported,"Selected source encounter is not executable: "+ex.Message);
        }
        // SetWildMonHeldItem always consumes one draw, including SPECIES with no items.
        int itemRoll=random.Next16()%100;
        var items=Data.HeldItems.Concat(Water.HeldItems).FirstOrDefault(h=>h.Species==(ushort)chosen.Species);
        bool itemBoost=lead.Pokemon.AbilityId==SourceSpeciesAbilityRules110.CompoundEyes && lead.Origin005?.IsEgg!=true;
        ushort held=items is null || itemRoll<(itemBoost?20:45)?(ushort)0:itemRoll<(itemBoost?80:95)?items.Common:items.Rare;
        wild=wild with{HeldItem=held==0?null:(ItemId)held,OriginalTrainerId=_state.PlayerIdentity?.OriginalTrainerId};
        _random=random;_previousBehavior=behavior;_steps=0;
        return Result(WildStepStatus.Encountered,(authored is null ? "Source " : "Authored ") + map +
            (surfing ? " water encounter" : " land encounter"),wild);
    }
    internal Sfc32Random CurrentRandom=>_random;
    internal void Resume(Sfc32State state)=>_random.Restore(state);
    internal void RestartBattleImmunity102()=>_steps=0;
    public LandEncounterCheckpoint001 CaptureCheckpoint104()=>new(1,RandomState,_steps,_previousBehavior);
    internal void RestoreTransient(LandEncounterCheckpoint001 c){_steps=c.ImmunitySteps;_previousBehavior=c.PreviousBehavior;}
    public void ResetOnEntry()=>_steps=0;
}

using System.Text.Json;

namespace Emerald.World;

public enum WorldTravelMode002 : byte { Walking, Surfing, EnteringSurf }

/// <summary>Reviewed ordinary-water subset of the source collision predicates.
/// Special currents, waterfalls and underwater travel require their own phases.</summary>
public static class SourceSurfRules002
{
    private sealed record Profile(int Schema,ushort Move,string Badge,byte DefaultElevation,int StepTicks,int JumpTicks,
        int[] Surfable,int[] EncounterWater,int[] StartWater,int[] OrdinaryWater,Dictionary<string,string> SourceHashes);
    private static readonly Profile Data=Load();
    public static ushort Move=>Data.Move;
    public static string Badge=>Data.Badge;
    public static byte DefaultElevation=>Data.DefaultElevation;
    public static int StepTicks=>Data.StepTicks;
    public static int JumpTicks=>Data.JumpTicks;
    public static bool IsSurfable(int behavior)=>Array.IndexOf(Data.Surfable,behavior)>=0;
    public static bool IsOrdinaryWater(int behavior)=>Array.IndexOf(Data.OrdinaryWater,behavior)>=0;
    public static bool HasWaterEncounters(int behavior)=>Array.IndexOf(Data.EncounterWater,behavior)>=0;

    private static Profile Load()
    {
        using var stream=typeof(SourceSurfRules002).Assembly.GetManifestResourceStream("Emerald.World.Data.surf-rules-002.json")
            ??throw new InvalidDataException("Source Surf projection is missing.");
        var data=JsonSerializer.Deserialize<Profile>(stream)??throw new InvalidDataException("Source Surf projection is empty.");
        if(data.Schema!=1 || data.Move!=57 || data.Badge!="FLAG_BADGE05_GET" || data.DefaultElevation!=3 ||
            data.StepTicks!=8 || data.JumpTicks!=32 || data.Surfable.Length!=18 || data.EncounterWater.Length!=6 ||
            data.StartWater.Length!=9 || data.OrdinaryWater.Length!=5 || data.SourceHashes.Count<10 ||
            data.SourceHashes.Values.Any(h=>h.Length!=64 || !h.All(char.IsAsciiHexDigit)) ||
            !data.OrdinaryWater.All(data.StartWater.Contains) || !data.StartWater.All(data.Surfable.Contains) ||
            !data.EncounterWater.All(data.Surfable.Contains) ||
            new[]{data.Surfable,data.StartWater,data.EncounterWater,data.OrdinaryWater}
                .Any(rows=>rows.Any(v=>v<0 || v>255) || rows.Distinct().Count()!=rows.Length))
            throw new InvalidDataException("The Surf projection needs source review.");
        return data;
    }

    public static WorldMovementBlockReason Check(WorldCell source,WorldCell target,Facing direction,
        byte elevation,WorldTravelMode002 mode)
    {
        if(mode==WorldTravelMode002.Walking) return TerrainRules.Check(source,target,direction,elevation);
        if(mode is not (WorldTravelMode002.EnteringSurf or WorldTravelMode002.Surfing))
            return WorldMovementBlockReason.InvalidCommand;
        var shared=TerrainRules.Check(source,target,direction,elevation);
        if(shared is not (WorldMovementBlockReason.None or WorldMovementBlockReason.Elevation or WorldMovementBlockReason.UnsupportedMode))
            return shared;
        // Keep collision, directional and metadata checks in the shared path.
        // Water is traversable only after this mode-specific preflight.
        bool entering=mode==WorldTravelMode002.EnteringSurf;
        if(entering && (IsSurfable(source.Behavior) || elevation!=DefaultElevation ||
            !Data.StartWater.Contains(target.Behavior) || TerrainRules.ElevationsMeet(elevation,target.Elevation)))
            return WorldMovementBlockReason.UnsupportedMode;
        if(!entering && !IsOrdinaryWater(source.Behavior)) return WorldMovementBlockReason.UnsupportedMode;
        bool water=IsSurfable(target.Behavior);
        if(water && !IsOrdinaryWater(target.Behavior)) return WorldMovementBlockReason.UnsupportedMode;
        bool landing=!entering && !water;
        if(landing && (target.Elevation!=DefaultElevation || TerrainRules.ElevationsMeet(elevation,target.Elevation)))
            return WorldMovementBlockReason.Elevation;
        var checkedSource=entering?source:source with{Behavior=0};
        var checkedTarget=water?target with{Behavior=0}:target;
        // Only entry and dismount may cross the source elevation mismatch.
        byte travelElevation = entering || landing ? checkedTarget.Elevation : elevation;
        return TerrainRules.Check(checkedSource,checkedTarget,direction,travelElevation);
    }
}

public sealed partial class WorldState
{
    // overworld.c GetAdjustedInitialTransitionFlags restores Surf from the
    // source tile. No save flag or fabricated historical identity is required.
    public bool IsSurfing002=>EffectiveCell(CurrentMap,Position.X,Position.Y) is {} tile &&
        SourceSurfRules002.IsSurfable(tile.Behavior);
}

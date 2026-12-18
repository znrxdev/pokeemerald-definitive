using System.Globalization;

namespace Emerald.World;

public sealed partial class WorldState
{
    internal bool PlayerLandingEffectDisabled {get;set;}
    public void ResetTransientActorFlags()=>PlayerLandingEffectDisabled=false;

    public void ClearMapVisitFlags() =>
        _flags.RemoveWhere(flag => flag.StartsWith(NativeWorldAdapter.VisitFlagPrefix, StringComparison.Ordinal));

    /// <summary>The effective ClearTempFieldEventData boundary on a real map
    /// load/camera connection. Restoring a settled GameSave is a separate path.</summary>
    public void ClearTemporaryFieldEventData()
    {
        foreach(string flag in _flags.Where(flag=>IsSlot(flag,"FLAG_TEMP_",1,0x1F)).ToArray())_flags.Remove(flag);
        foreach(string variable in _vars.Keys.Where(variable=>IsSlot(variable,"VAR_TEMP_",0,0xF)).ToArray())_vars.Remove(variable);
        foreach(string flag in new[]{"FLAG_SYS_ENC_UP_ITEM","FLAG_SYS_ENC_DOWN_ITEM","FLAG_SYS_USE_STRENGTH",
            "FLAG_SYS_CTRL_OBJ_DELETE","FLAG_NURSE_UNION_ROOM_REMINDER","FLAG_TEMP_SKIP_GABBY_INTERVIEW",
            "FLAG_TEMP_REGICE_PUZZLE_STARTED","FLAG_TEMP_REGICE_PUZZLE_FAILED","FLAG_TEMP_HIDE_FOLLOWER",
            "FLAG_TEMP_HIDE_MIRAGE_ISLAND_BERRY_TREE"})_flags.Remove(flag);
    }

    private static bool IsSlot(string symbol,string prefix,int minimum,int maximum)
    {
        if(!symbol.StartsWith(prefix,StringComparison.Ordinal))return false;
        var suffix=symbol.AsSpan(prefix.Length);
        return int.TryParse(suffix,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out int slot)&&
            slot>=minimum&&slot<=maximum&&suffix.SequenceEqual(slot.ToString("X",CultureInfo.InvariantCulture));
    }
}

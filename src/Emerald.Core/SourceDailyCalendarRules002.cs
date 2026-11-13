using System.Collections.ObjectModel;
using System.Text.Json;

namespace Emerald.Core;

public static class SourceDailyCalendarRules002
{
    private sealed record Document(int Schema,int DailyFlagStart,int DailyFlagEnd,string[] DailyFlags,
        Dictionary<string,int> NumberOneThresholds,Dictionary<string,string> SourceHashes,bool DailySeedUsesVanilla,int ApricornTrees);
    private static readonly Document Data=Load();
    public static IReadOnlyList<string> DailyFlags {get;}=Array.AsReadOnly(Data.DailyFlags);
    public static IReadOnlyDictionary<string,int> NumberOneThresholds {get;}=
        new ReadOnlyDictionary<string,int>(Data.NumberOneThresholds);
    private static Document Load()
    {
        using var stream=typeof(SourceDailyCalendarRules002).Assembly.GetManifestResourceStream(
            "Emerald.Core.Data.daily-calendar-rules-002.json")??throw new InvalidDataException("Daily calendar source profile absent.");
        var data=JsonSerializer.Deserialize<Document>(stream);
        if(data is not {Schema:1,DailyFlagStart:0x920,DailyFlagEnd:0x95f,DailyFlags.Length:64,
            NumberOneThresholds.Count:7,SourceHashes.Count:12,DailySeedUsesVanilla:false,ApricornTrees:0} ||
            data.DailyFlags.Distinct(StringComparer.Ordinal).Count()!=64)
            throw new InvalidDataException("Unreviewed daily calendar profile.");
        return data;
    }
    public static uint AdvanceLocal(uint value,ushort days)
    {
        for(int i=0;i<days;i++)value=unchecked(1103515245u*value+12345u);
        return value;
    }
    public static byte AdvancePokerus(byte value,ushort days)
    {
        int left=value&15;
        if(left==0)return value;
        left=Math.Max(0,left-days);
        int strain=value>>4;
        if(left==0&&strain==0)strain=1;
        return (byte)((strain<<4)|left);
    }
}

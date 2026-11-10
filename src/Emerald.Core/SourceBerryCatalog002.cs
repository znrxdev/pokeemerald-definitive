using System.Collections.ObjectModel;
using System.Text.Json;

namespace Emerald.Core;

public sealed record SourceBerryDefinition002(byte Id,string Symbol,string Name,ushort ItemId,string ItemSymbol,
    byte MinimumYield,byte MaximumYield,int GrowthHours,int StageMinutes,string TreePicTable,string TreePaletteTable,int SourceLine);

/// <summary>Configured GEN3 growth/yield for all 67 ordinary Expansion berries.
/// The e-Reader slot is a distinct external payload, never inferred as standard
/// Enigma or replaced with an invented custom berry.</summary>
public static class SourceBerryCatalog002
{
    private sealed record Plot(string Symbol,int Id);
    private sealed record Profile(int Schema,int GrowthGeneration,int YieldGeneration,int PlotCount,
        SourceBerryDefinition002[] Berries,Plot[] Plots,int DynamicEnigmaId,Dictionary<string,string> SourceHashes);
    private static readonly Profile Data=Load();
    public static IReadOnlyList<SourceBerryDefinition002> Berries {get;}=Array.AsReadOnly(Data.Berries);
    public static IReadOnlyDictionary<string,int> Plots {get;}=new ReadOnlyDictionary<string,int>(Data.Plots.ToDictionary(p=>p.Symbol,p=>p.Id,StringComparer.Ordinal));
    public const int PlotCount=128;
    private static Profile Load()
    {
        using var stream=typeof(SourceBerryCatalog002).Assembly.GetManifestResourceStream("Emerald.Core.Data.berry-rules-002.json")
            ??throw new InvalidDataException("Missing source berry catalogue.");
        var p=JsonSerializer.Deserialize<Profile>(stream)??throw new InvalidDataException("Empty source berry catalogue.");
        if(p.Schema!=1 || p.GrowthGeneration!=3 || p.YieldGeneration!=3 || p.PlotCount!=PlotCount ||
            p.DynamicEnigmaId!=68 || p.Berries.Length!=67 || p.Plots.Length!=89 ||
            !p.Berries.Select(b=>(int)b.Id).SequenceEqual(Enumerable.Range(1,67)) ||
            p.Berries.Select(b=>b.ItemId).Distinct().Count()!=67 || p.Berries.Any(b=>
                b.Symbol.Length<10 || b.ItemId is <514 or >580 || b.MinimumYield<1 || b.MaximumYield<b.MinimumYield ||
                b.MaximumYield>31 || b.GrowthHours<1 || b.StageMinutes!=b.GrowthHours*60/4 || b.StageMinutes*4>=16384) ||
            p.Plots.Any(t=>t.Id is <0 or >=PlotCount) || p.Plots.Select(t=>t.Id).Distinct().Count()!=p.Plots.Length ||
            p.SourceHashes.Count<7 || p.SourceHashes.Values.Any(h=>h.Length!=64))
            throw new InvalidDataException("Unreviewed source berry data/configuration.");
        return p;
    }
    public static SourceBerryDefinition002 Get(byte id)=>id is >=1 and <=67?Data.Berries[id-1]:
        throw new NotSupportedException(id==68?"The e-Reader berry needs a verified external payload contract.":"Unrepresented source berry identity.");
    public static SourceBerryDefinition002? ForItem(ItemId item)=>Data.Berries.FirstOrDefault(b=>b.ItemId==(ushort)item);
}

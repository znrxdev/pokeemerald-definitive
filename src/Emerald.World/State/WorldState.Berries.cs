using Emerald.Core;

namespace Emerald.World;

public sealed partial class WorldState
{
    // The source save owns 128 indexed plots, including unnamed slots. DTOs and
    // compatibility projections are snapshots, never a second mutable owner.
    private BerryTreeState[] _berryPlots = Enumerable.Repeat(BerryTreeState.Empty, BerryCatalog.PlotCount).ToArray();
    public IReadOnlyList<BerryTreeState> BerryPlots => Array.AsReadOnly(_berryPlots.ToArray());
    public BerryTreeState BerryPlot(int id) => _berryPlots[PlotIndex(id)];
    private static int PlotIndex(int id) => id is >=0 and <BerryCatalog.PlotCount ? id :
        throw new ArgumentOutOfRangeException(nameof(id));
    public void SetBerryPlot(int id, BerryTreeState tree)
    {
        PlotIndex(id); BerryGrowthRules.Validate(tree); _berryPlots[id] = tree;
    }
    public void RestoreBerryPlots(IReadOnlyList<BerryTreeState> trees)
    {
        ArgumentNullException.ThrowIfNull(trees);
        if(trees.Count != BerryCatalog.PlotCount) throw new InvalidDataException("The source save requires 128 berry plots.");
        var copy=trees.ToArray(); foreach(var tree in copy) BerryGrowthRules.Validate(tree);
        _berryPlots=copy;
    }
    private static BerryTreeState InitialTreeState(InitialBerryTree row)
    {
        if(row is null || row.TreeId is null || !BerryCatalog.Plots.ContainsKey(row.TreeId))
            throw new InvalidDataException("Unknown legacy berry plot.");
        var berry=BerryCatalog.Berries.SingleOrDefault(b=>b.Symbol==row.BerryId)
            ?? throw new InvalidDataException("Unknown legacy berry identity.");
        if(row.Stage!=5 || row.Yield is <1 or >31 || row.MinutesUntilNextStage is <1 or >16383 || row.Moisture!=100 || !row.StopGrowth)
            throw new InvalidDataException("Unreviewed initial berry state.");
        var result=new BerryTreeState(berry.Id,BerryStage.Ripe,(ushort)row.MinutesUntilNextStage,
            (byte)row.Yield,0,0,true,100,0);
        BerryGrowthRules.Validate(result); return result;
    }
    public static BerryTreeState[] IndexInitialBerryTrees(InitialBerryTree[] rows)
    {
        if (rows is null || rows.Length > BerryCatalog.PlotCount)
            throw new InvalidDataException("Invalid collection of initial berry trees.");

        var plots = Enumerable.Repeat(BerryTreeState.Empty, BerryCatalog.PlotCount).ToArray();
        foreach (var row in rows)
        {
            var tree = InitialTreeState(row);
            int index = BerryCatalog.Plots[row.TreeId];
            if (plots[index] != BerryTreeState.Empty)
                throw new InvalidDataException("Duplicate initial berry plot.");
            plots[index] = tree;
        }
        return plots;
    }

    public IReadOnlyList<InitialBerryTree> InitialBerryTrees
    {
        get
        {
            var names=BerryCatalog.Plots.ToDictionary(p=>p.Value,p=>p.Key);
            var rows=new List<InitialBerryTree>();
            for(int i=0;i<_berryPlots.Length;i++)
            {
                var tree=_berryPlots[i];
                if(tree==BerryTreeState.Empty) continue;
                if(tree.Stage!=BerryStage.Ripe || !tree.StopGrowth || tree.Watered!=0 || tree.RegrowthCount!=0 || tree.MoistureClock!=0 || !names.TryGetValue(i,out var symbol))
                    throw new InvalidOperationException("Growing berry plots require indexed scene storage.");
                rows.Add(new(symbol,BerryCatalog.Get(tree.Berry).Symbol,5,tree.Yield,tree.MinutesUntilNextStage,tree.Moisture,true));
            }
            return rows.OrderBy(r=>r.TreeId,StringComparer.Ordinal).ToArray();
        }
    }
    public void InitializeBerryTree(string tree,string berry,int yield,int minutes)
    {
        var row=new InitialBerryTree(tree,berry,5,yield,minutes,100,true);
        var value=InitialTreeState(row); SetBerryPlot(BerryCatalog.Plots[tree],value);
    }
}

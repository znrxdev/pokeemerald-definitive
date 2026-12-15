using Emerald.Core;

namespace Emerald.World;

public sealed record WorldScenePersistentStateV2(bool FreshCampaign, MapPosition? DynamicWarp, string? Respawn,
    Dictionary<string,string> SourceGraphics, BerryTreeState[] BerryPlots, int? InitialBerryTimeOfDay, string? SavedMusic,
    SourceMetatileChange[] SourceMetatiles);

public sealed partial class WorldState
{
    // The source save owns 128 indexed plots, including unnamed slots. DTOs and
    // compatibility projections are snapshots, never a second mutable owner.
    private BerryTreeState[] _berryPlots002 = Enumerable.Repeat(BerryTreeState.Empty, BerryCatalog.PlotCount).ToArray();
    public IReadOnlyList<BerryTreeState> BerryPlots002 => Array.AsReadOnly(_berryPlots002.ToArray());
    public BerryTreeState BerryPlot002(int id) => _berryPlots002[PlotIndex002(id)];
    private static int PlotIndex002(int id) => id is >=0 and <BerryCatalog.PlotCount ? id :
        throw new ArgumentOutOfRangeException(nameof(id));
    public void SetBerryPlot002(int id, BerryTreeState tree)
    {
        PlotIndex002(id); BerryGrowthRules.Validate(tree); _berryPlots002[id] = tree;
    }
    public void RestoreBerryPlots002(IReadOnlyList<BerryTreeState> trees)
    {
        ArgumentNullException.ThrowIfNull(trees);
        if(trees.Count != BerryCatalog.PlotCount) throw new InvalidDataException("The source save requires 128 berry plots.");
        var copy=trees.ToArray(); foreach(var tree in copy) BerryGrowthRules.Validate(tree);
        _berryPlots002=copy;
    }
    private static BerryTreeState LegacyBerryState002(InitialBerryTree row)
    {
        if(row is null || !BerryCatalog.Plots.ContainsKey(row.TreeId))
            throw new InvalidDataException("Unknown legacy berry plot.");
        var berry=BerryCatalog.Berries.SingleOrDefault(b=>b.Symbol==row.BerryId)
            ?? throw new InvalidDataException("Unknown legacy berry identity.");
        if(row.Stage!=5 || row.Yield is <1 or >31 || row.MinutesUntilNextStage is <1 or >16383 || row.Moisture!=100 || !row.StopGrowth)
            throw new InvalidDataException("Unreviewed initial berry state.");
        var result=new BerryTreeState(berry.Id,BerryStage.Ripe,(ushort)row.MinutesUntilNextStage,
            (byte)row.Yield,0,0,true,100,0);
        BerryGrowthRules.Validate(result); return result;
    }
    private static void ValidateLegacyBerryTree002(InitialBerryTree row) => _=LegacyBerryState002(row);
    private void RestoreLegacyBerryTrees002(IEnumerable<InitialBerryTree> rows)
    {
        var next=Enumerable.Repeat(BerryTreeState.Empty, BerryCatalog.PlotCount).ToArray();
        foreach(var row in rows) next[BerryCatalog.Plots[row.TreeId]]=LegacyBerryState002(row);
        RestoreBerryPlots002(next);
    }
    public IReadOnlyList<InitialBerryTree> InitialBerryTrees
    {
        get
        {
            var names=BerryCatalog.Plots.ToDictionary(p=>p.Value,p=>p.Key);
            var rows=new List<InitialBerryTree>();
            for(int i=0;i<_berryPlots002.Length;i++)
            {
                var tree=_berryPlots002[i];
                if(tree==BerryTreeState.Empty) continue;
                if(tree.Stage!=BerryStage.Ripe || !tree.StopGrowth || tree.Watered!=0 || tree.RegrowthCount!=0 || tree.MoistureClock!=0 || !names.TryGetValue(i,out var symbol))
                    throw new InvalidOperationException("Growing berry plots require the explicit V6 campaign contract.");
                rows.Add(new(symbol,BerryCatalog.Get(tree.Berry).Symbol,5,tree.Yield,tree.MinutesUntilNextStage,tree.Moisture,true));
            }
            return rows.OrderBy(r=>r.TreeId,StringComparer.Ordinal).ToArray();
        }
    }
    public void InitializeBerryTree(string tree,string berry,int yield,int minutes)
    {
        var row=new InitialBerryTree(tree,berry,5,yield,minutes,100,true);
        var value=LegacyBerryState002(row); SetBerryPlot002(BerryCatalog.Plots[tree],value);
    }
    public WorldScenePersistentStateV2 CaptureSceneStateV2() => new(IsFreshNewGame,DynamicWarp,Respawn,
        _sourceGraphics.OrderBy(p=>p.Key,StringComparer.Ordinal).ToDictionary(),_berryPlots002.ToArray(),BerryTimeOriginMinutes,SavedMusic,
        _sourceMetatiles.Values.OrderBy(p=>p.Position.Map,StringComparer.Ordinal).ThenBy(p=>p.Position.Y).ThenBy(p=>p.Position.X).ToArray());
    public void ValidateSceneStateV2(WorldScenePersistentStateV2 state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateSceneState(new(state.FreshCampaign,state.DynamicWarp,state.Respawn,state.SourceGraphics,[],state.InitialBerryTimeOfDay,state.SavedMusic,state.SourceMetatiles));
        if(state.BerryPlots is not {Length:BerryCatalog.PlotCount}) throw new InvalidDataException("Missing indexed berry plots.");
        foreach(var tree in state.BerryPlots) BerryGrowthRules.Validate(tree);
    }
    public void RestoreSceneStateV2(WorldScenePersistentStateV2 state)
    {
        ValidateSceneStateV2(state);
        RestoreSceneState(new(state.FreshCampaign,state.DynamicWarp,state.Respawn,state.SourceGraphics,[],state.InitialBerryTimeOfDay,state.SavedMusic,state.SourceMetatiles));
        RestoreBerryPlots002(state.BerryPlots);
    }
}

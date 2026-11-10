using Emerald.Core;

namespace Emerald.World;

public sealed record WorldScenePersistentStateV2(bool FreshCampaign, MapPosition? DynamicWarp, string? Respawn,
    Dictionary<string,string> SourceGraphics, BerryTreeState002[] BerryPlots, int? InitialBerryTimeOfDay, string? SavedMusic,
    SourceMetatileChange[] SourceMetatiles);

public sealed partial class WorldState
{
    // The source save owns 128 indexed plots, including unnamed slots. DTOs and
    // compatibility projections are snapshots, never a second mutable owner.
    private BerryTreeState002[] _berryPlots002 = Enumerable.Repeat(BerryTreeState002.Empty, SourceBerryCatalog002.PlotCount).ToArray();
    public IReadOnlyList<BerryTreeState002> BerryPlots002 => Array.AsReadOnly(_berryPlots002.ToArray());
    public BerryTreeState002 BerryPlot002(int id) => _berryPlots002[PlotIndex002(id)];
    private static int PlotIndex002(int id) => id is >=0 and <SourceBerryCatalog002.PlotCount ? id :
        throw new ArgumentOutOfRangeException(nameof(id));
    public void SetBerryPlot002(int id, BerryTreeState002 tree)
    {
        PlotIndex002(id); BerryGrowthRules002.Validate(tree); _berryPlots002[id] = tree;
    }
    public void RestoreBerryPlots002(IReadOnlyList<BerryTreeState002> trees)
    {
        ArgumentNullException.ThrowIfNull(trees);
        if(trees.Count != SourceBerryCatalog002.PlotCount) throw new InvalidDataException("The source save requires 128 berry plots.");
        var copy=trees.ToArray(); foreach(var tree in copy) BerryGrowthRules002.Validate(tree);
        _berryPlots002=copy;
    }
    private static BerryTreeState002 LegacyBerryState002(InitialBerryTree row)
    {
        if(row is null || !SourceBerryCatalog002.Plots.ContainsKey(row.TreeId))
            throw new InvalidDataException("Unknown legacy berry plot.");
        var berry=SourceBerryCatalog002.Berries.SingleOrDefault(b=>b.Symbol==row.BerryId)
            ?? throw new InvalidDataException("Unknown legacy berry identity.");
        if(row.Stage!=5 || row.Yield is <1 or >31 || row.MinutesUntilNextStage is <1 or >16383 || row.Moisture!=100 || !row.StopGrowth)
            throw new InvalidDataException("Unreviewed initial berry state.");
        var result=new BerryTreeState002(berry.Id,BerryStage002.Ripe,(ushort)row.MinutesUntilNextStage,
            (byte)row.Yield,0,0,true,100,0);
        BerryGrowthRules002.Validate(result); return result;
    }
    private static void ValidateLegacyBerryTree002(InitialBerryTree row) => _=LegacyBerryState002(row);
    private void RestoreLegacyBerryTrees002(IEnumerable<InitialBerryTree> rows)
    {
        var next=Enumerable.Repeat(BerryTreeState002.Empty, SourceBerryCatalog002.PlotCount).ToArray();
        foreach(var row in rows) next[SourceBerryCatalog002.Plots[row.TreeId]]=LegacyBerryState002(row);
        RestoreBerryPlots002(next);
    }
    public IReadOnlyList<InitialBerryTree> InitialBerryTrees
    {
        get
        {
            var names=SourceBerryCatalog002.Plots.ToDictionary(p=>p.Value,p=>p.Key);
            var rows=new List<InitialBerryTree>();
            for(int i=0;i<_berryPlots002.Length;i++)
            {
                var tree=_berryPlots002[i];
                if(tree==BerryTreeState002.Empty) continue;
                if(tree.Stage!=BerryStage002.Ripe || !tree.StopGrowth || tree.Watered!=0 || tree.RegrowthCount!=0 || tree.MoistureClock!=0 || !names.TryGetValue(i,out var symbol))
                    throw new InvalidOperationException("Growing berry plots require the explicit V6 campaign contract.");
                rows.Add(new(symbol,SourceBerryCatalog002.Get(tree.Berry).Symbol,5,tree.Yield,tree.MinutesUntilNextStage,tree.Moisture,true));
            }
            return rows.OrderBy(r=>r.TreeId,StringComparer.Ordinal).ToArray();
        }
    }
    public void InitializeBerryTree(string tree,string berry,int yield,int minutes)
    {
        var row=new InitialBerryTree(tree,berry,5,yield,minutes,100,true);
        var value=LegacyBerryState002(row); SetBerryPlot002(SourceBerryCatalog002.Plots[tree],value);
    }
    public WorldScenePersistentStateV2 CaptureSceneStateV2() => new(IsFreshNewGame,DynamicWarp,Respawn,
        _sourceGraphics.OrderBy(p=>p.Key,StringComparer.Ordinal).ToDictionary(),_berryPlots002.ToArray(),BerryTimeOriginMinutes,SavedMusic,
        _sourceMetatiles.Values.OrderBy(p=>p.Position.Map,StringComparer.Ordinal).ThenBy(p=>p.Position.Y).ThenBy(p=>p.Position.X).ToArray());
    public void ValidateSceneStateV2(WorldScenePersistentStateV2 state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateSceneState(new(state.FreshCampaign,state.DynamicWarp,state.Respawn,state.SourceGraphics,[],state.InitialBerryTimeOfDay,state.SavedMusic,state.SourceMetatiles));
        if(state.BerryPlots is not {Length:SourceBerryCatalog002.PlotCount}) throw new InvalidDataException("Missing indexed berry plots.");
        foreach(var tree in state.BerryPlots) BerryGrowthRules002.Validate(tree);
    }
    public void RestoreSceneStateV2(WorldScenePersistentStateV2 state)
    {
        ValidateSceneStateV2(state);
        RestoreSceneState(new(state.FreshCampaign,state.DynamicWarp,state.Respawn,state.SourceGraphics,[],state.InitialBerryTimeOfDay,state.SavedMusic,state.SourceMetatiles));
        RestoreBerryPlots002(state.BerryPlots);
    }
}

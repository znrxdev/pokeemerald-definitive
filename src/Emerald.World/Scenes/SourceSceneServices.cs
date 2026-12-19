using System.Text.Json;
using System.Text.RegularExpressions;
namespace Emerald.World;
public sealed record SourceMetatileChange(MapPosition Position,int MetatileId,bool Collision);

public static class SourceTextVariables
{
    private static readonly Regex Tokens=new(@"\{([^{}]+)\}",RegexOptions.CultureInvariant);
    public static void Validate(string text)
    {
        foreach(Match m in Tokens.Matches(text))
            if(!SourceTextGlyphs.Aliases.ContainsKey(m.Groups[1].Value)&&m.Groups[1].Value is not ("PLAYER" or "KUN" or "RIVAL" or "REGION" or "STR_VAR_1" or "STR_VAR_2" or "STR_VAR_3"))throw new NotSupportedException("Unsupported text variable: "+m.Value);
        if(Tokens.Replace(text,"").IndexOfAny(['{','}'])>=0)throw new NotSupportedException("Malformed text variable.");
    }
    public static string Expand(string text,IReadOnlyDictionary<string,string> values)
    {
        Validate(text);
        // One pass: names are data, never recursively interpreted as source controls.
        return Tokens.Replace(text,m=>SourceTextGlyphs.Aliases.TryGetValue(m.Groups[1].Value,out var glyph)?glyph:
            values.TryGetValue(m.Groups[1].Value,out var value)?value:throw new NotSupportedException("Unbound text variable: "+m.Value));
    }
}

public sealed record SourceDoorDefinition(string Id,string Tileset,int MetatileId,string Size,int[] PaletteIds,string Texture,string TextureSha256,string Sound="SE_DOOR");
public sealed record SourceDoorCatalog(int Schema,SourceDoorDefinition[] Definitions,int EffectiveTicks,int[] DrawTicks);
public sealed record DoorPose(string ExecutionId,string Map,int X,int Y,SourceDoorDefinition Definition,bool Opening,int Elapsed,int FrameOffset,bool Active);
/// <summary>One source door task, four frames, counter 0..4; presentation replaces metatile layers.</summary>
public sealed class SourceDoorService
{
    private readonly WorldState _world;
    private readonly SourceDoorCatalog _catalog;
    private readonly Dictionary<MapPosition,DoorPose> _poses=[];
    private DoorPose? _active;
    private long _tick=-1;
    public IReadOnlyList<DoorPose> Poses=>_poses.Values.ToArray();
    public bool IsActive=>_active is not null;
    public bool OwnedBy(string execution)=>_active?.ExecutionId==execution;
    public SourceDoorService(WorldState world,SourceDoorCatalog catalog)
    {
        if(catalog.Schema!=1||catalog.EffectiveTicks!=20||!catalog.DrawTicks.SequenceEqual([1,6,11,16])||catalog.Definitions.Any(d=>d.Size!="1x2"||d.PaletteIds.Length!=8||d.TextureSha256.Length!=64))throw new InvalidDataException("Unreviewed door source contract.");
        _world=world;_catalog=catalog;
    }
    public void Start(string execution,int x,int y,bool opening, bool authored = false)
    {
        if(_active is not null)throw new InvalidOperationException("Another door animation is active.");
        var map=_world.Maps.Find(_world.CurrentMap)!;
        var cell=map.Cell(x,y)??throw new InvalidOperationException("Door coordinates invalid.");
        var definition=_catalog.Definitions.SingleOrDefault(d=>d.MetatileId==cell.MetatileId&&map.OriginalLayoutJson.Contains(d.Tileset,StringComparison.Ordinal))??throw new NotSupportedException("Unimported door metatile/tileset.");
        if (authored && (WorldWarpResolver.Find(map, x, y, cell.Elevation) < 0 ||
            !opening && (!_world.IsPlayerHidden && _world.Position.X == x && _world.Position.Y == y ||
                _world.IsDynamicObjectBlocked(map.Id, checked((ushort)x), checked((ushort)y)))))
            throw new InvalidOperationException("The doorway is unregistered or occupied.");
        if(y<1||cell.Behavior!=0x69)throw new NotSupportedException("Unreviewed door geometry/behavior.");
        var key=new MapPosition(map.Id,checked((ushort)x),checked((ushort)y));
        if(_poses.TryGetValue(key,out var prior)&&prior.ExecutionId!=execution)throw new InvalidOperationException("Door belongs to another execution.");
        _active=new(execution,map.Id,x,y,definition,opening,0,opening?-1:512,true);
        _poses[key]=_active;
    }
    public void AdvanceClock(string execution,long tick)
    {
        if(tick<_tick)throw new InvalidOperationException("Door clock rewind.");
        if(tick==_tick)return;_tick=tick;
        if(_active is not {} pose)return;
        if(pose.ExecutionId!=execution||pose.Map!=_world.CurrentMap)throw new InvalidOperationException("Door execution/map invalidated.");
        int elapsed=pose.Elapsed+1,index=(elapsed-1)/5;
        int offset=(pose.Opening?new[]{-1,0,256,512}:new[]{512,256,0,-1})[index];
        pose=pose with{Elapsed=elapsed,FrameOffset=offset,Active=elapsed<20};
        _poses[new(pose.Map,(ushort)pose.X,(ushort)pose.Y)]=pose;_active=pose.Active?pose:null;
    }
    public bool AllowsPassage(MapPosition position)=>_poses.TryGetValue(position,out var p)&&!p.Active&&p.Opening&&p.FrameOffset==512;
    internal bool AllowsPassage(MapPosition position, string execution) =>
        AllowsPassage(position) && _poses[position].ExecutionId == execution;

    public void ClearExecution(string execution)
    {
        foreach(var key in _poses.Where(p=>p.Value.ExecutionId==execution).Select(p=>p.Key).ToArray())_poses.Remove(key);
        if(_active?.ExecutionId==execution)_active=null;
    }
}

public sealed record SourceSoundRequest(long Sequence,string ExecutionId,string Identity,string Status,string Kind="SE");
public readonly record struct SourceSoundPlayback(bool EffectsBusy, bool CryBusy);

/// <summary>Requests source sounds and polls the attached playback for explicit script waits.</summary>
public sealed class SourceSoundService
{
    private readonly List<SourceSoundRequest> _requests=[];
    public IReadOnlyList<SourceSoundRequest> Requests=>_requests.AsReadOnly();
    public Func<SourceSoundPlayback>? ReadPlayback { private get; set; }
    public SourceSoundRequest? CryRequest { get; private set; }

    public SourceSoundPlayback Playback() => ReadPlayback?.Invoke() ??
        throw new NotSupportedException("Source sound waits require a playback observer.");

    // Only normal cries with a verified mono PCM in the integrated cry catalogue.
    public static int? NormalCryNumber(string identity) => identity switch
    {
        "CRY_PIKACHU" => 25,
        "CRY_ZIGZAGOON" => 263,
        "CRY_WINGULL" => 278,
        "CRY_SKITTY" => 300,
        _ => null
    };

    private static string CryIdentity(string species) => "CRY_" + species["SPECIES_".Length..];

    public static bool SupportsCry(string species, string mode) =>
        mode == "CRY_MODE_NORMAL" && species.StartsWith("SPECIES_", StringComparison.Ordinal) &&
        (species == "SPECIES_VIGOROTH" || NormalCryNumber(CryIdentity(species)) is not null);

    public void PlayCry(string execution, string species, string mode)
    {
        if (!SupportsCry(species, mode)) throw new NotSupportedException("Unprojected source cry or mode.");
        _ = Playback();
        CryRequest = new(_requests.Count + 1, execution, CryIdentity(species), "REQUESTED; presentation resolves playback", "CRY");
        _requests.Add(CryRequest);
    }

    public void CancelCry(string execution)
    {
        if (CryRequest?.ExecutionId == execution) CryRequest = null;
    }
    public void Play(string execution,string identity)
    {
        if(!identity.StartsWith("SE_",StringComparison.Ordinal))throw new NotSupportedException("Unresolved source sound identity.");
        _requests.Add(new(_requests.Count+1,execution,identity,"REQUESTED; presentation resolves playback"));
    }
    public void Music(string execution,string identity,string kind)
    {
        if(!identity.StartsWith("MUS_",StringComparison.Ordinal))throw new NotSupportedException("Unresolved source music identity.");
        _requests.Add(new(_requests.Count+1,execution,identity,"REQUESTED; presentation resolves playback/fade",kind));
    }
}

public interface IEventWarpService
{
    void CommitConnectedScriptStep(string execution,MapPosition destinationInSourceFrame)
        =>throw new NotSupportedException("Connected source movement requires Application map ownership.");
    void Request(string execution,string destination,ushort x,ushort y,bool silent);
    void RequestTransfer(string execution, string destination, ushort x, ushort y, Facing facing) =>
        throw new NotSupportedException("Authored transfer requires Application map ownership.");
    bool Complete(string execution);
    void Cancel(string execution);
}
public interface ISourceSpecialService
{
    bool Execute(string execution,string special);
    bool Execute(string execution,string special,string argument) => Execute(execution,special);
    int? TakeCompletedResult(string execution,string special) => null;
    int Query(string execution, string special) => throw new NotSupportedException("Unavailable source query: " + special);
    string? ResolveObjectResult(string special, int result) => null;
    void Cancel(string execution);
}

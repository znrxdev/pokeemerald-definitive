using Emerald.World;

namespace Emerald.Application;

public sealed record FieldRegionMapSnapshot(string ExecutionId,string Phase,PlayerAvatar Avatar,
    int CursorX,int CursorY,int PlayerX,int PlayerY,int CursorFrame,string SectionName,
    int BackgroundFade,int SpriteFade)
{
    public bool ShowPlayer { get; init; } = true;
}

/// <summary>Read-only field map modal. Cursor positions are in logical pixels.
/// It borrows the world location and source names without changing campaign state.</summary>
internal sealed class FieldRegionMapSession
{
    private sealed record SourceData(int Schema,string[][] Grid,Dictionary<string,string> Names,
        Dictionary<string,int[]> Starts,Dictionary<string,string> Sources);

    private static readonly SourceData Data=Load();
    internal static string? NameOf(string section) => Data.Names.GetValueOrDefault(section);
    private readonly PlayerAvatar _avatar;
    private readonly int _playerX,_playerY;
    private readonly bool _frontierVisible,_islandVisible,_showPlayer;
    private readonly HashSet<Facing> _held=[];
    private SourcePaletteFade? _fade=new(16,0);
    private string _phase="Entering";
    private int _column,_row,_x,_y,_dx,_dy,_remaining,_ticks;
    private bool _movementPending;

    public string ExecutionId {get;}
    public bool Complete=>_phase=="Complete";
    public FieldRegionMapSnapshot Snapshot=>new(ExecutionId,_movementPending?"Moving":_phase,_avatar,
        _x,_y,_playerX,_playerY,(_ticks/20)%2,SectionName(),_fade?.Background??0,_fade?.Sprites??0) { ShowPlayer = _showPlayer };

    public FieldRegionMapSession(string owner,string? section,PlayerAvatar avatar,bool frontierVisible,bool islandVisible,bool allowUnknownOrigin=false)
    {
        int[]? start = section is null ? null : Data.Starts.GetValueOrDefault(section);
        if (start is null && allowUnknownOrigin && section is not null)
        {
            for (int row = 0; row < Data.Grid.Length && start is null; row++)
            {
                int column = Array.IndexOf(Data.Grid[row], section);
                if (column >= 0) start = [column + 1, row + 2];
            }
        }
        if(string.IsNullOrWhiteSpace(owner)||!Enum.IsDefined(avatar)||(start is null && !allowUnknownOrigin))
            throw new NotSupportedException("Unreviewed Hoenn wall map origin.");
        ExecutionId=owner;_avatar=avatar;_frontierVisible=frontierVisible;_islandVisible=islandVisible;
        _showPlayer = start is not null;
        start ??= Data.Starts["MAPSEC_LITTLEROOT_TOWN"];
        _column=start[0];_row=start[1];
        _playerX=_x=8*_column+4;_playerY=_y=8*_row+4;
    }

    public void SetHeld(Facing direction,bool held)
    {
        if(!Enum.IsDefined(direction))throw new ArgumentOutOfRangeException(nameof(direction));
        if(held)_held.Add(direction);else _held.Remove(direction);
    }

    public bool Close()
    {
        if(_phase!="Ready"||_movementPending)return false;
        _phase="Leaving";_fade=new(0,16);_held.Clear();return true;
    }

    public void Tick()
    {
        if(Complete)return;
        _ticks++;
        if(_fade is {} fade)
        {
            fade.Tick();
            if(!fade.Active)
            {
                if(_phase=="Entering"){_phase="Ready";_fade=null;}
                else _phase="Complete";
            }
            return;
        }
        if(_movementPending&&_remaining==0)
        {
            _column+=_dx;_row+=_dy;_movementPending=false;
            return;
        }
        if(!_movementPending)
        {
            _dx=_held.Contains(Facing.Right)&&_column<28?1:_held.Contains(Facing.Left)&&_column>1?-1:0;
            _dy=_held.Contains(Facing.Down)&&_row<16?1:_held.Contains(Facing.Up)&&_row>2?-1:0;
            if(_dx==0&&_dy==0)return;
            _movementPending=true;_remaining=4;
        }
        _x+=2*_dx;_y+=2*_dy;_remaining--;
    }

    private string SectionName()
    {
        string key=Data.Grid[_row-2][_column-1];
        if(key=="MAPSEC_BATTLE_FRONTIER"&&!_frontierVisible||key=="MAPSEC_SOUTHERN_ISLAND"&&!_islandVisible)return "";
        return Data.Names.GetValueOrDefault(key,"");
    }

    private static SourceData Load()
    {
        var data = ApplicationData.Read<SourceData>("region-map-opening.json");
        if(data.Schema!=1||data.Grid.Length!=15||data.Grid.Any(row=>row.Length!=28)||data.Sources.Count!=14||
            data.Sources.Values.Any(hash=>hash.Length!=64)||data.Starts.Count==0||
            data.Grid.SelectMany(row=>row).Any(key=>key!="MAPSEC_NONE"&&!data.Names.ContainsKey(key))||
            data.Starts.Any(pair=>pair.Value.Length!=2||pair.Value[0] is <1 or >28||pair.Value[1] is <2 or >16||
                data.Grid[pair.Value[1]-2][pair.Value[0]-1]!=pair.Key))
            throw new InvalidDataException("Unreviewed Hoenn map projection.");
        return data;
    }
}

namespace Emerald.MapImport;

/// <summary>Estado visual neutral: un avance por tick lógico, sin acceso a World ni RNG.</summary>
public sealed class MapAnimationState
{
    private readonly ImportedMap _map;
    private readonly AnimationTrack[] _tracks;
    private readonly byte[] _initial;
    private readonly int _width;
    public int Counter { get; private set; }
    public long Ticks { get; private set; }
    public byte[] AtlasRgba { get; }
    public MapAnimationState(ImportedMap map, int width, byte[] initial)
    {
        _map = map; _width = width; _tracks = map.Animations.Where(t => t.Program is not null).ToArray();
        Validate(map.Animations);
        if(map.Tilesets.Any(t=>t.Callback=="InitTilesetAnim_Rustboro")&&_tracks.Count(t=>t.Callback=="TilesetAnim_Rustboro")!=2)
            throw new InvalidDataException("Rustboro runtime program is incomplete.");
        int height = Math.Max(1, (map.Atlas.Length + 31) / 32) * 8;
        if (width != 256 || initial.Length != width * height * 4)throw new InvalidDataException("Animation atlas dimensions mismatch.");
        _initial = initial.ToArray(); AtlasRgba = initial.ToArray();
    }
    public static void Validate(IEnumerable<AnimationTrack> tracks)
    {
        var active = tracks.Where(t => t.Program is not null).ToArray();
        foreach (var track in active)
        {
            var program = track.Program!;
            if (program.CounterMax != 256 || track.TileCount < 1 || program.IndexedFrames.Length != track.Frames.Length || track.Frames.Length == 0 ||
                program.IndexedFrames.Any(f => f.Length != track.TileCount * 64 || f.Any(p => p > 15)) || program.Uploads.Length == 0 ||
                program.Uploads.Select(u => u.Tick).Distinct().Count() != program.Uploads.Length ||
                program.Uploads.Any(u => u.Tick < 0 || u.Tick >= program.CounterMax || u.Frame < 0 || u.Frame >= track.Frames.Length ||
                    u.DestinationTile < 0 || u.DestinationTile + track.TileCount > 1024))
                throw new InvalidDataException("Invalid source animation frames, schedule or destination.");
            if (track.Callback == "TilesetAnim_Rustboro" && (track.TileCount != 4 || program.Uploads.Any(u => u.DestinationTile < 512 || u.DestinationTile % 4 != 0)))
                throw new InvalidDataException("Rustboro transfers must stay in aligned secondary tile slots.");
            if (track.Callback == "TilesetAnim_Rustboro")
            {
                bool water = track.Name == "QueueAnimTiles_Rustboro_WindyWater";
                if ((!water && track.Name != "QueueAnimTiles_Rustboro_Fountain") || track.Frames.Length != (water ? 8 : 2) ||
                    program.Uploads.Length != (water ? 256 : 32) || program.Uploads.Any(u => water
                        ? u.DestinationTile != 640 + u.Tick % 8 * 4 || u.Frame != ((u.Tick / 8 - u.Tick % 8) & 7)
                        : u.Tick % 8 != 0 || u.DestinationTile != 960 || u.Frame != u.Tick / 8 % 2))
                    throw new InvalidDataException("Incomplete or inconsistent Rustboro source schedule.");
            }
            if (track.Callback == "TilesetAnim_Building" &&
                (track.Name != "QueueAnimTiles_Building_TVTurnedOn" || track.TileCount != 4 ||
                 program.Uploads.Length != 32 || program.Uploads.Any(upload => upload.DestinationTile != 496 ||
                     upload.Tick % 8 != 0 || upload.Frame != upload.Tick / 8 % track.Frames.Length)))
                throw new InvalidDataException("Building TV does not match the source upload program.");
            if (track.Callback is not ("TilesetAnim_General" or "TilesetAnim_Rustboro" or "TilesetAnim_Building"))
                throw new InvalidDataException("Unsupported executable animation callback.");
        }
        for (int tick = 0; tick < 256; tick++)
            if (active.Sum(t => t.Program!.Uploads.Count(u => u.Tick == tick)) > 20)throw new InvalidDataException("Source animation queue capacity exceeded.");
    }
    public void Reset()
    {
        Counter = 0; Ticks = 0; _initial.CopyTo(AtlasRgba, 0);
    }
    public AnimationUpload[] Advance()
    {
        Counter = (Counter + 1) % 256; Ticks++;
        var uploads = new List<AnimationUpload>();
        foreach (var track in _tracks)
        foreach (var upload in track.Program!.Uploads.Where(u => u.Tick == Counter))
        {
            uploads.Add(upload);
            var frame = track.Program.IndexedFrames[upload.Frame];
            foreach (var entry in _map.Atlas.Where(a => a.TileId >= upload.DestinationTile && a.TileId < upload.DestinationTile + track.TileCount))
            for (int y = 0; y < 8; y++)for (int x = 0; x < 8; x++)
            {
                int index = frame[(entry.TileId - upload.DestinationTile) * 64 + y * 8 + x];
                ushort color = _map.PaletteBgr555[entry.Palette][index];
                int pixel = ((entry.Index / 32 * 8 + y) * _width + entry.Index % 32 * 8 + x) * 4;
                AtlasRgba[pixel] = MapImporter.Expand5(color & 31); AtlasRgba[pixel + 1] = MapImporter.Expand5(color >> 5 & 31);
                AtlasRgba[pixel + 2] = MapImporter.Expand5(color >> 10 & 31); AtlasRgba[pixel + 3] = index == 0 ? (byte)0 : (byte)255;
            }
        }
        return uploads.ToArray();
    }
}

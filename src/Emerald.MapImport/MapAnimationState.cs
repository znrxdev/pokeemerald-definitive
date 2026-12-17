namespace Emerald.MapImport;

/// <summary>Visual playback shared by Forge and Godot. The caller advances one logical tick.</summary>
public sealed class MapAnimationState
{
    private sealed record Transfer(AnimationUpload Upload, byte[] Frame, int TileCount);
    private readonly List<Transfer>?[] _schedule = new List<Transfer>?[AnimationPrograms.Cycle];
    private readonly ILookup<int, AtlasEntry> _entries;
    private readonly ushort[][] _palettes;
    private readonly byte[] _initial;

    public int Counter { get; private set; }
    public long Ticks { get; private set; }
    public byte[] AtlasRgba { get; }

    public MapAnimationState(ImportedMap map, int width, byte[] initial)
    {
        Validate(map.Animations);
        if (map.Tilesets.Any(set => set.Callback == "InitTilesetAnim_Rustboro"))
        {
            var names = map.Animations.Where(track => track.Callback == "TilesetAnim_Rustboro" && track.Program is not null)
                .Select(track => track.Name).ToArray();
            if (names.Length != 2 || names[0] == names[1])
                throw new InvalidDataException("Rustboro runtime program is incomplete.");
        }
        if (width != AtlasPixels.Width || initial.Length != AtlasPixels.ByteCount(map.Atlas.Length))
            throw new InvalidDataException("Animation atlas dimensions mismatch.");

        _initial = initial.ToArray();
        AtlasRgba = initial.ToArray();
        _entries = map.Atlas.ToLookup(entry => entry.TileId);
        _palettes = map.PaletteBgr555;
        // Preserve callback order when several tracks upload on the same tick.
        foreach (var track in map.Animations)
        {
            if (track.Program is not { } program)
                continue;
            foreach (var upload in program.Uploads)
            {
                var queue = _schedule[upload.Tick] ??= [];
                queue.Add(new(upload, program.IndexedFrames[upload.Frame], track.TileCount));
            }
        }
    }

    public static void Validate(IEnumerable<AnimationTrack> tracks) => AnimationPrograms.Validate(tracks);

    public void Reset()
    {
        Counter = 0;
        Ticks = 0;
        _initial.CopyTo(AtlasRgba, 0);
    }

    public AnimationUpload[] Advance()
    {
        Counter = (Counter + 1) % AnimationPrograms.Cycle;
        Ticks++;
        if (_schedule[Counter] is not { } transfers)
            return [];

        var result = new AnimationUpload[transfers.Count];
        for (int i = 0; i < transfers.Count; i++)
        {
            var transfer = transfers[i];
            result[i] = transfer.Upload;
            for (int offset = 0; offset < transfer.TileCount; offset++)
            {
                var tile = transfer.Frame.AsSpan(offset * 64, 64);
                foreach (var entry in _entries[transfer.Upload.DestinationTile + offset])
                    AtlasPixels.WriteTile(AtlasRgba, entry.Index, _palettes[entry.Palette], tile);
            }
        }
        return result;
    }
}

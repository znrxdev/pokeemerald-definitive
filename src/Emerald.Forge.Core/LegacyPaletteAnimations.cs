using Emerald.Content;
using Emerald.MapImport;

namespace Emerald.Forge.Core;

internal sealed class LegacyPaletteAnimations
{
    private sealed record Channel(int Destination, int TileCount, int Period, int[] Ticks);
    private readonly ImportedMap _map;
    private readonly Channel[] _channels;
    private readonly Dictionary<int, ForgeImage> _frames;

    public LegacyPaletteAnimations(ImportedMap map, ForgeImage atlas)
    {
        _map = map;
        _channels = map.Animations.SelectMany(Channels).ToArray();
        _frames = new() { [0] = atlas };
        if (_channels.Length == 0) return;

        var timeline = new MapAnimationState(map, atlas.Width, atlas.Rgba);
        foreach (int tick in _channels.SelectMany(channel => channel.Ticks).Distinct().Order())
        {
            while (timeline.Ticks < tick) timeline.Advance();
            _frames[tick] = new(atlas.Width, atlas.Height, (byte[])timeline.AtlasRgba.Clone());
        }
    }

    public IEnumerable<ForgeImage> Samples => _frames.Values;
    public ForgeImage this[int tick] => _frames[tick];

    public (int[] Ticks, int Period) For(IEnumerable<DrawCell> parts)
    {
        var ids = parts.Select(part => _map.Atlas[part.AtlasIndex].TileId).ToHashSet();
        // A native tile stores equally spaced frames. Keep a static composition when its parts
        // belong to independent phases that cannot share that format.
        var channels = _channels.Where(channel => ids.Any(id =>
            id >= channel.Destination && id < channel.Destination + channel.TileCount)).Take(2).ToArray();
        return channels is [var channel] ? (channel.Ticks, channel.Period) : ([0], 0);
    }

    private static IEnumerable<Channel> Channels(AnimationTrack track)
    {
        if (track.Program is not { } program) yield break;
        foreach (var destination in program.Uploads.GroupBy(upload => upload.DestinationTile))
        {
            var schedule = destination.OrderBy(upload => upload.Tick).ToArray();
            if (schedule.Length < 2 || program.CounterMax % schedule.Length != 0) continue;
            int period = program.CounterMax / schedule.Length;
            if (schedule.Where((upload, index) => upload.Tick != schedule[0].Tick + index * period).Any()) continue;
            int count = Enumerable.Range(1, Math.Min(16, schedule.Length)).FirstOrDefault(length =>
                schedule.Length % length == 0 && schedule.Where((upload, index) => upload.Frame != schedule[index % length].Frame).Any() == false);
            if (count < 2) continue;
            // Sample a later cycle so tick zero means a completed source upload, including its BG palette.
            int start = schedule[0].Tick + program.CounterMax;
            yield return new(destination.Key, track.TileCount, period, Enumerable.Range(0, count).Select(i => start + i * period).ToArray());
        }
    }
}

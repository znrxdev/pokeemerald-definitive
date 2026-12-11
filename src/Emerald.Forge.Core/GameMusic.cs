using Emerald.Content;

namespace Emerald.Forge.Core;

public sealed record ForgeMusicOption(string Id, string WavePath, bool Looping, int SampleRate,
    int Frames, int LoopBeginFrame, int LoopEndFrame, string? Source);

public static class GameMusic
{
    public static IReadOnlyList<ForgeMusicOption> ListTracks(string checkout, string? executable = null)
    {
        string host = GameArtwork.HostDirectory(checkout);
        var options = new List<ForgeMusicOption>();
        var bundled = CampaignMusicCatalog.ReadBundled(path => File.ReadAllText(Path.Combine(host, path)));
        var bundledIds = bundled.Select(track => track.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var track in bundled)
        {
            string wave = Path.Combine(host, CampaignMusicCatalog.BundledWave(track));
            if (File.Exists(wave)) options.Add(Option(track, Path.GetFullPath(wave)));
        }

        string installation = host;
        if (executable is not null)
        {
            string path = Path.GetFullPath(executable);
            if (!File.Exists(path)) throw new FileNotFoundException("The selected game executable was not found.", path);
            installation = Path.GetDirectoryName(path)!;
        }
        foreach (var asset in CampaignMusicCatalog.ReadInstalled(installation))
        {
            if (bundledIds.Contains(asset.Track.Id)) continue;
            asset.ReadPcm();
            options.Add(Option(asset.Track, asset.WavePath));
        }
        return options.OrderBy(option => option.Id, StringComparer.Ordinal).ToArray();
    }

    private static ForgeMusicOption Option(CampaignMusicTrack track, string path) =>
        new(track.Id, path, track.Looping, track.SampleRate, track.Frames, track.LoopBeginFrame, track.LoopEndFrame, track.Source);
}

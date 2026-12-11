using System.Text.Json;
using Emerald.Content;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignMusicCatalogTests
{
    [Fact]
    public void InstalledTrackLoadsPinnedPcmAndAllowsAnExactLoopFromFrameZero()
    {
        using var fixture = new MusicFixture();
        fixture.Write(fixture.Track);
        var loaded = Assert.Single(CampaignMusicCatalog.ReadInstalled(fixture.Installation));
        Assert.Equal(fixture.Track, loaded.Track);
        Assert.Equal(new byte[] { 1, 0, 2, 0, 3, 0, 4, 0 }, loaded.ReadPcm().ToArray());
    }

    [Fact]
    public void InstalledTrackRejectsAudioThatDoesNotMatchItsDigestOrFrameCount()
    {
        using var fixture = new MusicFixture();
        fixture.Write(fixture.Track with { WavSha256 = new string('0', 64) });
        var changed = Assert.Single(CampaignMusicCatalog.ReadInstalled(fixture.Installation));
        Assert.Contains("SHA-256", Assert.Throws<InvalidDataException>(() => changed.ReadPcm()).Message);

        fixture.Write(fixture.Track with { Frames = 3, LoopEndFrame = 3 });
        var wrongLength = Assert.Single(CampaignMusicCatalog.ReadInstalled(fixture.Installation));
        Assert.Throws<InvalidDataException>(() => wrongLength.ReadPcm());
    }

    [Fact]
    public void MissingCatalogIsOptionalAndInvalidTrackDataIsRejected()
    {
        using var fixture = new MusicFixture();
        Assert.Empty(CampaignMusicCatalog.ReadInstalled(fixture.Installation));

        fixture.Write(fixture.Track with { LoopBeginFrame = 2 });
        Assert.Throws<InvalidDataException>(() => CampaignMusicCatalog.ReadInstalled(fixture.Installation));
        fixture.Write(fixture.Track with { SourceSha256 = null });
        Assert.Throws<InvalidDataException>(() => CampaignMusicCatalog.ReadInstalled(fixture.Installation));
    }

    private sealed class MusicFixture : IDisposable
    {
        private readonly string _directory;
        private readonly string _wavePath;
        private readonly string _catalogPath;
        public string Installation { get; } = Directory.CreateTempSubdirectory("emerald-music-").FullName;
        public CampaignMusicTrack Track { get; }

        public MusicFixture()
        {
            _directory = Directory.CreateDirectory(Path.Combine(Installation, "campaign-music")).FullName;
            _catalogPath = Path.Combine(_directory, "catalog.json");
            _wavePath = Path.Combine(_directory, "mus_test.wav");
            byte[] wave = TestWave();
            File.WriteAllBytes(_wavePath, wave);
            Track = new("MUS_TEST", 2, 44100, true, 0, 2, "Synthetic test fixture", new string('a', 64),
                NativeContentFiles.Fingerprint(wave));
        }

        public void Write(CampaignMusicTrack track) =>
            File.WriteAllText(_catalogPath, JsonSerializer.Serialize(new { SchemaVersion = 1, Tracks = new[] { track } }));

        private static byte[] TestWave()
        {
            using var bytes = new MemoryStream();
            using var wave = new BinaryWriter(bytes);
            wave.Write("RIFF"u8);
            wave.Write(44);
            wave.Write("WAVEfmt "u8);
            wave.Write(16);
            wave.Write((short)1);
            wave.Write((short)2);
            wave.Write(44100);
            wave.Write(44100 * 4);
            wave.Write((short)4);
            wave.Write((short)16);
            wave.Write("data"u8);
            wave.Write(8);
            foreach (short sample in new short[] { 1, 2, 3, 4 }) wave.Write(sample);
            return bytes.ToArray();
        }

        public void Dispose()
        {
            File.Delete(_catalogPath);
            File.Delete(_wavePath);
            Directory.Delete(_directory);
            Directory.Delete(Installation);
        }
    }
}

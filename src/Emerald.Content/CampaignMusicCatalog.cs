using System.Buffers.Binary;
using System.Text.Json;

namespace Emerald.Content;

public sealed record CampaignMusicTrack(string Id, int Frames, int SampleRate, bool Looping,
    int LoopBeginFrame = 0, int LoopEndFrame = 0, string? Source = null, string? SourceSha256 = null,
    string? WavSha256 = null);

/// <summary>A local, hash-pinned render of an existing campaign track.</summary>
public sealed record InstalledCampaignMusic(CampaignMusicTrack Track, string WavePath)
{
    internal const int MaxWaveBytes = 64 * 1024 * 1024;

    public ReadOnlyMemory<byte> ReadPcm()
    {
        byte[] wave = NativeContentFiles.Read(WavePath, MaxWaveBytes);
        if (!NativeContentFiles.Fingerprint(wave).Equals(Track.WavSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Campaign music '{Track.Id}' WAV does not match its catalog SHA-256.");

        var bytes = wave.AsSpan();
        if (bytes.Length < 12 || !bytes[..4].SequenceEqual("RIFF"u8) ||
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]) != bytes.Length - 8 || !bytes[8..12].SequenceEqual("WAVE"u8))
            throw InvalidWave();

        bool formatSeen = false;
        int dataOffset = 0, dataLength = 0;
        for (int index = 12; index < bytes.Length;)
        {
            if (bytes.Length - index < 8) throw InvalidWave();
            var kind = bytes.Slice(index, 4);
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(index + 4)..]);
            index += 8;
            long next = index + (long)length + (length & 1);
            if (next > bytes.Length) throw InvalidWave();
            if (kind.SequenceEqual("fmt "u8))
            {
                if (formatSeen || length < 16 || !IsStereoPcm16(bytes.Slice(index, 16)))
                    throw InvalidWave();
                formatSeen = true;
            }
            else if (kind.SequenceEqual("data"u8))
            {
                if (dataOffset != 0) throw InvalidWave();
                dataOffset = index;
                dataLength = (int)length;
            }
            index = (int)next;
        }
        if (!formatSeen || dataOffset == 0 || dataLength != (long)Track.Frames * 4) throw InvalidWave();
        return wave.AsMemory(dataOffset, dataLength);
    }

    private InvalidDataException InvalidWave() =>
        new($"Campaign music '{Track.Id}' WAV must be 44.1 kHz stereo PCM16 with exactly {Track.Frames} frames.");

    private static bool IsStereoPcm16(ReadOnlySpan<byte> format) =>
        BinaryPrimitives.ReadUInt16LittleEndian(format) == 1 && // WAVE_FORMAT_PCM
        BinaryPrimitives.ReadUInt16LittleEndian(format[2..]) == 2 &&
        BinaryPrimitives.ReadUInt32LittleEndian(format[4..]) == 44100 &&
        BinaryPrimitives.ReadUInt32LittleEndian(format[8..]) == 44100 * 4 &&
        BinaryPrimitives.ReadUInt16LittleEndian(format[12..]) == 4 &&
        BinaryPrimitives.ReadUInt16LittleEndian(format[14..]) == 16;
}

public static class CampaignMusicCatalog
{
    private const string BundledDirectory = "AudioMusicOriginal005";
    private const string CaptureDirectory = "CaptureOriginal006";
    private const string EvolutionDirectory = "EvolutionOriginal105";
    private const string InstallationDirectory = "campaign-music";
    private sealed record Manifest(int SchemaVersion, CampaignMusicTrack[] Tracks);
    private sealed record EvolutionManifest(int Schema, CampaignMusicTrack[] Tracks);

    public static IReadOnlyList<CampaignMusicTrack> ReadBundled(Func<string, string> readText)
    {
        var main = ReadManifest(readText(BundledDirectory + "/manifest.json"));
        var capture = JsonSerializer.Deserialize<CampaignMusicTrack>(readText(CaptureDirectory + "/music.json"));
        var evolution = JsonSerializer.Deserialize<EvolutionManifest>(readText(EvolutionDirectory + "/manifest.json"));
        if (capture?.Id != "MUS_CAUGHT" || evolution is not { Schema: 1, Tracks: not null } ||
            evolution.Tracks.SingleOrDefault(track => track.Id == "MUS_EVOLUTION") is not { } evolutionTrack)
            throw new InvalidDataException("Original capture or evolution music catalog is missing.");
        return Validate([.. main, capture, evolutionTrack]);
    }

    public static string BundledWave(CampaignMusicTrack track)
    {
        string directory = track.Id switch
        {
            "MUS_CAUGHT" => CaptureDirectory,
            "MUS_EVOLUTION" => EvolutionDirectory,
            _ => BundledDirectory
        };
        return $"{directory}/{WaveName(track)}";
    }

    public static IReadOnlyList<InstalledCampaignMusic> ReadInstalled(string installation)
    {
        string path = NativeContentFiles.Inside(installation, $"{InstallationDirectory}/catalog.json");
        if (!File.Exists(path)) return [];
        var tracks = ReadManifest(System.Text.Encoding.UTF8.GetString(
            NativeContentFiles.Read(path, NativeContentValidation.MaxDocumentBytes)));
        return tracks.Select(track =>
        {
            if (string.IsNullOrWhiteSpace(track.Source) || !IsSha256(track.SourceSha256) || !IsSha256(track.WavSha256))
                throw new InvalidDataException($"Campaign music '{track.Id}' must include its source and both SHA-256 values.");
            return new InstalledCampaignMusic(track,
                NativeContentFiles.Inside(installation, $"{InstallationDirectory}/{WaveName(track)}"));
        }).ToArray();
    }

    private static CampaignMusicTrack[] ReadManifest(string json) =>
        JsonSerializer.Deserialize<Manifest>(json.TrimStart('\uFEFF')) is { SchemaVersion: 1, Tracks: not null } manifest
            ? Validate(manifest.Tracks) : throw new InvalidDataException("Invalid campaign music catalog schema.");

    private static CampaignMusicTrack[] Validate(CampaignMusicTrack[] tracks)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var track in tracks)
        {
            if (track is null || track.Id is not { Length: > 4 and <= 64 } id ||
                !id.StartsWith("MUS_", StringComparison.Ordinal) || id is "MUS_DUMMY" or "MUS_NONE" ||
                !id.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_') || !ids.Add(id))
                throw new InvalidDataException("Invalid or duplicate campaign music ID.");
            if (track.SampleRate != 44100 || track.Frames is <= 0 or > InstalledCampaignMusic.MaxWaveBytes / 4 ||
                (track.Looping ? track.LoopBeginFrame < 0 || track.LoopBeginFrame >= track.LoopEndFrame ||
                    track.LoopEndFrame != track.Frames : track.LoopBeginFrame != 0 || track.LoopEndFrame != 0))
                throw new InvalidDataException($"Campaign music '{id}' has invalid PCM or loop bounds.");
        }
        return tracks;
    }

    private static string WaveName(CampaignMusicTrack track) => track.Id.ToLowerInvariant() + ".wav";

    private static bool IsSha256(string? value) => value is { Length: 64 } && value.All(char.IsAsciiHexDigit);
}

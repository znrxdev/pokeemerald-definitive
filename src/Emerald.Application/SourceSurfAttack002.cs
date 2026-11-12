using System.Text.Json;

namespace Emerald.Application;

public sealed record SurfAttackFrame002(int X, int Y, int Top, int Bottom, int Eva, int Evb, int Rotation, bool Visible);

/// <summary>Original Surf BG1 and scanline task passes, with palette cycle and script sound.</summary>
public static class SourceSurfAttack002
{
    private sealed record Profile(int Schema, int Move, string Sound, int SoundTick,
        Dictionary<string, SurfAttackFrame002[]> Frames, string SourcePlanSha256, Dictionary<string, string> SourceHashes);
    private static readonly Profile Data = Load();
    public const int Duration = 136;
    public static string Sound => Data.Sound;
    public static int SoundTick => Data.SoundTick;

    public static SurfAttackFrame002 Frame(int actor, int tick)
    {
        if (actor is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(actor));
        if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
        return Data.Frames[actor == 0 ? "Player" : "Opponent"][Math.Min(tick, Duration - 1)];
    }

    private static Profile Load()
    {
        using var stream = typeof(SourceSurfAttack002).Assembly
            .GetManifestResourceStream("Emerald.Application.Data.surf-attack-002.json")
            ?? throw new InvalidDataException("Source Surf presentation profile absent.");
        var profile = JsonSerializer.Deserialize<Profile>(stream) ?? throw new InvalidDataException("Empty Surf profile.");
        if (profile.Schema != 1 || profile.Move != 57 || profile.Sound != "SE_M_SURF" || profile.SoundTick != 26 ||
            !profile.Frames.Keys.ToHashSet().SetEquals(new[] { "Player", "Opponent" }) ||
            profile.Frames.Values.Any(frames => frames.Length != Duration || frames[^1].Visible ||
                frames.Any(f => f.Eva is < 0 or > 13 || f.Evb != 16 - f.Eva || f.Rotation is < 0 or > 6 ||
                    f.Top < 0 || f.Bottom > 112 || f.Top > f.Bottom)) ||
            profile.SourcePlanSha256.Length != 64 || profile.SourceHashes.Values.Any(hash => hash.Length != 64))
            throw new InvalidDataException("Unreviewed original Surf presentation.");
        return profile;
    }
}

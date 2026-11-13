using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

/// <summary>Verified source front image tracks. Frame zero keeps the approved
/// anchor; a separate image never recalculates the sprite's placement.</summary>
public sealed record SourceFrontFrameTrack002(ushort Species, string Family,
    SourceFrontFrameStep002[] Steps, string NormalSecondResource, string ShinySecondResource,
    string NormalSecondSHA256, string ShinySecondSHA256)
{
    private sealed record Document(int Schema, SourceFrontFrameTrack002[] Species);
    private static readonly IReadOnlyList<SourceFrontFrameTrack002> Tracks = Load();
    public int EndTick => 66 + Steps.Sum(step => step.Duration);
    public static SourceFrontFrameTrack002? For(SpeciesId species, string family) =>
        Tracks.SingleOrDefault(row => row.Species == (ushort)species && row.Family == family);

    public int FrameAt(int tick)
    {
        int age = tick - 66;
        if (age < 0) return 0;
        foreach (var step in Steps)
        {
            if (age < step.Duration) return step.Frame;
            age -= step.Duration;
        }
        return 0;
    }

    public string? ResourceAt(int tick, bool shiny) => FrameAt(tick) == 0 ? null
        : shiny ? ShinySecondResource : NormalSecondResource;

    private static IReadOnlyList<SourceFrontFrameTrack002> Load()
    {
        using var stream = typeof(SourceFrontFrameTrack002).Assembly.GetManifestResourceStream(
            "Emerald.Application.Data.front-frame-tracks-002.json")
            ?? throw new InvalidDataException("Source front frame tracks are absent.");
        var document = JsonSerializer.Deserialize<Document>(stream)
            ?? throw new InvalidDataException("Empty source front frame tracks.");
        if (document.Schema != 1 || document.Species.Length == 0 ||
            document.Species.Select(row => row.Species).Distinct().Count() != document.Species.Length ||
            document.Species.Any(row => row.Species == 0 || row.Family is not ("ANIM_H_SLIDE" or "ANIM_V_STRETCH") ||
                row.Steps.Length == 0 || row.Steps.Any(step => step.Duration <= 0 || step.Frame is < 0 or > 1) ||
                row.Steps.Sum(step => step.Duration) > 512 || row.Steps[0].Frame != 0 || row.Steps[^1].Frame != 0 ||
                !row.NormalSecondResource.StartsWith("res://", StringComparison.Ordinal) ||
                !row.ShinySecondResource.StartsWith("res://", StringComparison.Ordinal) ||
                new[] { row.NormalSecondSHA256, row.ShinySecondSHA256 }.Any(hash =>
                    hash.Length != 64 || !hash.All(char.IsAsciiHexDigit))))
            throw new InvalidDataException("Unreviewed front frame track.");
        return Array.AsReadOnly(document.Species);
    }
}

public sealed record SourceFrontFrameStep002(int Frame, int Duration);

using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

/// <summary>Eligible controller and sprite callbacks for a single fainted actor.
/// Coordinates affect presentation only and never consume Battle or World RNG.</summary>
public sealed class SourceFaintPresentation002
{
    private sealed record SpeciesOffset(ushort Species, int FrontYOffset, int BackYOffset);
    private sealed record Document(int Schema, int PlayerBaseY, int DisplayHeight, int FrameHeight,
        int PlayerStep, int OpponentStep, int OpponentPeriod, SpeciesOffset[] Species);
    public readonly record struct Frame(int OffsetY, int EraseFrom, int EraseTo, bool Visible);
    private static readonly Document Data = Load();
    public static int? FindPictureYOffset(SpeciesId species, bool player)
    {
        if (!player && SourceBattleSpecies002.ProjectOpponentArt.TryGetValue(species, out var art))
            return art.FrontYOffset;
        var row = Data.Species.SingleOrDefault(item => item.Species == (ushort)species);
        return row is null ? null : player ? row.BackYOffset : row.FrontYOffset;
    }
    public bool Player { get; }
    public bool WallyPlayer { get; }
    public int Steps { get; }
    public int DestroyTick { get; }
    public int Duration { get; }

    public SourceFaintPresentation002(SpeciesId species, bool player, bool wallyPlayer = false)
        : this(FindPictureYOffset(species, player)
            ?? throw new NotSupportedException("Source battle picture offset unavailable for " + species), player, wallyPlayer)
    { }

    private SourceFaintPresentation002(int offset, bool player, bool wallyPlayer)
    {
        Player = player;
        WallyPlayer = player && wallyPlayer;
        Steps = player ? (Data.DisplayHeight - Data.PlayerBaseY - offset) / Data.PlayerStep + 1
            : Data.FrameHeight / Data.OpponentStep - offset / Data.OpponentStep;
        DestroyTick = SourceCryBoundary001.FaintFallTick + (player ? Steps + 1 : Steps * Data.OpponentPeriod + 2);
        // The script resumes on the callback after completion, copies sBATTLER,
        // then prints the message. The Wally player controller completes directly.
        Duration = WallyPlayer ? SourceCryBoundary001.FaintSoundTick : DestroyTick + (player ? 2 : 3);
    }

    public Frame At(int tick)
    {
        if (tick < 0 || tick >= Duration) throw new ArgumentOutOfRangeException(nameof(tick));
        if (WallyPlayer) return new(0, Data.FrameHeight, Data.FrameHeight, true);
        bool visible = tick < DestroyTick;
        if (Player)
        {
            int steps = Math.Clamp(tick - SourceCryBoundary001.FaintFallTick, 0, Steps);
            return new(steps * Data.PlayerStep, Data.FrameHeight, Data.FrameHeight, visible);
        }
        int strips = Math.Clamp((tick - SourceCryBoundary001.FaintFallTick) / Data.OpponentPeriod, 0, Steps);
        return new(strips * Data.OpponentStep, (Steps - strips) * Data.OpponentStep,
            Steps * Data.OpponentStep, visible);
    }

    public static SourceFaintPresentation002 For(CampaignBattleSnapshot snapshot, int actor)
    {
        if (actor is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(actor));
        var species = (actor == 0 ? snapshot.Player : snapshot.Opponent)
            ?? throw new InvalidDataException("Fainted actor has no species.");
        // An unprofiled battle pose uses the same fall with a neutral starting offset.
        return new(FindPictureYOffset(species, actor == 0) ?? 0, actor == 0, snapshot.CatchTutorial002);
    }

    private static Document Load()
    {
        using var stream = typeof(SourceFaintPresentation002).Assembly.GetManifestResourceStream(
            "Emerald.Application.Data.battle-faint-002.json")
            ?? throw new InvalidDataException("Source faint coordinates are absent.");
        var data = JsonSerializer.Deserialize<Document>(stream)
            ?? throw new InvalidDataException("Empty source faint coordinates.");
        data = data with { Species = [..data.Species,
            ..SourceEvolutionResources105.ConsumerRows<SpeciesOffset>("FaintProfiles")] };
        if (data.Schema != 1 || data.PlayerBaseY != 80 || data.DisplayHeight != 160 || data.FrameHeight != 64 ||
            data.PlayerStep != 5 || data.OpponentStep != 8 || data.OpponentPeriod != 2 ||
            data.Species.Any(row => row.Species == 0 || row.FrontYOffset is < 0 or > 56 || row.BackYOffset is < 0 or > 56) ||
            data.Species.Select(row => row.Species).Distinct().Count() != data.Species.Length ||
            !data.Species.Select(row => row.Species).Order().SequenceEqual(
                SourceBattleAppearance002.Original.Select(row => row.Species).Distinct().Order()))
            throw new InvalidDataException("Unreviewed source faint coordinate contract.");
        return data;
    }
}

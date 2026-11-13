using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

public sealed record SourceKnockoutReactionView002(SourceKnockoutReaction002 Reaction, int Tick);

/// <summary>Source requests for the surviving actor. Verified back callbacks
/// share their mechanism. Other projected families retain an explicit gap.</summary>
public sealed class SourceKnockoutReaction002
{
    private sealed record SpeciesFamily(ushort Species, string Front, string Back);
    private sealed record Document(int Schema, bool AfterKo, SpeciesFamily[] Species);
    private static readonly Document Data = Load();
    private readonly SourceBackMotion002? _motion;
    public readonly record struct Pose(int X, int Y, int CallbackCounter, bool CallbackEnded);
    public int Actor { get; }
    public SpeciesId Species { get; }
    public uint Personality { get; }
    public long Sequence { get; }
    public string Family { get; }
    public string AnimationStatus => _motion is null ? "SOURCE_FAMILY_PENDING" : "SOURCE_CALLBACK_AVAILABLE";
    public int? CallbackCompleteTick => _motion is null ? null : 66 + _motion.Duration;
    public int? WaitCompleteTick => CallbackCompleteTick + 1;

    private SourceKnockoutReaction002(int actor, SpeciesId species, uint personality, long sequence)
    {
        Actor = actor; Species = species; Personality = personality; Sequence = sequence;
        var family = Data.Species.SingleOrDefault(row => row.Species == (ushort)species)
            ?? throw new NotSupportedException("Source KO reaction family unavailable for " + species);
        Family = actor == 0 ? family.Back : family.Front;
        if (actor == 0 && SourceBackMotion002.Supports(Family)) _motion = new(Family, personality);
    }

    public static SourceKnockoutReaction002? For(BattleVisualEvent003 clip)
    {
        if (clip.Kind != BattleVisualKind003.Faint || clip.WallyFaint002) return null;
        var view = clip.Before;
        int actor = clip.Actor ^ 1;
        var species = actor == 0 ? view.Player : view.Opponent;
        int hp = actor == 0 ? view.PlayerHp : view.OpponentHp;
        if (actor is not (0 or 1) || species is null || hp <= 0) return null;
        uint personality = actor == 0 ? view.PlayerIdentity003 : view.OpponentIdentity003;
        return new(actor, species.Value, personality, clip.Id);
    }

    public Pose At(int tick)
    {
        if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
        if (_motion is null) throw new NotSupportedException("Unimplemented source KO family " + Family);
        if (tick < 66) return new(0, 0, tick == 65 ? 1 : 0, false);
        var initial = _motion.At(0);
        if (tick == 66) return new(initial.X, initial.Y, 2, false);
        var (x, y) = _motion.At(tick - 67);
        // The second Task_HandleMonAnimation clears the counters but keeps
        // the first callback's x2/y2. Preserve that source residual explicitly.
        bool ended = tick >= CallbackCompleteTick;
        return new(x + initial.X, y + initial.Y, ended ? 0 : 2, ended);
    }

    private static Document Load()
    {
        using var stream = typeof(SourceKnockoutReaction002).Assembly.GetManifestResourceStream(
            "Emerald.Application.Data.knockout-reactions-002.json")
            ?? throw new InvalidDataException("Source KO families are absent.");
        var data = JsonSerializer.Deserialize<Document>(stream)
            ?? throw new InvalidDataException("Empty source KO families.");
        if (data.Schema != 1 || !data.AfterKo || data.Species.Any(row => row.Species == 0 ||
            !row.Front.StartsWith("ANIM_", StringComparison.Ordinal) || !row.Back.StartsWith("BACK_ANIM_", StringComparison.Ordinal)) ||
            data.Species.Select(row => row.Species).Distinct().Count() != data.Species.Length ||
            !data.Species.Select(row => row.Species).Order().SequenceEqual(
                SourceBattleAppearance002.Original.Select(row => row.Species).Distinct().Order()))
            throw new InvalidDataException("Unreviewed source KO family contract.");
        return data;
    }
}

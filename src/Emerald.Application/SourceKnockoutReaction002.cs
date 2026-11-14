using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

public sealed record SourceKnockoutReactionView002(SourceKnockoutReaction002 Reaction, int Tick);

/// <summary>Source requests for the surviving actor. Translation callbacks and
/// verified front image tracks share one lifetime. Other families retain a gap.</summary>
public sealed class SourceKnockoutReaction002
{
    private sealed record SpeciesFamily(ushort Species, string Front, string Back);
    private sealed record Document(int Schema, bool AfterKo, SpeciesFamily[] Species);
    private static readonly Document Data = Load();
    internal static (string Front,string Back) FamiliesFor(SpeciesId species)
    {
        var row=Data.Species.SingleOrDefault(value=>value.Species==(ushort)species)
            ??throw new NotSupportedException("Source animation family unavailable for "+species);
        return(row.Front,row.Back);
    }
    private readonly SourceBackMotion002? _motion;
    private readonly SourceFrontMotion002? _frontMotion;
    private readonly SourceFrontFrameTrack002? _frontTrack;
    private readonly SourceAffineMotion002? _affine;
    public readonly record struct Pose(int X, int Y, int CallbackCounter, bool CallbackEnded);
    public int Actor { get; }
    public SpeciesId Species { get; }
    public uint Personality { get; }
    public long Sequence { get; }
    public string Family { get; }
    private int? MotionDuration => _affine?.Duration ?? _frontMotion?.Duration ?? _motion?.Duration;
    public string AnimationStatus => MotionDuration is null ? "SOURCE_FAMILY_PENDING" : "SOURCE_CALLBACK_AVAILABLE";
    public int? CallbackCompleteTick => MotionDuration is { } duration
        ? Math.Max(66 + duration, (_frontTrack?.EndTick ?? 0) + 1) : null;
    public int? WaitCompleteTick => CallbackCompleteTick + 1;
    public int GraphicFrameAt(int tick) => _frontTrack?.FrameAt(tick) ?? 0;
    public bool GraphicEndedAt(int tick) => _frontTrack is null || tick < 65 || tick >= _frontTrack.EndTick;
    public string? FrameResourceAt(int tick, bool shiny, bool female = false) => _frontTrack?.ResourceAt(tick, shiny, female);
    public SourceAffinePose002? AffineAt(int tick) => _affine is null ? null : tick < 66
        ? SourceAffinePose002.Identity : tick == 66 ? SourceAffinePose002.Identity with { DoubleSize = true }
        : _affine.At(tick - 67);

    private SourceKnockoutReaction002(int actor, SpeciesId species, uint personality, long sequence)
    {
        Actor = actor; Species = species; Personality = personality; Sequence = sequence;
        var family = Data.Species.SingleOrDefault(row => row.Species == (ushort)species)
            ?? throw new NotSupportedException("Source KO reaction family unavailable for " + species);
        Family = actor == 0 ? family.Back : family.Front;
        if (actor == 0 && SourceBackMotion002.Supports(Family)) _motion = new(Family, personality);
        if (actor == 1)
        {
            _frontTrack = SourceFrontFrameTrack002.For(species, Family);
            if (_frontTrack is not null && SourceFrontMotion002.Supports(Family))
                _frontMotion = new(Family);
        }
        if ((actor == 0 && Family is ("BACK_ANIM_V_STRETCH" or "BACK_ANIM_JOLT_RIGHT" or
            "BACK_ANIM_H_SPRING_REPEATED" or "BACK_ANIM_SHRINK_GROW_VIBRATE" or "BACK_ANIM_DIP_RIGHT_SIDE")) ||
            (actor == 1 && _frontTrack is not null && SourceAffineMotion002.SupportsFront(Family)))
            _affine = new(Family, personality);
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
        if (MotionDuration is null) throw new NotSupportedException("Unimplemented source KO family " + Family);
        if (tick < 66) return new(0, 0, tick == 65 ? 1 : 0, false);
        (int X, int Y) initial = _motion?.At(0) ?? _frontMotion?.At(0, (0, 0)) ?? (0, 0);
        if (tick == 66) return new(initial.X, initial.Y, 2, false);
        int age = tick - 67;
        bool ended = tick >= CallbackCompleteTick;
        if (_frontMotion is { } front)
        {
            var position = front.At(age, initial);
            return new(position.X, position.Y, ended ? 0 : 2, ended);
        }
        var (x, y) = _motion?.At(age) ?? (0, 0);
        if (AffineAt(tick) is { } affine) { x = affine.X; y = affine.Y; }
        // The second Task_HandleMonAnimation clears the counters but keeps
        // the first callback's x2/y2. Preserve that source residual explicitly.
        return new(x + initial.X, y + initial.Y, ended ? 0 : 2, ended);
    }

    private static Document Load()
    {
        using var stream = typeof(SourceKnockoutReaction002).Assembly.GetManifestResourceStream(
            "Emerald.Application.Data.knockout-reactions-002.json")
            ?? throw new InvalidDataException("Source KO families are absent.");
        var data = JsonSerializer.Deserialize<Document>(stream)
            ?? throw new InvalidDataException("Empty source KO families.");
        data = data with { Species = [..data.Species,
            ..SourceEvolutionResources105.ConsumerRows<SpeciesFamily>("KnockoutReactions")] };
        if (data.Schema != 1 || !data.AfterKo || data.Species.Any(row => row.Species == 0 ||
            !row.Front.StartsWith("ANIM_", StringComparison.Ordinal) || !row.Back.StartsWith("BACK_ANIM_", StringComparison.Ordinal)) ||
            data.Species.Select(row => row.Species).Distinct().Count() != data.Species.Length ||
            !data.Species.Select(row => row.Species).Order().SequenceEqual(
                SourceBattleAppearance002.Original.Select(row => row.Species).Distinct().Order()))
            throw new InvalidDataException("Unreviewed source KO family contract.");
        return data;
    }
}

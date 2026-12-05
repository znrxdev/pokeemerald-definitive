using System.Text.Json;
using System.Text.Json.Serialization;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public readonly record struct FollowerAppearance(
    SpeciesId Species, string Form, string Variant, BattleDisplayGender001? Gender, bool? Shiny);

public sealed record FollowerArt(SourceActorDefinition Actor, int AnchorX, int AnchorY)
{
    public SourceActorFrame Pose(Facing facing, bool walking, int elapsed, bool running = false)
    {
        string direction = facing switch
        {
            Facing.Down => "SOUTH",
            Facing.Up => "NORTH",
            Facing.Left => "WEST",
            Facing.Right => "EAST",
            _ => throw new ArgumentOutOfRangeException(nameof(facing))
        };
        if (running && Actor.Animations.ContainsKey("ANIM_RUN_" + direction))
            return SourceActorCatalog.PoseAnimation(Actor, "ANIM_RUN_" + direction, elapsed);
        if ((walking || running) && Actor.Animations.ContainsKey("ANIM_STD_GO_" + direction))
            return SourceActorCatalog.PoseAnimation(Actor, "ANIM_STD_GO_" + direction, elapsed);
        return SourceActorCatalog.PoseAnimation(Actor, "ANIM_STD_FACE_" + direction, elapsed);
    }

    public int AnchorXForFrame(SourceActorFrame frame) => frame.FlipH ? Actor.Width - AnchorX : AnchorX;
}

public sealed class FollowerArtCatalog
{
    public const string BaseForm = "base";
    public const string DefaultVariant = "default";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter<BattleDisplayGender001>(allowIntegerValues: false) }
    };

    private sealed record Document(int Schema, Entry[] Entries);
    private sealed record Entry(
        SpeciesId Species, string Form, string Variant, BattleDisplayGender001? Gender,
        [property: JsonRequired] bool? Shiny, string ActorCatalog, string GraphicsId,
        [property: JsonRequired] int AnchorX, [property: JsonRequired] int AnchorY)
    {
        public FollowerAppearance Appearance => new(Species, Form, Variant, Gender, Shiny);
    }

    private readonly Dictionary<FollowerAppearance, FollowerArt> _entries = new();

    public FollowerArtCatalog(string json, Func<string, SourceActorCatalog?> loadActorCatalog, Func<string, bool> textureExists)
    {
        var document = JsonSerializer.Deserialize<Document>(json, JsonOptions);
        if (document is not { Schema: 1, Entries: not null })
            throw new InvalidDataException("Invalid follower art catalog schema.");

        var actorCatalogs = new Dictionary<string, SourceActorCatalog?>(StringComparer.Ordinal);
        var appearances = new HashSet<FollowerAppearance>();
        foreach (var entry in document.Entries)
        {
            if (entry is null || (ushort)entry.Species == 0 || !ValidToken(entry.Form) || !ValidToken(entry.Variant) ||
                string.IsNullOrWhiteSpace(entry.ActorCatalog) || string.IsNullOrWhiteSpace(entry.GraphicsId))
                throw new InvalidDataException("Invalid follower appearance or actor reference.");
            if (!appearances.Add(entry.Appearance))
                throw new InvalidDataException($"Duplicate follower appearance {entry.Appearance}.");

            if (!actorCatalogs.TryGetValue(entry.ActorCatalog, out var actors))
            {
                actors = loadActorCatalog(entry.ActorCatalog);
                actorCatalogs.Add(entry.ActorCatalog, actors);
            }
            var actor = actors?.Find(entry.GraphicsId);
            if (actor is null || !SupportsFollower(actor) || !textureExists(actor.Texture)) continue;
            if (entry.AnchorX < 0 || entry.AnchorX > actor.Width || entry.AnchorY < 0 || entry.AnchorY > actor.Height)
                throw new InvalidDataException($"Follower anchor is outside actor {entry.GraphicsId}.");

            _entries.Add(entry.Appearance, new(actor, entry.AnchorX, entry.AnchorY));
        }
    }

    public FollowerArt? Find(PartyPokemon member, string form = BaseForm, string variant = DefaultVariant,
        Func<FollowerArt, bool>? usable = null) => Find(AppearanceOf(member, form, variant), usable);

    public IReadOnlyList<FollowerAppearance> AvailableAppearances(Func<FollowerArt, bool>? usable = null) =>
        Array.AsReadOnly(_entries.Where(entry => usable is null || usable(entry.Value)).Select(entry => entry.Key).ToArray());

    public FollowerArt? Find(FollowerAppearance appearance, Func<FollowerArt, bool>? usable = null)
    {
        if (_entries.TryGetValue(appearance, out var exact) && (usable is null || usable(exact)))
            return exact;
        return appearance.Gender is not null &&
            _entries.TryGetValue(appearance with { Gender = null }, out var shared) && (usable is null || usable(shared))
            ? shared : null;
    }

    public static FollowerAppearance AppearanceOf(PartyPokemon member, string form = BaseForm, string variant = DefaultVariant)
    {
        var species = member.Pokemon.Species;
        var gender = BattleCardData001.Gender(member.Personality, SpeciesCatalog.Get(species).GenderRatio);
        return new(species, form, variant, gender, PokemonAppearanceRules002.IsShiny(member));
    }

    private static bool ValidToken(string? token) => token is { Length: > 0 } &&
        token.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');

    private static bool SupportsFollower(SourceActorDefinition actor) => !actor.Inanimate &&
        actor.Animations.ContainsKey("ANIM_STD_FACE_SOUTH") && actor.Animations.ContainsKey("ANIM_STD_FACE_NORTH") &&
        actor.Animations.ContainsKey("ANIM_STD_FACE_WEST") && actor.Animations.ContainsKey("ANIM_STD_FACE_EAST");
}

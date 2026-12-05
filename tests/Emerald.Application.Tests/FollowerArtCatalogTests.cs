using System.Text.Json;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class FollowerArtCatalogTests
{
    [Fact]
    public void MatchesAppearanceExactlyExceptForExplicitlySharedGenderArt()
    {
        var catalog = MakeCatalog([
            new(SpeciesId.Treecko, "shared"),
            new(SpeciesId.Treecko, "female", Gender: BattleDisplayGender001.Female),
            new(SpeciesId.Treecko, "shiny", Shiny: true),
            new(SpeciesId.Treecko, "alternate", Form: "other", Variant: "winter"),
            new(SpeciesId.Mudkip, "another-species"),
            new(SpeciesId.Grovyle, "legacy", Shiny: null)
        ]);
        var initial = new FollowerAppearance(SpeciesId.Treecko, "base", "default", BattleDisplayGender001.Male, false);

        Assert.Equal("shared", catalog.Find(initial)!.Actor.GraphicsId);
        Assert.Equal("female", catalog.Find(initial with { Gender = BattleDisplayGender001.Female })!.Actor.GraphicsId);
        Assert.Equal("shiny", catalog.Find(initial with { Shiny = true, Gender = BattleDisplayGender001.Female })!.Actor.GraphicsId);
        Assert.Equal("alternate", catalog.Find(initial with { Form = "other", Variant = "winter" })!.Actor.GraphicsId);
        Assert.Equal("another-species", catalog.Find(initial with { Species = SpeciesId.Mudkip })!.Actor.GraphicsId);
        Assert.Equal("legacy", catalog.Find(initial with { Species = SpeciesId.Grovyle, Shiny = null })!.Actor.GraphicsId);
        Assert.Null(catalog.Find(initial with { Form = "other" }));
        Assert.Null(catalog.Find(initial with { Variant = "winter" }));
        Assert.Null(catalog.Find(initial with { Shiny = null }));
        Assert.Null(catalog.Find(initial with { Species = SpeciesId.Grovyle, Shiny = true }));
        Assert.Same(catalog.Find(initial), catalog.Find(initial));
    }

    [Fact]
    public void MissingOrUnusableArtDoesNotDisableOtherEntries()
    {
        var catalog = MakeCatalog([
            new(SpeciesId.Treecko, "missing-texture"),
            new(SpeciesId.Mudkip, "incomplete-directions"),
            new(SpeciesId.Grovyle, "shared"),
            new(SpeciesId.Grovyle, "specific", Gender: BattleDisplayGender001.Female)
        ], textureExists: texture => texture != "res://missing-texture.png");
        var appearance = new FollowerAppearance(SpeciesId.Treecko, "base", "default", BattleDisplayGender001.Female, false);

        Assert.Null(catalog.Find(appearance));
        Assert.Null(catalog.Find(appearance with { Species = SpeciesId.Mudkip }));
        Assert.Equal("shared", catalog.Find(appearance with { Species = SpeciesId.Grovyle },
            art => art.Actor.GraphicsId != "specific")!.Actor.GraphicsId);
        Assert.Equal(2, catalog.AvailableAppearances().Count);
        Assert.Equal(appearance with { Species = SpeciesId.Grovyle, Gender = null },
            Assert.Single(catalog.AvailableAppearances(art => art.Actor.GraphicsId != "specific")));
    }

    [Fact]
    public void UsesAvailableTimelinesAndKeepsAnAsymmetricAnchorWhenMirroring()
    {
        var catalog = MakeCatalog([new(SpeciesId.Treecko, "art", AnchorX: 3, AnchorY: 15)]);
        var art = catalog.Find(new FollowerAppearance(SpeciesId.Treecko, "base", "default", null, false))!;

        Assert.Equal(16, art.Actor.Width);
        Assert.Equal(15, art.AnchorY);
        Assert.Equal(new(2, 4, true), art.Pose(Facing.Right, walking: true, elapsed: 3, running: true));
        Assert.Equal(new(1, 4, true), art.Pose(Facing.Right, walking: true, elapsed: 7, running: true));
        Assert.Equal(new(2, 4, true), art.Pose(Facing.Right, walking: true, elapsed: 8, running: true));
        Assert.Equal(new(2, 2, false), art.Pose(Facing.Left, walking: true, elapsed: 1, running: true));
        Assert.Equal(new(0, 1, false), art.Pose(Facing.Down, walking: true, elapsed: 7));
        Assert.Equal(13, art.AnchorXForFrame(art.Pose(Facing.Right, walking: false, elapsed: 0)));
        Assert.Equal(3, art.AnchorXForFrame(art.Pose(Facing.Left, walking: false, elapsed: 0)));
    }

    [Fact]
    public void RejectsDuplicateAppearancesAndInvalidAnchors()
    {
        Assert.Throws<InvalidDataException>(() => MakeCatalog([
            new(SpeciesId.Treecko, "first"), new(SpeciesId.Treecko, "second")
        ]));
        Assert.Throws<InvalidDataException>(() => MakeCatalog([new(SpeciesId.Treecko, "art", AnchorY: 17)]));
    }

    internal static FollowerArtCatalog EvolutionCatalog() =>
        MakeCatalog([new(SpeciesId.Treecko, "before", Shiny: null), new(SpeciesId.Grovyle, "after", Shiny: null)]);

    private sealed record ArtEntry(SpeciesId Species, string GraphicsId, string Form = "base", string Variant = "default",
        BattleDisplayGender001? Gender = null, bool? Shiny = false, int AnchorX = 8, int AnchorY = 16);

    private static FollowerArtCatalog MakeCatalog(ArtEntry[] entries, Func<string, bool>? textureExists = null)
    {
        var actorDefinitions = entries.Select(entry =>
        {
            var animations = new Dictionary<string, SourceActorFrame[]>
            {
                ["ANIM_STD_FACE_SOUTH"] = [new(0, 1, false)],
                ["ANIM_STD_FACE_NORTH"] = [new(1, 1, false)],
                ["ANIM_STD_FACE_WEST"] = [new(1, 1, false)],
                ["ANIM_STD_FACE_EAST"] = [new(1, 1, true)],
                ["ANIM_STD_GO_EAST"] = [new(2, 4, true), new(1, 4, true)],
                ["ANIM_RUN_WEST"] = [new(2, 2, false)]
            };
            if (entry.GraphicsId == "incomplete-directions") animations.Remove("ANIM_STD_FACE_NORTH");
            return new SourceActorDefinition(entry.GraphicsId, 16, 16, 3, $"res://{entry.GraphicsId}.png",
                animations, false, new string('0', 64));
        }).ToArray();
        var actors = new SourceActorCatalog(JsonSerializer.Serialize(new SourceActorDocument(1, actorDefinitions, new('0', 64))));
        var manifest = JsonSerializer.Serialize(new
        {
            Schema = 1,
            Entries = entries.Select(entry => new
            {
                entry.Species, entry.GraphicsId, entry.Form, entry.Variant, Gender = entry.Gender?.ToString(), entry.Shiny,
                entry.AnchorX, entry.AnchorY, ActorCatalog = "res://fixture/actors.json"
            })
        });
        return new(manifest, _ => actors, textureExists ?? (_ => true));
    }
}

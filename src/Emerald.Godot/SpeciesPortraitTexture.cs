using Emerald.Application;
using Emerald.Core;
using Godot;

/// <summary>Resolves an installed portrait when a dedicated pose is unavailable.</summary>
internal static class SpeciesPortraitTexture
{
    public static Texture2D? Find(SpeciesId species, BattleDisplayGender001? gender, bool shiny)
    {
        if (TryLoad(SourceEvolutionResources105.PortraitResource(
                SourceBattleSpecies002.PortraitKey(species, gender ?? BattleDisplayGender001.Genderless, shiny))) is { } portrait)
            return portrait;
        return !shiny && PokedexCatalog002.Original.TrySpecies(species, out var entry) && entry.IsCanonical
            ? TryLoad($"res://PokedexOriginal002/species/{entry.NationalNumber}.png") : null;
    }

    public static Texture2D? TryLoad(string? resource) => resource is not null && ResourceLoader.Exists(resource)
        ? GD.Load<Texture2D>(resource) : null;
}

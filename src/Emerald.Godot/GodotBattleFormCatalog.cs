using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;

/// <summary>Local battle-only forms. The manifest is optional and file names are derived from the registered form ID.</summary>
internal sealed class GodotBattleFormCatalog
{
    private const string Directory = "user://battle-forms/";
    private sealed record Document(int Schema, Entry[] Forms);
    private sealed record Entry(ushort Form, string Provenance);
    private readonly Dictionary<(SpeciesId, bool), Texture2D> _portraits = [];
    public IReadOnlyList<BattleFormRule> Rules { get; } = [];

    public GodotBattleFormCatalog()
    {
        string path = Directory + "catalog.json";
        if (!Godot.FileAccess.FileExists(path)) return;
        try
        {
            var document = JsonSerializer.Deserialize<Document>(Godot.FileAccess.GetFileAsString(path));
            if (document is not { Schema: 1, Forms.Length: > 0 and <= 64 })
                throw new InvalidDataException("Invalid local battle form schema.");

            var rules = new List<BattleFormRule>();
            var forms = new HashSet<ushort>();
            foreach (var entry in document.Forms)
            {
                if (entry is null || !forms.Add(entry.Form))
                    throw new InvalidDataException("Duplicate or empty local battle form.");
                if (LoadEntry(entry) is { } rule) rules.Add(rule);
            }
            Rules = rules.AsReadOnly();
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException or KeyNotFoundException)
        {
            _portraits.Clear();
            GD.PushWarning("Local battle forms were ignored: " + error.Message);
        }
    }

    private BattleFormRule? LoadEntry(Entry entry)
    {
        var formSpecies = (SpeciesId)entry.Form;
        if (string.IsNullOrWhiteSpace(entry.Provenance))
            throw new InvalidDataException($"Battle form {entry.Form} has no portrait provenance.");
        var rule = ReviewedMegaForms.Rules.SingleOrDefault(rule => rule.FormSpecies == formSpecies);
        if (rule is null)
        {
            GD.PushWarning($"Local battle form {entry.Form} has no reviewed battle rule.");
            return null;
        }

        if (LoadPortrait($"{entry.Form}.png") is not { } normal)
        {
            GD.PushWarning($"Local battle form {entry.Form} has no compatible normal portrait.");
            return null;
        }
        _portraits.Add((formSpecies, false), normal);
        if (LoadPortrait($"{entry.Form}-shiny.png") is { } shiny) _portraits.Add((formSpecies, true), shiny);
        return rule;
    }

    public bool CanPresent(PartyPokemon member, SpeciesId form) =>
        _portraits.ContainsKey((form, PokemonAppearanceRules002.IsShiny(member) == true));

    public Texture2D? Portrait(SpeciesId species, bool shiny) => _portraits.GetValueOrDefault((species, shiny));

    private static Texture2D? LoadPortrait(string name)
    {
        string file = Directory + name;
        if (!Godot.FileAccess.FileExists(file)) return null;
        using var image = new Image();
        return image.Load(file) == Error.Ok && image.GetWidth() == 64 && image.GetHeight() == 64 &&
            image.DetectAlpha() != Image.AlphaMode.None && image.GetUsedRect().HasArea()
            ? ImageTexture.CreateFromImage(image) : null;
    }
}

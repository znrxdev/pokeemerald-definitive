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
    private readonly Dictionary<(SpeciesId Species, bool Player, bool Shiny), BattleSpriteTexture> _sprites = [];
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
            _sprites.Clear();
            GD.PushWarning("Local battle forms were ignored: " + error.Message);
        }
    }

    private BattleFormRule? LoadEntry(Entry entry)
    {
        var formSpecies = (SpeciesId)entry.Form;
        if (string.IsNullOrWhiteSpace(entry.Provenance))
            throw new InvalidDataException($"Battle form {entry.Form} has no sprite provenance.");
        var rule = ReviewedMegaForms.Rules.SingleOrDefault(rule => rule.FormSpecies == formSpecies);
        if (rule is null)
        {
            GD.PushWarning($"Local battle form {entry.Form} has no reviewed battle rule.");
            return null;
        }

        foreach (bool shiny in new[] { false, true })
        {
            string palette = shiny ? "-shiny" : "";
            Register(formSpecies, true, shiny, $"{entry.Form}-back{palette}.png");
            if (!Register(formSpecies, false, shiny, $"{entry.Form}-front{palette}.png"))
                Register(formSpecies, false, shiny, $"{entry.Form}{palette}.png"); // Legacy files are front views only.
        }
        return _sprites.ContainsKey((formSpecies, true, false)) || _sprites.ContainsKey((formSpecies, true, true)) ? rule : null;
    }

    public bool CanPresent(PartyPokemon member, SpeciesId form) =>
        _sprites.ContainsKey((form, true, PokemonAppearanceRules002.IsShiny(member) == true));

    public (BattleFormRule Rule, bool Shiny)? DeveloperSetup() => Rules.FirstOrDefault() is { } rule
        ? (rule, NeedsShinySetup(rule)) : null;

    public bool NeedsShinySetup(BattleFormRule rule) => !_sprites.ContainsKey((rule.FormSpecies, true, false));

    public BattleSpriteTexture? Sprite(SpeciesId species, bool player, bool shiny) =>
        _sprites.GetValueOrDefault((species, player, shiny));

    private bool Register(SpeciesId species, bool player, bool shiny, string name)
    {
        string resource = Directory + name;
        if (GodotBattleSpriteCatalog.LoadFrame(resource) is not { } texture) return false;
        _sprites.Add((species, player, shiny), new(texture, resource));
        return true;
    }
}

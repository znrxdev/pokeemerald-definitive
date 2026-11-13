using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed record SummaryMoveText005(int Id, string Name, string Description,
    string ContestCategory, string ContestEffect, string ContestDescription, int Appeal, int Jam);
public sealed record SummaryAbilityText005(int Id, string Name, string Description);
public sealed record SummaryNatureText005(int Id, string Name, string Up, string Down);
public sealed record SummaryMoveView005(int Id, string Name, string Description, byte Pp, byte MaxPp,
    PokemonType Type, int Power, int Accuracy, string Category, string ContestCategory,
    string ContestDescription, int Appeal, int Jam);

/// <summary>Read-only source Summary data. It never rolls identity, heals, or creates acquisition data.</summary>
public sealed record CampaignPokemonSummary005(
    PartyPokemon Member, int Page, int? SelectedMove, int? SwapFrom,
    string DisplayName, string SpeciesName, int? HoennDex, BattleDisplayGender001 Gender,
    SummaryNatureText005 Nature, SummaryAbilityText005 Ability,
    IReadOnlyList<PokemonType> Types, IReadOnlyList<SummaryMoveView005> Moves,
    DerivedStats Stats, BattleExperienceView001 Experience, int ExperiencePixels,
    bool? Shiny, bool OwnerMatches, string? MetLocation, string MemoTemplate)
{
    public bool AcquisitionKnown => Member.Origin005 is not null;
    public bool CanRename { get; init; }
    public SummaryMoveView005? LearningMove { get; init; }
    public bool LockedMoves { get; init; }
    public static SummaryMoveView005 MoveView005(MoveId id)
    {
        var text=CampaignSummaryMetadata005.Instance.Move((int)id);
        if(MoveCatalog.TryGet(id,out var rules))
            return new((int)id,text.Name,text.Description,rules.Pp,rules.Pp,rules.Type,rules.Power,rules.Accuracy,
                rules.Category.ToString(),text.ContestCategory,text.ContestDescription,text.Appeal,text.Jam);
        // Describing an original reminder does not make its Battle mechanic executable.
        var source=MoveCatalog.GetMetadata((ushort)id);
        string category=source.Category switch
        {
            "DAMAGE_CATEGORY_PHYSICAL"=>"Physical", "DAMAGE_CATEGORY_SPECIAL"=>"Special",
            "DAMAGE_CATEGORY_STATUS"=>"Status", _=>throw new InvalidDataException("Unknown source move category.")
        };
        return new((int)id,text.Name,text.Description,source.Pp,source.Pp,SourcePokemonData.ParseType(source.Type),
            source.Power,source.Accuracy,category,text.ContestCategory,text.ContestDescription,text.Appeal,text.Jam);
    }

    public static CampaignPokemonSummary005 Create(PartyPokemon member, int page, int? selectedMove,
        int? swapFrom, PlayerTrainerIdentity001? owner, string? ownerName, PlayerAvatar avatar)
    {
        member.Validate();
        if (page is < 0 or > 3 || selectedMove is < 0 or > 4 ||
            swapFrom is not null && (selectedMove is null || swapFrom < 0 || swapFrom >= member.Moves.Count))
            throw new ArgumentOutOfRangeException(nameof(page), "Invalid original Summary navigation state.");

        var species = SpeciesCatalog.Get(member.Pokemon.Species);
        var metadata = CampaignSummaryMetadata005.Instance;
        var nature = metadata.Nature(member.Pokemon.Nature);
        var ability = metadata.Ability(member.Pokemon.AbilityId);
        var experience = BattleExperienceView001.From(member.Pokemon);
        uint gained = experience.Total - experience.LevelStart;
        int pixels = experience.AtLevelCap ? 0 : checked((int)((ulong)gained * 64 /
            (experience.NextLevelStart - experience.LevelStart)));
        if (!experience.AtLevelCap && gained != 0 && pixels == 0) pixels = 1;
        var origin = member.Origin005;
        bool ownerMatches = origin is not null && owner is not null && member.OriginalTrainerId is { } id &&
            (id & 0xFFFF) == (owner.OriginalTrainerId & 0xFFFF) &&
            origin.TrainerGender == (byte)avatar && origin.TrainerName == ownerName;
        string? location = origin is null ? null : metadata.Location(origin.MetLocationId);
        string memo = origin is null ? "MISSING_IN_LEGACY_SAVE" :
            ownerMatches ? location is null ? "gText_XNatureMetSomewhereAt" : "gText_XNatureMetAtYZ" :
            origin.MetGameVersion is > 0 and <= 5 && location is not null
                ? "gText_XNatureProbablyMetAt" : "gText_XNatureObtainedInTrade";
        bool? shiny = origin is null || member.OriginalTrainerId is null ? null :
            (((member.Personality >> 16) ^ (member.Personality & 0xFFFF) ^
               (member.OriginalTrainerId.Value >> 16) ^ (member.OriginalTrainerId.Value & 0xFFFF)) < 8)
            ^ origin.ShinyModifier;

        var moves = member.Moves.Select(move =>
        {
            var rules = MoveCatalog.Get((MoveId)move.MoveId);
            var text = metadata.Move(move.MoveId);
            return new SummaryMoveView005(move.MoveId, text.Name, text.Description, move.CurrentPp, move.MaxPp,
                rules.Type, rules.Power, rules.Accuracy, rules.Category.ToString(), text.ContestCategory,
                text.ContestDescription, text.Appeal, text.Jam);
        }).ToArray();
        return new(member with { Moves = Array.AsReadOnly(member.Moves.ToArray()) }, page, selectedMove, swapFrom,
            member.Nickname ?? species.Name, species.Name, metadata.Dex(species.Identifier),
            BattleCardData001.Gender(member.Personality, species.GenderRatio), nature, ability,
            species.Types, Array.AsReadOnly(moves), member.Pokemon.CalculateStats(), experience,
            Math.Clamp(pixels, 0, 64), shiny, ownerMatches, location, memo)
        {
            // ShouldShowRename compares the complete OTID, unlike the memo's low16/name/gender rule.
            CanRename = owner is not null && member.OriginalTrainerId == owner.OriginalTrainerId
        };
    }
}

/// <summary>Projected UI strings and Contest facts, with native ids and effective config recorded in the import receipt.</summary>
public sealed class CampaignSummaryMetadata005
{
    public static CampaignSummaryMetadata005 Instance { get; } = new();
    private readonly Dictionary<int, SummaryMoveText005> _moves;
    private readonly Dictionary<int, SummaryAbilityText005> _abilities;
    private readonly Dictionary<int, SummaryNatureText005> _natures;
    private readonly Dictionary<int, string?> _locations;
    private readonly Dictionary<string, ushort> _locationIds;
    private readonly Dictionary<string, int> _dex;
    private readonly Dictionary<string, string> _text;
    public int MoveCount => _moves.Count;

    private CampaignSummaryMetadata005()
    {
        using var stream = typeof(CampaignSummaryMetadata005).Assembly.GetManifestResourceStream(
            "Emerald.Application.Data.summary-metadata-005.json")
            ?? throw new InvalidDataException("Original Summary metadata is absent.");
        var data = JsonSerializer.Deserialize<Document>(stream) ?? throw new InvalidDataException("Empty Summary metadata.");
        if (data.SchemaVersion != 1 || data.GameVersion != 3 || data.ShinyOdds != 8 ||
            data.Issues.Length != 0 || data.Natures.Length != 25 || data.Moves.Length != 839 ||
            data.Configuration.GetValueOrDefault("P_SUMMARY_SCREEN_IV_EV_INFO") != 0 ||
            data.Configuration.GetValueOrDefault("P_SHOW_TERA_TYPE") != 7) // native GEN_8 enum value
            throw new InvalidDataException("Summary metadata/configuration differs from the implemented contract.");
        _moves = data.Moves.ToDictionary(move => move.Id);
        _abilities = data.Abilities.ToDictionary(ability => ability.Id);
        _natures = data.Natures.ToDictionary(nature => nature.Id);
        _locations = data.MapSections.ToDictionary(location => location.Id, location => location.Name);
        _locationIds = data.MapSections.ToDictionary(location => location.Identifier, location => checked((ushort)location.Id),
            StringComparer.Ordinal);
        _dex = data.HoennDex;
        _text = data.Text;
    }

    public SummaryMoveText005 Move(int id) => _moves.TryGetValue(id, out var move) ? move :
        throw new NotSupportedException($"Original Summary text is not projected for move {id}.");
    public SummaryAbilityText005 Ability(int id) => _abilities.TryGetValue(id, out var ability) ? ability :
        throw new NotSupportedException($"Original Summary text is not projected for ability {id}.");
    public SummaryNatureText005 Nature(NatureId id) => _natures[checked((int)id)];
    public string? Location(int id) => _locations.GetValueOrDefault(id);
    internal ushort? LocationId(WorldMap? map)
    {
        if (map is null) return null;
        using var header = JsonDocument.Parse(map.OriginalHeaderJson);
        return header.RootElement.TryGetProperty("region_map_section", out var section) &&
               section.GetString() is { } symbol && _locationIds.TryGetValue(symbol, out ushort id)
            ? id : null;
    }
    public int? Dex(string identifier) => _dex.TryGetValue(identifier.Replace("SPECIES_", "", StringComparison.Ordinal), out var number)
        ? number : null;
    public string Text(string key) => _text.TryGetValue(key, out var text) ? text :
        throw new NotSupportedException("Original Summary text is absent: " + key);

    private sealed record LocationRow(int Id, string Identifier, string? Name);
    private sealed class Document
    {
        public int SchemaVersion { get; init; }
        public int GameVersion { get; init; }
        public int ShinyOdds { get; init; }
        public SummaryMoveText005[] Moves { get; init; } = [];
        public SummaryAbilityText005[] Abilities { get; init; } = [];
        public SummaryNatureText005[] Natures { get; init; } = [];
        public LocationRow[] MapSections { get; init; } = [];
        public Dictionary<string, int> HoennDex { get; init; } = [];
        public Dictionary<string, int> Configuration { get; init; } = [];
        public Dictionary<string, string> Text { get; init; } = [];
        public JsonElement[] Issues { get; init; } = [];
    }
}

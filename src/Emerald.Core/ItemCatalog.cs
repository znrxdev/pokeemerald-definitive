using System.Text.Json;

namespace Emerald.Core;

/// <summary>Small save-facing inventory boundary for source-confirmed story rewards.</summary>
public enum ItemId : ushort
{
    PrettyFeather = 156,
    Manectite = 321,
    MysticWater = 427,
    PoisonBarb = 432,
    BrightPowder = 459,
    MentalHerb = 464,
    PowerHerb = 480,
    PechaBerry = 516,
    LoadedDice = 762,
    SafetyGoggles = 504,
    HeavyDutyBoots = 510,
    ProtectivePads = 507,
    WhiteHerb = 460,
    ExpShare = 461,
    AdrenalineOrb = 505,
    QuickClaw = 462,
    ClearAmulet = 759,
    CovertCloak = 761,
    // Mirrors include/constants/items.h (ITEM_POKE_BALL = 1).
    PokeBall = 1,
    // Mirrors include/constants/items.h (ITEM_GREAT_BALL = 2).
    GreatBall = 2,
    // Mirrors include/constants/items.h (ITEM_ULTRA_BALL = 3).
    UltraBall = 3,
    // Mirrors include/constants/items.h (ITEM_MASTER_BALL = 4).
    MasterBall = 4,
    PremierBall = 5,
    // Mirrors include/constants/items.h (ITEM_PARALYZE_HEAL = 44).
    ParalyzeHeal = 44,
    Antidote = 43,
    Awakening = 47,
    // Mirrors include/constants/items.h (ITEM_FULL_HEAL = 48).
    FullHeal = 48,
    Ether = 49,
    MaxEther = 50,
    Elixir = 51,
    MaxElixir = 52,
    // Mirrors include/constants/items.h (ITEM_ESCAPE_ROPE = 120).
    EscapeRope = 120,
    // Mirrors include/constants/items.h (ITEM_THUNDER_STONE = 213).
    ThunderStone = 213,
    // Mirrors include/constants/items.h (ITEM_REPEAT_BALL = 13).
    RepeatBall = 13,
    Potion = 28,
    SuperPotion = 29,
    Repel = 114,
    XAttack = 121,
    XDefense = 122,
    XSpeed = 125,
    OrangeMail = 199,
    // Mirrors include/constants/items.h (ITEM_REVIVE = 33).
    Revive = 33,
    RareCandy = 102,
    // Mirrors include/constants/items.h (ITEM_ORAN_BERRY = 520).
    CheriBerry = 514,
    OranBerry = 520,
    SitrusBerry = 523,
    MegaRing = 703,
    WailmerPail = 720,
    // Mirrors ITEM_BIG_ROOT; affects health restored by drain moves.
    BigRoot = 491,
    // Mirrors include/constants/items.h (ITEM_TM39 / ITEM_TM_ROCK_TOMB = 620).
    RockTombTm = 620,
    // ITEM_TM_SECRET_POWER is TM43, immediately after TM39.
    SecretPowerTm = 624,
    SteelWingTm = 628,
    // Mirrors ITEM_TM_SHOCK_WAVE (TM34) from include/constants/items.h.
    ShockWaveTm = 615,
    // Mirrors ITEM_TM24 / ITEM_TM_THUNDERBOLT from include/constants/items.h.
    ThunderboltTm = 605,
    // Mirrors include/constants/items.h (ITEM_POKEBLOCK_CASE = 722).
    PokeblockCase = 722,
    Letter = 732,
    // Mirrors include/constants/items.h (ITEM_DOWSING_MACHINE = 712).
    DowsingMachine = 712,
    DevonParts = 733,
    BasementKey = 736
}

public sealed record ValidatedItemMetadata(
    ushort Id, string Identifier, string Name, uint Price,
    string? Pocket, string? UseType, string? BattleUsage, string Source)
{
    public string? Description { get; init; }
    public bool OrdinaryTransferReviewed { get; init; }
}

/// <summary>Source-backed item parameters. Effects remain owned by the
/// production item-use services and are not inferred from imported metadata.</summary>
public static class ItemCatalog
{
    // Los objetos exclusivos de campo quedan fuera del enum que Battle usa como universo de objetos.
    public const ItemId MachBike = (ItemId)707;
    public const ItemId AcroBike = (ItemId)708;

    private static readonly Dictionary<string, ItemId> CampaignItems = new(StringComparer.Ordinal)
    {
        ["TM08"] = MachineCatalog.BulkUpTm,
        ["TM36"] = MachineCatalog.SludgeBombTm,
        ["HM01"] = MachineCatalog.CutHm,
        ["HM05"] = MachineCatalog.FlashHm,
        ["OLDROD"] = (ItemId)709,
        ["MACHBIKE"] = MachBike,
        ["ACROBIKE"] = AcroBike
    };
    public static IReadOnlyList<ItemId> DefinedItems { get; } =
        Array.AsReadOnly(Enum.GetValues<ItemId>().Concat(CampaignItems.Values).Order().ToArray());

    public static bool IsDefined(ItemId item) => Enum.IsDefined(item) || CampaignItems.ContainsValue(item);

    private const string ResourceName = "Emerald.Core.Data.items-metadata.json";
    private static readonly IReadOnlyDictionary<ushort, ValidatedItemMetadata> Entries = Load();
    public static IReadOnlyDictionary<ushort, ValidatedItemMetadata> ValidatedMetadata => Entries;
    public static bool TryGet(ushort id, out ValidatedItemMetadata metadata) => Entries.TryGetValue(id, out metadata!);
    public static ValidatedItemMetadata Get(ushort id) => Entries.TryGetValue(id, out var item)
        ? item
        : throw new KeyNotFoundException($"Item {id} is not in the generated safe catalog.");

    /// <summary>
    /// Resolves a source identifier to the small executable item identity
    /// boundary. The generated catalog is deliberately larger than the
    /// runtime enum, so metadata-only items fail closed instead of being
    /// silently treated as executable. A runtime enum entry may predate the
    /// generated metadata slice; that is still a valid identity join.
    /// </summary>
    public static bool TryResolveRuntimeId(string identifier, out ItemId item)
    {
        item = default;
        if (string.IsNullOrWhiteSpace(identifier)) return false;

        var normalized = NormalizeIdentifier(identifier) switch
        {
            "HMCUT" => "HM01",
            "HMFLASH" => "HM05",
            "TMBULKUP" => "TM08",
            "TMSLUDGEBOMB" => "TM36",
            "TM34" or "TMSHOCKWAVE" => nameof(ItemId.ShockWaveTm).ToUpperInvariant(),
            "TM47" or "TMSTEELWING" => nameof(ItemId.SteelWingTm).ToUpperInvariant(),
            "TM39" or "TMROCKTOMB" => nameof(ItemId.RockTombTm).ToUpperInvariant(),
            var name => name
        };
        if (CampaignItems.TryGetValue(normalized, out item)) return true;
        foreach (var candidate in Enum.GetValues<ItemId>())
        {
            if (NormalizeIdentifier(candidate.ToString()) != normalized) continue;
            item = candidate;
            return true;
        }

        return false;
    }

    public static ItemId ResolveRuntimeId(string identifier)
        => TryResolveRuntimeId(identifier, out var item)
            ? item
            : throw new NotSupportedException($"Item {identifier} has validated metadata but no executable C# item identity.");

    private static string NormalizeIdentifier(string identifier)
    {
        var normalized = identifier.Trim();
        if (normalized.StartsWith("ITEM_", StringComparison.OrdinalIgnoreCase))
            normalized = normalized[5..];
        return normalized.Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToUpperInvariant();
    }

    private static IReadOnlyDictionary<ushort, ValidatedItemMetadata> Load()
    {
        using var stream = typeof(ItemCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing generated item metadata resource: {ResourceName}");
        var doc = JsonSerializer.Deserialize<Document>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Generated item metadata is empty.");
        return doc.Items.ToDictionary(x => checked((ushort)x.Id), x => new ValidatedItemMetadata(
            checked((ushort)x.Id), x.Identifier, x.Name, checked((uint)x.Price), x.Pocket, x.UseType, x.BattleUsage, x.Source)
        {
            Description = x.Description,
            OrdinaryTransferReviewed = x.OrdinaryTransferReviewed
        });
    }

    private sealed class Document { public List<Item> Items { get; set; } = []; }
    private sealed class Item
    {
        public int Id { get; set; }
        public string Identifier { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Price { get; set; }
        public string? Pocket { get; set; }
        public string? UseType { get; set; }
        public string? BattleUsage { get; set; }
        public string Source { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool OrdinaryTransferReviewed { get; set; }
    }
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Emerald.Core;

/// <summary>Effective ordinary pocket capacities and item classification.</summary>
internal static class BagPocketRules
{
    private sealed record Row(ushort Id, string Pocket);
    private sealed record Profile(int Schema, ushort Maximum, Dictionary<string, int> Capacities,
        string[] SingleStackPockets, Row[] Items, Dictionary<string, string> SourceHashes);

    // Historical wire identifiers used original bytes. New profiles hash ordered ID/pocket pairs.
    // Each profile added rows without changing existing pockets, capacities or limits.
    private const string BaseFingerprint = "54079739468A444165C0C949067B0680740845415B7CABAE98D609AAB404AB80";
    private const string CampaignFingerprint = "33CF600538A9D865733998345C912BDE9CCB30E8A06C9CCA814C95E4A5CCA030";
    private const string ExtendedFingerprint = "7277FBFB60877E01DB97C954D8147278053C380CFBE216CD6BCAF16BAE94A688";
    private const int ExtendedCount = 810;
    private const string MachineFingerprint = "1BE712D9E77D02F24E8E8B3A79F226BF8309F501184A72168ED0EFB5A937597A";
    private const int MachineCount = 812;
    private const string CoastalFingerprint = "61E3F7C0AC281E016A8903CB5DA3F54777A2BCE00D81A75483E9ED32AECE4F89";
    private const int CoastalCount = 814;
    private const string HeldRewardFingerprint = "BFE4CA8D2474C0C285C64B5ED7718664DA68FBB95E541F538A3E53FC7C802F3B";
    private const int HeldRewardCount = 815;
    private const string HallMachineFingerprint = "33B17A9656228A99D4E176819B0BE8AF9ADD448AE7E2F2F900429BAB4FB1C151";
    private const int HallMachineCount = 816;
    private const string DynamoMachineFingerprint = "D57F3A45C4DF21466BB8903356F7F1CFDB191E1F9EB2F308A4BF6C8330D307B7";
    private const int BerryCount = 809;
    private const string BerryFingerprint = "CB73C9E35D6C77F34502BEF306622C78479AE7317FB38855007517A50130C58E";

    private static readonly Profile Data = Load();
    private static readonly Dictionary<ushort, int> Positions = Data.Items
        .Select((row, index) => (row.Id, index)).ToDictionary(pair => pair.Id, pair => pair.index);

    // Keep saves readable by the previous build while every item fits its profile.
    public static string Fingerprint(IEnumerable<ItemId> items) =>
        items.Select(item => Positions[(ushort)item]).DefaultIfEmpty(-1).Max() switch
        {
            >= HallMachineCount => DynamoMachineFingerprint,
            >= HeldRewardCount => HallMachineFingerprint,
            >= CoastalCount => HeldRewardFingerprint,
            >= MachineCount => CoastalFingerprint,
            >= ExtendedCount => MachineFingerprint,
            >= BerryCount => ExtendedFingerprint,
            _ => BerryFingerprint
        };

    public static bool Accepts(InventoryCheckpoint checkpoint)
    {
        int limit = checkpoint.SourcePocketProfile133 switch
        {
            BaseFingerprint => 806,
            CampaignFingerprint => 808,
            BerryFingerprint => BerryCount,
            ExtendedFingerprint => ExtendedCount,
            MachineFingerprint => MachineCount,
            CoastalFingerprint => CoastalCount,
            HeldRewardFingerprint => HeldRewardCount,
            HallMachineFingerprint => HallMachineCount,
            DynamoMachineFingerprint => Data.Items.Length,
            _ => 0
        };
        bool Allowed(ItemId id) => Positions.TryGetValue((ushort)id, out int index) && index < limit;
        return limit > 0 && checkpoint.Items is not null && checkpoint.Items.Keys.All(Allowed) &&
            (checkpoint.SourceStacks008 is null || checkpoint.SourceStacks008.All(row => row is not null && Allowed(row.Item)));
    }

    public static ushort Maximum => Data.Maximum;
    public static int Capacity(string pocket) => Data.Capacities[pocket];
    public static bool SingleStack(string pocket) => Data.SingleStackPockets.Contains(pocket, StringComparer.Ordinal);
    public static string Pocket(ItemId item) => Positions.TryGetValue((ushort)item, out int index)
        ? Data.Items[index].Pocket : throw new NotSupportedException("Source item pocket is not projected: " + (ushort)item);

    private static Profile Load()
    {
        using var stream = typeof(BagPocketRules).Assembly.GetManifestResourceStream("Emerald.Core.Data.bag-pockets.json")
            ?? throw new InvalidDataException("Missing bag profile.");
        var p = JsonSerializer.Deserialize<Profile>(stream) ?? throw new InvalidDataException("Empty bag profile.");
        if (p.Schema != 2 || p.Maximum != 999 || p.Capacities.Count != 5 ||
            p.Capacities.GetValueOrDefault("POCKET_ITEMS") != 30 || p.Capacities.GetValueOrDefault("POCKET_KEY_ITEMS") != 30 ||
            p.Capacities.GetValueOrDefault("POCKET_POKE_BALLS") != 16 || p.Capacities.GetValueOrDefault("POCKET_TM_HM") != 64 ||
            p.Capacities.GetValueOrDefault("POCKET_BERRIES") != 46 ||
            !p.SingleStackPockets.Order().SequenceEqual(new[] { "POCKET_BERRIES", "POCKET_TM_HM" }) ||
            p.SourceHashes.Count != 8 || p.SourceHashes.Values.Any(h => h.Length != 64 || !h.All(char.IsAsciiHexDigit)))
            throw new InvalidDataException("Unreviewed bag profile.");

        // Freeze the original identity ranges independently of formatting or provenance edits.
        string rows = string.Concat(p.Items.Select(row => FormattableString.Invariant($"{row.Id}:{row.Pocket}\n")));
        if (Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rows))) !=
            DynamoMachineFingerprint)
            throw new InvalidDataException("Bag identities changed without a new save profile.");
        return p;
    }
}

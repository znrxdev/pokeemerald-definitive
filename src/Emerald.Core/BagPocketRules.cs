using System.Text.Json;
using System.Security.Cryptography;

namespace Emerald.Core;

/// <summary>Effective ordinary pocket capacities and item classification.</summary>
internal static class BagPocketRules
{
    private sealed record Row(ushort Id, string Pocket);
    private sealed record Profile(int Schema, ushort Maximum, Dictionary<string, int> Capacities, string[] SingleStackPockets, Row[] Items, Dictionary<string, string> SourceHashes);
    private sealed record Extension(int Schema, string BaseSha256, Row[] Items, Dictionary<string, string> SourceHashes);
    private sealed record BerryAlias(int Schema, string ParentFingerprint, Row[] Items, Dictionary<string, string> SourceHashes);
    private static readonly byte[] Bytes = Read();
    private static readonly Profile Data = Load();
    private static readonly byte[] ExtensionBytes = Read("bag-pockets-campaign-002.json");
    private static readonly Extension Additional = LoadExtension();
    private static readonly string BaseFingerprint = Convert.ToHexString(SHA256.HashData(Bytes));
    private static readonly string PreviousFingerprint = Convert.ToHexString(SHA256.HashData([.. Bytes, .. ExtensionBytes]));
    private static readonly byte[] BerryBytes = Read("bag-berry-alias-002.json");
    private static readonly BerryAlias BerryAdditional = LoadBerryAlias();
    private static readonly IReadOnlyDictionary<ushort, string> Pockets = Data.Items.Concat(Additional.Items).Concat(BerryAdditional.Items).ToDictionary(r => r.Id, r => r.Pocket);
    public static string Fingerprint { get; } = Convert.ToHexString(SHA256.HashData([.. Bytes, .. ExtensionBytes, .. BerryBytes]));
    public static bool Accepts(InventoryCheckpoint checkpoint) =>
        checkpoint.SourcePocketProfile133 == Fingerprint ||
        checkpoint.SourcePocketProfile133 == PreviousFingerprint && checkpoint.Items is not null &&
        checkpoint.Items.Keys.Concat(checkpoint.SourceStacks008?.Select(row => row.Item) ?? [])
            .All(item => Data.Items.Concat(Additional.Items).Any(row => row.Id == (ushort)item)) ||
        checkpoint.SourcePocketProfile133 == BaseFingerprint && checkpoint.Items is not null &&
        checkpoint.Items.Keys.Concat(checkpoint.SourceStacks008?.Select(row => row.Item) ?? [])
            .All(item => Data.Items.Any(row => row.Id == (ushort)item));
    public static ushort Maximum => Data.Maximum;
    public static int Capacity(string pocket) => Data.Capacities[pocket];
    public static bool SingleStack(string pocket) => Data.SingleStackPockets.Contains(pocket, StringComparer.Ordinal);
    public static string Pocket(ItemId item) => Pockets.TryGetValue((ushort)item, out var pocket) ? pocket : throw new NotSupportedException("Source item pocket is not projected: " + (ushort)item);
    private static byte[] Read(string name = "bag-pockets-133.json")
    {
        using var stream = typeof(InventoryState).Assembly.GetManifestResourceStream("Emerald.Core.Data." + name) ?? throw new InvalidDataException("Missing source bag profile.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
    private static Extension LoadExtension()
    {
        var extension = JsonSerializer.Deserialize<Extension>(ExtensionBytes) ?? throw new InvalidDataException("Missing campaign bag extension.");
        if (extension.Schema != 1 || extension.BaseSha256 != Convert.ToHexString(SHA256.HashData(Bytes)) ||
            extension.Items.Length != 2 || extension.Items.Any(row => Data.Items.Any(original => original.Id == row.Id)) ||
            !extension.Items.SequenceEqual(new[] { new Row(120, "POCKET_KEY_ITEMS"), new Row(199, "POCKET_ITEMS") }) ||
            extension.SourceHashes.Count != 4 || extension.SourceHashes.Values.Any(hash => hash.Length != 64))
            throw new InvalidDataException("Unreviewed campaign bag extension.");
        return extension;
    }
    private static BerryAlias LoadBerryAlias()
    {
        var alias = JsonSerializer.Deserialize<BerryAlias>(BerryBytes) ?? throw new InvalidDataException("Missing berry item alias contract.");
        if (alias.Schema != 1 || alias.ParentFingerprint != PreviousFingerprint ||
            !alias.Items.SequenceEqual(new[] { new Row(514, "POCKET_BERRIES") }) ||
            alias.Items.Any(row => Data.Items.Concat(Additional.Items).Any(original => original.Id == row.Id)) ||
            alias.SourceHashes.Count != 3 || alias.SourceHashes.Values.Any(h => h.Length != 64))
            throw new InvalidDataException("Unreviewed berry alias compatibility.");
        return alias;
    }
    private static Profile Load()
    {
        var p = JsonSerializer.Deserialize<Profile>(Bytes) ?? throw new InvalidDataException("Empty source bag profile.");
        string[] names = ["POCKET_ITEMS", "POCKET_KEY_ITEMS", "POCKET_POKE_BALLS", "POCKET_TM_HM", "POCKET_BERRIES"];
        if (p.Schema != 1 || p.Maximum != 999 || !p.Capacities.Keys.Order().SequenceEqual(names.Order()) || p.Capacities.Values.Any(c => c <= 0)
            || !p.SingleStackPockets.Order().SequenceEqual(new[] { "POCKET_BERRIES", "POCKET_TM_HM" }) || p.SourceHashes.Count != 4 || p.SourceHashes.Values.Any(h => h.Length != 64)
            || p.Items.Length == 0 || p.Items.Any(r => r.Id == 0 || !p.Capacities.ContainsKey(r.Pocket)) || p.Items.Select(r => r.Id).Distinct().Count() != p.Items.Length)
            throw new InvalidDataException("Unreviewed source bag profile.");
        return p;
    }
}

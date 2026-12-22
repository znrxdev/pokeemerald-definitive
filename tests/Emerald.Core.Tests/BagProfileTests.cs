using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Emerald.Core;

namespace Emerald.Core.Tests;

public sealed class BagProfileTests
{
    private const string HeldReward = "BFE4CA8D2474C0C285C64B5ED7718664DA68FBB95E541F538A3E53FC7C802F3B";
    private const string DynamoMachine = "D57F3A45C4DF21466BB8903356F7F1CFDB191E1F9EB2F308A4BF6C8330D307B7";
    private const string HallMachine = "33B17A9656228A99D4E176819B0BE8AF9ADD448AE7E2F2F900429BAB4FB1C151";
    private const string Coastal = "61E3F7C0AC281E016A8903CB5DA3F54777A2BCE00D81A75483E9ED32AECE4F89";
    private const string Machines = "1BE712D9E77D02F24E8E8B3A79F226BF8309F501184A72168ED0EFB5A937597A";
    private const string Extended = "7277FBFB60877E01DB97C954D8147278053C380CFBE216CD6BCAF16BAE94A688";
    private const string Current = "CB73C9E35D6C77F34502BEF306622C78479AE7317FB38855007517A50130C58E";

    // The first digest is the old wire ID. The second independently pins its original
    // ordered ID-to-pocket pairs as UTF-8 lines with LF terminators.
    [Theory]
    [InlineData("54079739468A444165C0C949067B0680740845415B7CABAE98D609AAB404AB80", 806,
        "E6BE17C892CE99BB59D1F91E2780B8A0EC35E2F673B7F4B656070F7AF5FE5537")]
    [InlineData("33CF600538A9D865733998345C912BDE9CCB30E8A06C9CCA814C95E4A5CCA030", 808,
        "F6802D74B01E7B7EDC796F8B6F0C268F7849C1D60C15165C3345B474D4559D24")]
    [InlineData(Current, 809, "A60C4870E0D39F0C100E03BF320243D7E71337B4E2A7376B4C529B20D6B72841")]
    [InlineData(Extended, 810, Extended)]
    [InlineData(Machines, 812, Machines)]
    [InlineData(Coastal, 814, Coastal)]
    [InlineData(HeldReward, 815, HeldReward)]
    [InlineData(HallMachine, 816, HallMachine)]
    [InlineData(DynamoMachine, 817, DynamoMachine)]
    public void HistoricalProfilesRestoreOnlyTheirExactItemSet(string fingerprint, int count, string digest)
    {
        using var stream = typeof(InventoryState).Assembly.GetManifestResourceStream("Emerald.Core.Data.bag-pockets.json")!;
        using var document = JsonDocument.Parse(stream);
        var rows = document.RootElement.GetProperty("Items").EnumerateArray().ToArray();
        Assert.Equal(817, rows.Length);
        var pairs = new StringBuilder();
        for (int i = 0; i < rows.Length; i++)
        {
            var id = (ItemId)rows[i].GetProperty("Id").GetUInt16();
            var pocket = rows[i].GetProperty("Pocket").GetString()!;
            var checkpoint = new InventoryCheckpoint(30, new() { [id] = 1 }) { SourcePocketProfile133 = fingerprint };
            if (i >= count)
            {
                Assert.Throws<InvalidDataException>(() => InventoryState.FromCheckpoint(checkpoint));
                var physical = checkpoint with { SourceStacks008 = [new(id, 1)] };
                Assert.Throws<InvalidDataException>(() => InventoryState.FromCheckpoint(physical));
                continue;
            }

            var bag = InventoryState.FromCheckpoint(checkpoint);
            Assert.Equal(id, Assert.Single(bag.PocketStacks(pocket)).Item);
            var expected = i switch
            {
                < 809 => Current,
                < 810 => Extended,
                < 812 => Machines,
                < 814 => Coastal,
                < 815 => HeldReward,
                < 816 => HallMachine,
                _ => DynamoMachine
            };
            Assert.Equal(expected, bag.CaptureCheckpoint().SourcePocketProfile133);
            pairs.Append(FormattableString.Invariant($"{(ushort)id}:{pocket}\n"));
        }
        Assert.Equal(digest, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pairs.ToString()))));
        var unknownProfile = new InventoryCheckpoint(30, new()) { SourcePocketProfile133 = new string('0', 64) };
        Assert.Throws<InvalidDataException>(() => InventoryState.FromCheckpoint(unknownProfile));
        var unknown = new InventoryCheckpoint(30, new() { [(ItemId)ushort.MaxValue] = 1 }) { SourcePocketProfile133 = fingerprint };
        Assert.Throws<InvalidDataException>(() => InventoryState.FromCheckpoint(unknown));
    }
}

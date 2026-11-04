using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Emerald.World;

/// <summary>Bounded expansion of the original giveitem / Std_ObtainItem path.
/// Existing message, fanfare, delay, branch and Special execution are reused.</summary>
internal static class SourceGiftItemLowering006
{
    internal static void Lower(string root, string arguments, List<EventOperation> ops)
    {
        var args = arguments.Split(',', StringSplitOptions.TrimEntries);
        if (args.Length is < 1 or > 2 ||
            !ushort.TryParse(args.Length == 1 ? "1" : args[1], out var count) ||
            !((args[0] == "ITEM_POKE_BALL" && count == 5) || (args[0] == "ITEM_POTION" && count == 1)))
            throw new NotSupportedException("Only the reviewed Potion and five-Poké-Ball source gifts are represented.");
        foreach (var (file, hash) in new[]
        {
            ("asm/macros/event.inc", "B4BB97D2841E705DF12A186B20EA15BBA8EEFBA373F2A8AC35B1F995D75D608C"),
            ("data/scripts/obtain_item.inc", "3E2C84FD2771C404934DD7DDA9CDAA0D5DA2743C0C0D219D93FEB6347E600E9C"),
            ("include/constants/items.h", "2D37D71FD294FBFC148CACE384C08CECD23D81C21300D28862176BF9BF75CB56")
        })
            if (Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root, file)))) != hash)
                throw new NotSupportedException("The reviewed gift source changed: " + file);
        if (!Regex.IsMatch(File.ReadAllText(Path.Combine(root, "include/config/overworld.h")),
            @"(?m)^\s*#define\s+OW_SHOW_ITEM_DESCRIPTIONS\s+OW_ITEM_DESCRIPTIONS_OFF\b"))
            throw new NotSupportedException("Source gift descriptions are enabled; their UI must be implemented first.");

        ops.Add(new(EventOpCode.SetVar, "VAR_0x8000", args[0] == "ITEM_POTION" ? 28 : 1));
        ops.Add(new(EventOpCode.SetVar, "VAR_0x8001", count));
        ops.Add(new(EventOpCode.CopyVar, "VAR_0x8006", Target: "VAR_0x8000"));
        ops.Add(new(EventOpCode.Special, "AddSourceGift008"));
        ops.Add(new(EventOpCode.CopyVar, "VAR_0x8007", Target: "VAR_RESULT"));
        int failure = ops.Count;
        ops.Add(new(EventOpCode.BranchIf, "VAR_0x8007", 0));
        ops.Add(new(EventOpCode.PlayFanfare, "MUS_OBTAIN_ITEM"));
        ops.Add(new(EventOpCode.Message, count == 1 ? "gText_ObtainedTheItem" : "gText_ObtainedTheItems", 1));
        ops.Add(new(EventOpCode.Delay, Value: 10));
        ops.Add(new(EventOpCode.WaitFanfare));
        ops.Add(new(EventOpCode.Message, "gText_PutItemInPocket"));
        ops.Add(new(EventOpCode.SetVar, "VAR_RESULT", 1));
        int success = ops.Count;
        ops.Add(new(EventOpCode.Jump));
        ops[failure] = ops[failure] with { Target = ops.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        ops.Add(new(EventOpCode.SetVar, "VAR_RESULT", 0));
        ops[success] = ops[success] with { Argument = ops.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) };
    }
}

using System.Globalization;
using System.Security.Cryptography;

namespace Emerald.World;

/// <summary>Reviewed ordinary item-ball macro, using the shared event executor.
/// TM/HM and Battle Pyramid continuations remain explicitly outside this profile.</summary>
public static class SourceItemBallLowering002
{
    public const string Entry = "Common_EventScript_FindItem";
    public const string PathInSource = "data/scripts/item_ball_scripts.inc";
    public const string SourceHash = "97A2613D9B0572F361889DBFFB3B8404D65AE2A8B4CC68A958DBBD055F633890";
    public static bool AllowsOperation(EventOperation op) =>
        op.Code == EventOpCode.SpecialVar && op.Argument is "SourceItemBallId002" or "SourceItemBallAmount002" or "SourceItemBallSpace002" or "SourceItemBallPocket002" ||
        op.Code == EventOpCode.Special && op.Argument is "BufferSourceItemBall002" or "CommitSourceItemBall002";

    internal static UnifiedSourceProgram Compile(string root)
    {
        foreach (var (file, hash) in new[]
        {
            (PathInSource, SourceHash),
            ("src/item_ball.c", "83C22B2076941D3F7D35D6AC3DD748872744B9531D37AF9A5D31E1407689BF04"),
            ("asm/macros/event.inc", "B4BB97D2841E705DF12A186B20EA15BBA8EEFBA373F2A8AC35B1F995D75D608C"),
            ("data/scripts/obtain_item.inc", "3E2C84FD2771C404934DD7DDA9CDAA0D5DA2743C0C0D219D93FEB6347E600E9C")
        })
            if (Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root, file)))) != hash)
                throw new NotSupportedException("The reviewed item-ball source changed: " + file);
        SourceBerryLowering002.VerifyDescriptionsOff(root);
        var ops = new List<EventOperation>
        {
            new(EventOpCode.LockAll), new(EventOpCode.FacePlayer, Target:"SELECTED"), new(EventOpCode.WaitSe),
            new(EventOpCode.SpecialVar,"SourceItemBallId002",Target:"VAR_RESULT"),
            new(EventOpCode.SpecialVar,"SourceItemBallAmount002",Target:"VAR_0x8009"),
            new(EventOpCode.CopyVar,"VAR_0x8000",Target:"VAR_RESULT"),
            new(EventOpCode.CopyVar,"VAR_0x8001",Target:"VAR_0x8009"),
            new(EventOpCode.CopyVar,"VAR_0x8006",Target:"VAR_0x8000"),
            new(EventOpCode.CopyVar,"VAR_0x8004",Target:"VAR_0x8000"),
            new(EventOpCode.CopyVar,"VAR_0x8005",Target:"VAR_0x8001"),
            new(EventOpCode.SpecialVar,"SourceItemBallSpace002",Target:"VAR_RESULT"),
            new(EventOpCode.CopyVar,"VAR_0x8007",Target:"VAR_RESULT"),
            new(EventOpCode.Special,"BufferSourceItemBall002"),
            new(EventOpCode.SpecialVar,"SourceItemBallPocket002",Target:"VAR_RESULT")
        };
        int noRoom = ops.Count;
        ops.Add(new(EventOpCode.BranchIf,"VAR_0x8007",0));
        ops.Add(new(EventOpCode.PlayFanfare,"MUS_OBTAIN_ITEM"));
        ops.Add(new(EventOpCode.Special,"CommitSourceItemBall002"));
        ops.Add(new(EventOpCode.SetVar,"VAR_0x8008",0)); // BufferTMHMMoveName: ordinary item, not TM/HM.
        int multiple = ops.Count;
        ops.Add(new(EventOpCode.BranchIfNot,"VAR_0x8001",1));
        ops.Add(new(EventOpCode.Message,"gText_PlayerFoundOneItem",1));
        int joinMessage = ops.Count; ops.Add(new(EventOpCode.Jump));
        ops[multiple] = ops[multiple] with { Target=ops.Count.ToString(CultureInfo.InvariantCulture) };
        ops.Add(new(EventOpCode.Message,"gText_PlayerFoundItems",1));
        ops[joinMessage] = ops[joinMessage] with { Argument=ops.Count.ToString(CultureInfo.InvariantCulture) };
        ops.Add(new(EventOpCode.Delay,Value:10));
        ops.Add(new(EventOpCode.WaitFanfare));
        ops.Add(new(EventOpCode.WaitMessagePrinted));
        ops.Add(new(EventOpCode.SetVar,"VAR_RESULT",0)); // ordinary map, outside Battle Pyramid.
        ops.Add(new(EventOpCode.Message,"gText_PutItemInPocket"));
        ops.Add(new(EventOpCode.ReleaseAll)); ops.Add(new(EventOpCode.End));
        ops[noRoom] = ops[noRoom] with { Target=ops.Count.ToString(CultureInfo.InvariantCulture) };
        ops.Add(new(EventOpCode.Message,"gText_ObtainedTheItem"));
        ops.Add(new(EventOpCode.Message,"gText_TooBadBagIsFull"));
        ops.Add(new(EventOpCode.SetVar,"VAR_RESULT",0));
        ops.Add(new(EventOpCode.ReleaseAll)); ops.Add(new(EventOpCode.End));
        return new(Entry,"control-flow",PathInSource,2,SourceHash,ops,[]);
    }
}

using System.Security.Cryptography;

namespace Emerald.World;

/// <summary>The ordinary early-game TV branch outside the player's home.
/// Later broadcast state and the player's movie/news scripts retain their own contracts.</summary>
public static class SourceTelevisionLowering002
{
    public const string Entry = "EventScript_TV";
    public const string PathInSource = "data/scripts/tv.inc";
    public const string SourceHash = "46D34114D80733F70250CC74B52AC266A33F6C5EB13B24A557AACF56953B5C61";

    public static void ValidateContext(WorldState? world)
    {
        if (world is null || world.HasFlag("FLAG_SYS_TV_START") ||
            world.CurrentMap == (world.PlayerGender == 0
                ? "MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_1F" : "MAP_LITTLEROOT_TOWN_MAYS_HOUSE_1F"))
            throw new NotSupportedException("This TV requires the ordinary pre-broadcast context outside the player's home.");
        if (world.GetVar("GAME_STAT_GAME_STAT_WATCHED_TV") is < 0 or > 0xFFFFFF ||
            world.GetVar("VAR_TEMP_3") is < 0 or > 65535)
            throw new InvalidDataException("TV statistic or source scratch variable is invalid.");
    }

    public static bool AllowsOperation(EventOperation operation) =>
        operation.Code == EventOpCode.Special &&
        operation.Argument is "IncrementWatchedTv002" or "GetMomOrDadStringForTVMessage";

    internal static UnifiedSourceProgram Compile(string root)
    {
        foreach (var (path, hash) in new[]
        {
            (PathInSource, SourceHash),
            ("src/tv.c", "B776E416DD5D95EC287CED576F8504EA3E8AB4FFB18BC85B5E4E84145CC0E0D4"),
            ("src/strings.c", "81D68E1ABD6436210AF309BCBFC89F01D8E857E4237D74A90D8E02E949B679DE"),
            ("src/overworld.c", "F48FD4AF5984DF24E545D8FFD40FE27574F383FB987BCF10A71721A672BC2914"),
        })
            if (Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root, path)))) != hash)
                throw new NotSupportedException("The reviewed television source changed: " + path);

        var branch = NativeSourceControlFlowCompiler.Compile("EventScript_MomDadMightLikeThis1", root);
        if (!branch.IsSupported || branch.Operations.Any(operation => operation.Code is
                EventOpCode.Jump or EventOpCode.BranchIf or EventOpCode.BranchIfComparison or EventOpCode.Call))
            throw new NotSupportedException("The ordinary TV branch is no longer linear.");
        // ResetTVShowState only resets temporary broadcast printing state.
        // CheckForPlayersHouseNews returns NONE in this validated map context.
        EventOperation[] prefix = [
            new(EventOpCode.LockAll), new(EventOpCode.Special,"IncrementWatchedTv002"),
            new(EventOpCode.SetVar,"VAR_RESULT",0)
        ];
        return new(Entry,"control-flow-constraints-v2",PathInSource,1,SourceHash,
            prefix.Concat(branch.Operations).ToArray(),[])
            { EntryConditions = new Dictionary<string,int> { ["FLAG_SYS_TV_START"] = 0 } };
    }
}

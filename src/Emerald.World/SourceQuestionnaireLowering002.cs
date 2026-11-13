using System.Security.Cryptography;

namespace Emerald.World;

/// <summary>Preserves the source questionnaire and the selected-object state
/// of a metatile interaction (native slot zero is the player).</summary>
public static class SourceQuestionnaireLowering002
{
    public const string Entry = "EventScript_Questionnaire";
    public const string PathInSource = "data/scripts/questionnaire.inc";
    public const string SourceHash = "BBE18065368DFDB5C0BC6ECFFC56FC9E464912641B58343BFAAC927FE98A6923";

    public static UnifiedSourceProgram Compile(string root)
    {
        var bytes = File.ReadAllBytes(Path.Combine(root,PathInSource));
        if (Convert.ToHexString(SHA256.HashData(bytes)) != SourceHash)
            throw new NotSupportedException("Unreviewed source questionnaire.");
        // ProcessPlayerFieldInput clears gSelectedObjectEvent to zero; the
        // object lookup at this metatile selects no NPC. InitObjectEventsLocal
        // spawns the player before templates. ScrCmd_faceplayer faces that
        // active slot opposite the player's current direction. It is not the
        // clerk queried by the following specialvar.
        string avatar = File.ReadAllText(Path.Combine(root,"src/field_control_avatar.c"));
        string overworld = File.ReadAllText(Path.Combine(root,"src/overworld.c"));
        string command = File.ReadAllText(Path.Combine(root,"src/scrcmd.c"));
        if (!avatar.Contains("gSelectedObjectEvent = 0;",StringComparison.Ordinal) ||
            !overworld.Contains("InitPlayerAvatar(x, y, player->direction, gSaveBlock2Ptr->playerGender);",StringComparison.Ordinal) ||
            !command.Contains("ObjectEventFaceOppositeDirection(&gObjectEvents[gSelectedObjectEvent], GetPlayerFacingDirection());",StringComparison.Ordinal))
            throw new NotSupportedException("Unreviewed metatile selected-object contract.");
        var source = NativeSourceControlFlowCompiler.Compile(Entry,root,timedMovements:true);
        return new(source.Label,"control-flow",source.SourcePath,source.SourceLine,source.SourceSha256,
            source.Operations.Select(op => op.Code == EventOpCode.FacePlayer
                ? op with { Target="PLAYER" } : op).ToArray(),source.UnsupportedCommands);
    }
}

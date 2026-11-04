using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Emerald.World;

public sealed record SourceEventProgram(string Label, string SourcePath, int SourceLine,
    string SourceSha256, IReadOnlyList<EventOperation> Operations,
    IReadOnlyList<string> UnsupportedCommands)
{
    public bool IsSupported => Operations.Count > 0 && UnsupportedCommands.Count == 0;
}

/// <summary>Small source-to-runtime compiler for the deliberately bounded
/// event subset already implemented by EventScriptExecutor. Unsupported source
/// commands are reported and rejected; they are never silently dropped.</summary>
public static class NativeSourceEventCompiler
{
    private static readonly Regex LabelPattern = new("^\\s*(?<label>[A-Za-z0-9_]+):{1,2}", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CommandPattern = new("^\\s*(?<command>[a-z_][a-z0-9_]*)\\b(?<args>.*)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static SourceEventProgram Compile(string label, string? repositoryRoot = null, bool timedMovements = false)
    {
        if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("A source event label is required.", nameof(label));
        var root = SourceTextResolver.FindRepositoryRoot(repositoryRoot ?? Directory.GetCurrentDirectory());
        foreach (var file in NativeSourceMovementCompiler.EnumerateSourceScriptFiles(root))
        {
            var lines = File.ReadAllLines(file);
            var active = false;
            var sourceLine = 0;
            int conditionDepth = 0;
            var operations = new List<EventOperation>();
            var unsupported = new List<string>();
            for (var index = 0; index < lines.Length; index++)
            {
                var line = lines[index];
                if (SourceCampaignServiceLowering001.IsConditionalDirective(line))
                {
                    conditionDepth = Math.Max(0, conditionDepth + SourceCampaignServiceLowering001.ConditionalDepthDelta(line));
                    if (active) unsupported.Add("unresolved_source_condition");
                    continue;
                }
                var labelMatch = LabelPattern.Match(line);
                if (labelMatch.Success)
                {
                    if (active) return Finish(label, root, file, sourceLine, operations, unsupported);
                    active = labelMatch.Groups["label"].Value == label;
                    if (active)
                    {
                        sourceLine = index + 1;
                        if (conditionDepth > 0) unsupported.Add("unresolved_source_condition");
                    }
                    continue;
                }
                if (!active) continue;
                var commandMatch = CommandPattern.Match(line);
                if (!commandMatch.Success) continue;
                var command = commandMatch.Groups["command"].Value;
                var args = commandMatch.Groups["args"].Value.Trim();
                if (command == "end")
                {
                    operations.Add(new(EventOpCode.End));
                    return Finish(label, root, file, sourceLine, operations, unsupported);
                }
                switch (command)
                {
                    case "pokemart": operations.Add(SourceCampaignServiceLowering001.Pokemart(root,args)); break;
                    case "setberrytree":operations.Add(NativeBerryInitializationCompiler.Lower(args,root));break;
                    case "return": operations.Add(new(EventOpCode.Return)); break;
                    case "lockall": operations.Add(new(EventOpCode.LockAll)); break;
                    case "releaseall": operations.Add(new(EventOpCode.ReleaseAll)); break;
                    case "closemessage": operations.Add(new(EventOpCode.CloseMessage)); break;
                    case "setflag" when args.StartsWith("FLAG_",StringComparison.Ordinal):operations.Add(new(EventOpCode.SetFlag,args));break;
                    case "clearflag" when args.StartsWith("FLAG_",StringComparison.Ordinal):operations.Add(new(EventOpCode.ClearFlag,args));break;
                    case "lock": operations.Add(new(EventOpCode.LockAll)); break;
                    case "release": operations.Add(new(EventOpCode.ReleaseAll)); break;
                    case "faceplayer": operations.Add(new(EventOpCode.FacePlayer,Target:"SELECTED")); break;
                    case "msgbox": SourceMessageLowering.Lower(args,operations,unsupported); break;
                    case "waitmovement" when timedMovements:
                        var waitArgs=args.Split(',',StringSplitOptions.TrimEntries);
                        if(waitArgs.Length>1)throw new NotSupportedException("Cross-map waitmovement is unavailable.");
                        operations.Add(new(EventOpCode.WaitMovement,Target:args is "" or "0" or "LOCALID_NONE"?"LAST_MOVED":NormalizeObjectId(args)));break;
                    case "waitmovementall" when timedMovements:operations.Add(new(EventOpCode.WaitMovementAll));break;
                    case "waitmovement":
                        // In Expansion, waitmovement 0 waits for every object
                        // movement installed by the script, not only the
                        // player. Preserve that production distinction.
                        operations.Add(string.Equals(args, "0", StringComparison.Ordinal)
                            ? new(EventOpCode.WaitMovementAll)
                            : new(EventOpCode.WaitMovement, Target: "PLAYER"));
                        break;
                    case "waitstate":
                        operations.Add(new(EventOpCode.WaitState,
                            string.IsNullOrWhiteSpace(args) ? "MAP_TRANSITION" : args.Split(',', StringSplitOptions.TrimEntries)[0]));
                        break;
                    case "playbgm":
                        var bgm = args.Split(',', StringSplitOptions.TrimEntries)[0];
                        if (string.IsNullOrWhiteSpace(bgm)) unsupported.Add(command);
                        else operations.Add(new(EventOpCode.PlayBgm, bgm,args.Split(',',StringSplitOptions.TrimEntries).Skip(1).FirstOrDefault()=="TRUE"?1:0));
                        break;
                    case "savebgm":operations.Add(new(EventOpCode.SaveBgm,args.Trim()));break;
                    case "fadedefaultbgm":operations.Add(new(EventOpCode.FadeDefaultBgm));break;
                    case "fadescreen" when args is "FADE_TO_BLACK" or "FADE_FROM_BLACK":
                        operations.Add(new(EventOpCode.FadeScreen,args));break;
                    case "playse":
                        var effect = args.Split(',', StringSplitOptions.TrimEntries)[0];
                        if (string.IsNullOrWhiteSpace(effect)) unsupported.Add(command);
                        else operations.Add(new(EventOpCode.PlaySe, effect));
                        break;
                    case "waitse" when args.Length == 0: operations.Add(new(EventOpCode.WaitSe)); break;
                    case "waitmoncry" when args.Length == 0: operations.Add(new(EventOpCode.WaitMonCry)); break;
                    case "playmoncry":
                        var cry = args.Split(',', StringSplitOptions.TrimEntries);
                        if (cry.Length == 2 && SourceSoundService.SupportsCry(cry[0], cry[1]))
                            operations.Add(new(EventOpCode.PlayMonCry, cry[0], Argument2: cry[1]));
                        else unsupported.Add(command);
                        break;
                    case "warp" or "warpsilent":
                        var warpArgs = args.Split(',', StringSplitOptions.TrimEntries);
                        if (warpArgs.Length < 3 || !ushort.TryParse(warpArgs[1], out var warpX) || !ushort.TryParse(warpArgs[2], out var warpY))
                            unsupported.Add(command);
                        else operations.Add(new(command == "warp" ? EventOpCode.WarpToPosition : EventOpCode.WarpSilent, $"{warpArgs[0]}:{warpX}:{warpY}"));
                        break;
                    case "opendoor":
                        operations.Add(new(EventOpCode.OpenDoor, args));
                        break;
                    case "closedoor":
                        operations.Add(new(EventOpCode.CloseDoor, args));
                        break;
                    case "waitdooranim":
                        operations.Add(new(EventOpCode.WaitDoorAnimation));
                        break;
                    case "hideplayer":
                        operations.Add(new(EventOpCode.HidePlayer));
                        break;
                    case "showplayer":
                        operations.Add(new(EventOpCode.ShowPlayer));
                        break;
                    case "special":
                        var special = args.Split(',', StringSplitOptions.TrimEntries)[0];
                        if (string.IsNullOrWhiteSpace(special)) unsupported.Add(command);
                        else operations.Add(new(EventOpCode.Special, special));
                        break;
                    case "specialvar":
                        var specialVarArgs = args.Split(',', StringSplitOptions.TrimEntries);
                        if (specialVarArgs.Length != 2 || string.IsNullOrWhiteSpace(specialVarArgs[0]) || string.IsNullOrWhiteSpace(specialVarArgs[1]) ||
                            !specialVarArgs[0].StartsWith("VAR_", StringComparison.Ordinal))
                            unsupported.Add(command);
                        else operations.Add(new(EventOpCode.SpecialVar, specialVarArgs[1], Target: specialVarArgs[0]));
                        break;
                    case "trainerbattle_single":
                        var trainerArgs = args.Split(',', StringSplitOptions.TrimEntries);
                        if (trainerArgs.Length != 3 || trainerArgs.Any(string.IsNullOrWhiteSpace))
                            unsupported.Add(command);
                        else
                            operations.Add(new(EventOpCode.StartTrainerBattle, trainerArgs[0],
                                Target: trainerArgs[1], Argument2: trainerArgs[2]));
                        break;
                    case "setobjectxy" or "setobjectxyperm":
                        var positionArgs = args.Split(',', StringSplitOptions.TrimEntries);
                        if (positionArgs.Length < 3 || !ushort.TryParse(positionArgs[1], out var objectX) ||
                            !ushort.TryParse(positionArgs[2], out var objectY))
                        {
                            unsupported.Add(command);
                            break;
                        }
                        operations.Add(new(command=="setobjectxy"?EventOpCode.SetObjectPosition:EventOpCode.SetObjectPermanentPosition, Target: NormalizeObjectId(positionArgs[0]), Value: objectX, Value2: objectY));
                        break;
                    case "setobjectmovementtype":
                        var movementTypeArgs = args.Split(',', StringSplitOptions.TrimEntries);
                        if (movementTypeArgs.Length < 2 || string.IsNullOrWhiteSpace(movementTypeArgs[0]) || string.IsNullOrWhiteSpace(movementTypeArgs[1]))
                        {
                            unsupported.Add(command);
                            break;
                        }
                        operations.Add(new(EventOpCode.SetObjectMovementType, movementTypeArgs[1], Target: NormalizeObjectId(movementTypeArgs[0])));
                        break;
                    case "addobject":
                        var addObjectArgs = args.Split(',', StringSplitOptions.TrimEntries);
                        if (addObjectArgs.Length != 1 || string.IsNullOrWhiteSpace(addObjectArgs[0]))
                            unsupported.Add(command);
                        else
                            operations.Add(new(EventOpCode.AddObject, Target: NormalizeObjectId(addObjectArgs[0])));
                        break;
                    case "removeobject":
                        var removeObjectArgs = args.Split(',', StringSplitOptions.TrimEntries);
                        if (removeObjectArgs.Length != 1 || string.IsNullOrWhiteSpace(removeObjectArgs[0]))
                            unsupported.Add(command);
                        else
                            operations.Add(new(EventOpCode.RemoveObject, Target: NormalizeObjectId(removeObjectArgs[0])));
                        break;
                    case "setvar":
                        var variableArgs = args.Split(',', StringSplitOptions.TrimEntries);
                        if (variableArgs.Length < 2 || string.IsNullOrWhiteSpace(variableArgs[0]) || string.IsNullOrWhiteSpace(variableArgs[1]))
                            unsupported.Add(command);
                        else if (TryParseSourceInteger(variableArgs[1], out var variableValue))
                            operations.Add(new(EventOpCode.SetVar, variableArgs[0], variableValue));
                        else
                            operations.Add(new(EventOpCode.SetVar, variableArgs[0], Target: NormalizeObjectId(variableArgs[1])));
                        break;
                    case "copyvar":
                        var copyArgs = ParseCopyVarArguments(args);
                        if (copyArgs.Length != 2)
                            unsupported.Add(command);
                        else
                            operations.Add(new(EventOpCode.CopyVar, copyArgs[0], Target: copyArgs[1]));
                        break;
                    case "addvar":
                        var addArgs = args.Split(',', StringSplitOptions.TrimEntries);
                        if (addArgs.Length != 2 || !TryParseSourceInteger(addArgs[1], out var addValue))
                            unsupported.Add(command);
                        else operations.Add(new(EventOpCode.AddVar, addArgs[0], addValue));
                        break;
                    case "subvar":
                        var subArgs = args.Split(',', StringSplitOptions.TrimEntries);
                        if (subArgs.Length != 2 || string.IsNullOrWhiteSpace(subArgs[1]))
                            unsupported.Add(command);
                        else operations.Add(new(EventOpCode.SubVar, subArgs[0], Target: subArgs[1]));
                        break;
                    case "applymovement":
                        var movementArgs = args.Split(',', StringSplitOptions.TrimEntries);
                        if (movementArgs.Length < 2 || string.IsNullOrWhiteSpace(movementArgs[0]))
                        {
                            unsupported.Add(command);
                            break;
                        }
                        if(timedMovements)
                        {
                            if(movementArgs.Length!=2)throw new NotSupportedException("Cross-map applymovement is unavailable.");
                            operations.Add(new(EventOpCode.ApplyMovement,movementArgs[1],Target:NormalizeObjectId(movementArgs[0]),Argument2:TimedMovementProgramCodec.Compile(movementArgs[1],root)));
                            break;
                        }
                        var movement = NativeSourceMovementCompiler.Compile(movementArgs[1], root);
                        if (!movement.IsSupported)
                        {
                            unsupported.AddRange(movement.UnsupportedCommands);
                            break;
                        }
                        foreach (var instruction in movement.Instructions)
                        {
                            if (instruction.Kind == SourceMovementKind.Directional)
                                operations.Add(new(EventOpCode.ApplyMovement, instruction.Direction!.Value.ToString().ToUpperInvariant(), 1,
                                    NormalizeObjectId(movementArgs[0])));
                            else if (instruction.Kind == SourceMovementKind.InPlace)
                                operations.Add(new(EventOpCode.AnimateInPlace, instruction.Direction!.Value.ToString().ToUpperInvariant(), instruction.DurationTicks,
                                    NormalizeObjectId(movementArgs[0])));
                            else if (instruction.Kind == SourceMovementKind.OriginalDirection)
                                operations.Add(new(EventOpCode.Face, "ORIGINAL", Target: NormalizeObjectId(movementArgs[0])));
                            else
                                operations.Add(new(EventOpCode.MovementDelay, Target: NormalizeObjectId(movementArgs[0]), Value: instruction.DurationTicks));
                            // The native scheduler owns one active request per
                            // object. Waiting after each source-authored step
                            // preserves command order while remaining bounded;
                            // waitmovement 0 below still synchronizes multiple
                            // objects at the production script boundary.
                            operations.Add(new(EventOpCode.WaitMovement, Target: NormalizeObjectId(movementArgs[0])));
                        }
                        break;
                    default: unsupported.Add(command); break;
                }
            }
            if (active) return Finish(label, root, file, sourceLine, operations, unsupported);
        }
        throw new FileNotFoundException($"Source event label '{label}' was not found.");
    }

    private static string NormalizeObjectId(string sourceLocalId)
        => string.Equals(sourceLocalId, "LOCALID_PLAYER", StringComparison.Ordinal) ? "PLAYER" : sourceLocalId;

    private static string[] ParseCopyVarArguments(string args)
        => args.Split(',', StringSplitOptions.TrimEntries)
            .SelectMany(part => part.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(token => !token.StartsWith("warn=", StringComparison.OrdinalIgnoreCase))
            .ToArray();

    private static bool TryParseSourceInteger(string text, out int value)
    {
        text = text.Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return int.TryParse(text[2..], System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out value);
        if (string.Equals(text, "TRUE", StringComparison.OrdinalIgnoreCase)) { value = 1; return true; }
        if (string.Equals(text, "FALSE", StringComparison.OrdinalIgnoreCase)) { value = 0; return true; }
        return int.TryParse(text, out value);
    }

    private static SourceEventProgram Finish(string label, string root, string file, int line,
        List<EventOperation> operations, List<string> unsupported)
        => new(label, Path.GetRelativePath(root, file).Replace('\\', '/'), line,
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))), operations.ToArray(), unsupported.Distinct(StringComparer.Ordinal).ToArray());

}

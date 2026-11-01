using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Emerald.World;

public sealed record SourceControlFlowProgram(string Label, string SourcePath, int SourceLine,
    string SourceSha256, IReadOnlyList<EventOperation> Operations,
    IReadOnlyList<string> UnsupportedCommands, int EntryOperationPc)
{
    public bool IsSupported => Operations.Count > 0 && UnsupportedCommands.Count == 0;
}

/// <summary>Compiles a bounded, source-backed control-flow subset. Targets are
/// resolved from real script labels and unresolved/unsupported commands fail closed.</summary>
public static class NativeSourceControlFlowCompiler
{
    private static readonly Regex Label = new("^\\s*(?<name>[A-Za-z0-9_]+):{1,2}", RegexOptions.Compiled);
    private static readonly Regex Command = new("^\\s*(?<name>[a-z_][a-z0-9_]*)\\b(?<args>.*)$", RegexOptions.Compiled);

    private sealed record SourceLine(string Command, string Args, int Line);

    public static SourceControlFlowProgram Compile(string label, string? repositoryRoot = null, bool timedMovements = false)
    {
        var root = SourceTextResolver.FindRepositoryRoot(repositoryRoot ?? Directory.GetCurrentDirectory());
        var allBlocks = new Dictionary<string, List<SourceLine>>(StringComparer.Ordinal);
        string? entryPath = null;
        var entryLine = 0;
        foreach (var path in NativeSourceMovementCompiler.EnumerateSourceScriptFiles(root))
        {
            var blocks = ParseBlocks(File.ReadAllLines(path));
            foreach (var pair in blocks)
            {
                if (allBlocks.ContainsKey(pair.Key))
                    throw new InvalidDataException($"Ambiguous source script label '{pair.Key}' appears in multiple files.");
                allBlocks.Add(pair.Key, pair.Value);
                if (pair.Key == label)
                {
                    entryPath = path;
                    entryLine = pair.Value.FirstOrDefault()?.Line ?? 0;
                }
            }
        }
        if (entryPath is null) throw new FileNotFoundException($"Source control-flow label '{label}' was not found.");
        {
            var reachable = new HashSet<string>(StringComparer.Ordinal);
            var order = new List<string>();
            var pending = new Queue<string>(); pending.Enqueue(label);
            var unsupported = new List<string>();
            while (pending.Count > 0)
            {
                var current = pending.Dequeue();
                if (!reachable.Add(current)) continue;
                order.Add(current);
                if (!allBlocks.TryGetValue(current, out var body)) { unsupported.Add($"missing-label:{current}"); continue; }
                foreach (var line in body)
                {
                    var (target, kind) = TargetOf(line);
                    if (target is not null && (kind is "goto" or "call" or "branch")) pending.Enqueue(target);
                    if (!IsSupportedCommand(line.Command)) unsupported.Add(line.Command);
                }
            }

            var operations = new List<EventOperation>();
            var starts = new Dictionary<string, int>(StringComparer.Ordinal);
            var fixups = new List<(int Pc, string Target, bool Call, string? Variable, int Value, EventOpCode Code)>();
            foreach (var blockName in order)
            {
                starts[blockName] = operations.Count;
                foreach (var line in allBlocks[blockName])
                    Lower(line, operations, fixups, unsupported, root, timedMovements);
            }
            foreach (var fixup in fixups)
            {
                if (!starts.TryGetValue(fixup.Target, out var targetPc)) { unsupported.Add($"missing-label:{fixup.Target}"); continue; }
                var old = operations[fixup.Pc];
                operations[fixup.Pc] = fixup.Code switch
                {
                    EventOpCode.Call => old with { Argument = targetPc.ToString() },
                    EventOpCode.Jump => old with { Argument = targetPc.ToString() },
                    _ => old with { Target = targetPc.ToString() }
                };
            }
            return new(label, Path.GetRelativePath(root, entryPath).Replace('\\', '/'), entryLine,
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(entryPath))), operations,
                unsupported.Distinct(StringComparer.Ordinal).ToArray(), starts[label]);
        }
    }

    private static Dictionary<string, List<SourceLine>> ParseBlocks(string[] lines)
    {
        var result = new Dictionary<string, List<SourceLine>>(StringComparer.Ordinal);
        string? current = null;
        for (var i = 0; i < lines.Length; i++)
        {
            var lm = Label.Match(lines[i]);
            if (lm.Success) { current = lm.Groups["name"].Value; result[current] = []; continue; }
            if (current is null) continue;
            var cm = Command.Match(lines[i]);
            if (cm.Success && !cm.Groups["name"].Value.StartsWith(".", StringComparison.Ordinal))
                result[current].Add(new(cm.Groups["name"].Value, cm.Groups["args"].Value.Trim(), i + 1));
        }
        return result;
    }

    private static (string? Target, string Kind) TargetOf(SourceLine line)
    {
        var p = line.Args.Split(',', StringSplitOptions.TrimEntries);
        return line.Command switch
        {
            "goto" or "call" => (p.LastOrDefault(), line.Command),
            "goto_if_set" or "goto_if_unset" or "goto_if_eq" or "goto_if_ne" or "goto_if_lt" or "goto_if_ge" or "call_if_eq" or "call_if_ne" or "call_if_lt" or "call_if_ge" => (p.LastOrDefault(), "branch"),
            _ => (null, "")
        };
    }

    private static bool IsSupportedCommand(string command) => command switch
    {
        "faceplayer" or "lock" or "lockall" or "release" or "releaseall" or "msgbox" or "message" or "closemessage" or
        "playse" or "playbgm" or "playfanfare" or "waitfanfare" or "special" or "specialvar" or "fadescreen" or "checkplayergender" or "incrementgamestat" or "setvar" or "copyvar" or "setflag" or "clearflag" or "goto" or "call" or "return" or "end" or
        "goto_if_set" or "goto_if_unset" or "goto_if_eq" or "goto_if_ne" or "goto_if_lt" or "goto_if_ge" or "call_if_eq" or "call_if_ne" or "call_if_lt" or "call_if_ge" or "waitmessage" or "waitbuttonpress" or "applymovement" or "waitmovement" or "delay" or "trainerbattle_single" or
        "warp" or "warpsilent" or "opendoor" or "closedoor" or "waitdooranim" or "hideplayer" or "showplayer" or "addobject" or "removeobject" or "waitstate" or "setobjectxy" or "setobjectxyperm" or "setobjectmovementtype" => true,
        _ => false
    };

    private static void Lower(SourceLine line, List<EventOperation> ops,
        List<(int Pc, string Target, bool Call, string? Variable, int Value, EventOpCode Code)> fixups, List<string> unsupported, string root, bool timedMovements)
    {
        var a = line.Args.Split(',', StringSplitOptions.TrimEntries);
        switch (line.Command)
        {
            case "lock" or "lockall": ops.Add(new(EventOpCode.LockAll)); break;
            case "release" or "releaseall": ops.Add(new(EventOpCode.ReleaseAll)); break;
            case "msgbox": SourceMessageLowering.Lower(line.Args,ops,unsupported); break;
            case "message": if (a.Length > 0) ops.Add(new(EventOpCode.Message,a[0])); break;
            case "faceplayer": ops.Add(new(EventOpCode.FacePlayer,Target:"SELECTED")); break;
            case "closemessage": ops.Add(new(EventOpCode.CloseMessage)); break;
            case "playse": ops.Add(new(EventOpCode.PlaySe, a.FirstOrDefault() ?? "")); break;
            case "playbgm": ops.Add(new(EventOpCode.PlayBgm, a.FirstOrDefault() ?? "")); break;
            case "playfanfare": ops.Add(new(EventOpCode.PlayFanfare, a.FirstOrDefault() ?? "")); break;
            case "waitfanfare": ops.Add(new(EventOpCode.WaitFanfare)); break;
            case "special": ops.Add(new(EventOpCode.Special, a.FirstOrDefault() ?? "")); break;
            case "specialvar" when a.Length == 2 && !string.IsNullOrWhiteSpace(a[0]) && a[0].StartsWith("VAR_", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(a[1]):
                ops.Add(new(EventOpCode.SpecialVar, a[1], Target: a[0])); break;
            case "trainerbattle_single" when a.Length == 3 && a.All(value => !string.IsNullOrWhiteSpace(value)):
                ops.Add(new(EventOpCode.StartTrainerBattle, a[0], Target: a[1], Argument2: a[2])); break;
            case "fadescreen": ops.Add(new(EventOpCode.FadeScreen, a.FirstOrDefault() ?? "")); break;
            case "checkplayergender": ops.Add(new(EventOpCode.Special, "CheckPlayerGender")); break;
            case "incrementgamestat" when a.Length >= 1: ops.Add(new(EventOpCode.SetVar, $"GAME_STAT_{a[0]}", 1)); break;
            case "delay" when a.Length >= 1 && int.TryParse(a[0], out var delay): ops.Add(new(EventOpCode.Delay, Value: delay)); break;
            case "waitmovement" when timedMovements:
                if(a.Length>1)throw new NotSupportedException("Cross-map waitmovement is unavailable.");
                ops.Add(new(EventOpCode.WaitMovement,Target:a.Length==0 || a[0] is "0" or "LOCALID_NONE"?"LAST_MOVED":a[0]=="LOCALID_PLAYER"?"PLAYER":a[0]));break;
            case "waitmovementall" when timedMovements:ops.Add(new(EventOpCode.WaitMovementAll));break;
            case "waitmovement": ops.Add(string.Equals(a.FirstOrDefault(), "0", StringComparison.Ordinal)
                ? new(EventOpCode.WaitMovementAll) : new(EventOpCode.WaitMovement, Target: "PLAYER")); break;
            case "waitstate": ops.Add(new(EventOpCode.WaitState, string.IsNullOrWhiteSpace(a.FirstOrDefault()) ? "MAP_TRANSITION" : a[0])); break;
            case "opendoor": ops.Add(new(EventOpCode.OpenDoor, line.Args)); break;
            case "closedoor": ops.Add(new(EventOpCode.CloseDoor, line.Args)); break;
            case "waitdooranim": ops.Add(new(EventOpCode.WaitDoorAnimation)); break;
            case "hideplayer": ops.Add(new(EventOpCode.HidePlayer)); break;
            case "showplayer": ops.Add(new(EventOpCode.ShowPlayer)); break;
            case "addobject" when a.Length >= 1: ops.Add(new(EventOpCode.AddObject, a[0])); break;
            case "removeobject" when a.Length >= 1: ops.Add(new(EventOpCode.RemoveObject, Target: a[0])); break;
            case "setobjectxy" or "setobjectxyperm" when a.Length >= 3 && ushort.TryParse(a[1], out var objectX) && ushort.TryParse(a[2], out var objectY):
                ops.Add(new(EventOpCode.SetObjectPermanentPosition, Target: a[0], Value: objectX, Value2: objectY)); break;
            case "setobjectmovementtype" when a.Length >= 2:
                ops.Add(new(EventOpCode.SetObjectMovementType, a[1], Target: a[0])); break;
            case "warp" or "warpsilent" when a.Length >= 3 && ushort.TryParse(a[1], out var wx) && ushort.TryParse(a[2], out var wy):
                ops.Add(new(line.Command == "warp" ? EventOpCode.WarpToPosition : EventOpCode.WarpSilent, $"{a[0]}:{wx}:{wy}")); break;
            case "applymovement" when a.Length >= 2:
                if(timedMovements)
                {
                    if(a.Length!=2)throw new NotSupportedException("Cross-map applymovement is unavailable.");
                    ops.Add(new(EventOpCode.ApplyMovement,a[1],Target:a[0]=="LOCALID_PLAYER"?"PLAYER":a[0],Argument2:TimedMovementProgramCodec.Compile(a[1],root)));
                    break;
                }
                var movement = NativeSourceMovementCompiler.Compile(a[1], root);
                if (!movement.IsSupported) { unsupported.AddRange(movement.UnsupportedCommands); break; }
                foreach (var instruction in movement.Instructions)
                {
                    var target = string.Equals(a[0], "LOCALID_PLAYER", StringComparison.Ordinal) ? "PLAYER" : a[0];
                    if (instruction.Kind == SourceMovementKind.Directional)
                        ops.Add(new(EventOpCode.ApplyMovement, instruction.Direction!.Value.ToString().ToUpperInvariant(), 1, target));
                    else if (instruction.Kind == SourceMovementKind.InPlace)
                        ops.Add(new(EventOpCode.AnimateInPlace, instruction.Direction!.Value.ToString().ToUpperInvariant(), instruction.DurationTicks, target));
                    else if (instruction.Kind == SourceMovementKind.OriginalDirection)
                        ops.Add(new(EventOpCode.Face, "ORIGINAL", Target: target));
                    else if (instruction.Kind == SourceMovementKind.FacePlayer)
                        ops.Add(new(EventOpCode.FacePlayer, Target: target));
                    else if (instruction.Kind == SourceMovementKind.Visibility)
                        ops.Add(new(EventOpCode.SetObjectHidden, Target: target));
                    else
                        ops.Add(new(EventOpCode.MovementDelay, Target: target, Value: instruction.DurationTicks));
                    if (instruction.Kind != SourceMovementKind.OriginalDirection)
                        ops.Add(new(EventOpCode.WaitMovement, Target: target));
                }
                break;
            // These waits are presentation-boundary acknowledgements.  The
            // deterministic headless executor has no keyboard/dialogue pump,
            // so preserve ordering with one logical tick instead of inventing
            // an audio effect or silently dropping the source command.
            case "waitmessage" or "waitbuttonpress": ops.Add(new(EventOpCode.Delay, Value: 0)); break;
            case "setvar" when a.Length >= 2 && ResolveLiteral(a[1], out var sv): ops.Add(new(EventOpCode.SetVar, a[0], sv)); break;
            case "setvar" when a.Length >= 2 && a[1].StartsWith("LOCALID_", StringComparison.Ordinal):
                // Preserve source object identity for later applymovement/face_player.
                ops.Add(new(EventOpCode.SetVar, a[0], Target: a[1])); break;
            case "copyvar":
                var copyArgs = ParseCopyVarArguments(line.Args);
                if (copyArgs.Length == 2) ops.Add(new(EventOpCode.CopyVar, copyArgs[0], Target: copyArgs[1]));
                else unsupported.Add(line.Command);
                break;
            case "addvar" when a.Length >= 2 && ResolveLiteral(a[1], out var addValue):
                ops.Add(new(EventOpCode.AddVar, a[0], addValue)); break;
            case "subvar" when a.Length >= 2:
                ops.Add(new(EventOpCode.SubVar, a[0], Target: a[1])); break;
            case "setflag" when a.Length >= 1: ops.Add(new(EventOpCode.SetFlag, a[0])); break;
            case "clearflag" when a.Length >= 1: ops.Add(new(EventOpCode.ClearFlag, a[0])); break;
            case "return": ops.Add(new(EventOpCode.Return)); break;
            case "end": ops.Add(new(EventOpCode.End)); break;
            case "goto": fixups.Add((ops.Count, a.Last(), false, null, 0, EventOpCode.Jump)); ops.Add(new(EventOpCode.Jump, "0")); break;
            case "call": fixups.Add((ops.Count, a.Last(), true, null, 0, EventOpCode.Call)); ops.Add(new(EventOpCode.Call, "0")); break;
            case "goto_if_set" or "goto_if_unset" when a.Length >= 2:
                var flagCode = line.Command == "goto_if_set" ? EventOpCode.BranchIfFlagSet : EventOpCode.BranchIfFlagUnset;
                fixups.Add((ops.Count, a[^1], false, a[0], 0, flagCode)); ops.Add(new(flagCode, a[0], Target: "0")); break;
            case "goto_if_eq" or "goto_if_ne" when a.Length >= 3 && ResolveLiteral(a[1], out var v):
                var varCode = line.Command == "goto_if_eq" ? EventOpCode.BranchIf : EventOpCode.BranchIfNot;
                fixups.Add((ops.Count, a[^1], false, a[0], v, varCode)); ops.Add(new(varCode, a[0], v, "0")); break;
            case "goto_if_lt" or "goto_if_ge" when a.Length >= 3 && ResolveLiteral(a[1], out var rangeGotoValue):
                var gotoComparison = line.Command == "goto_if_lt" ? SourceComparisonOperator.LessThan : SourceComparisonOperator.GreaterThanOrEqual;
                ops.Add(new(EventOpCode.Compare, a[0], Target: a[1]));
                fixups.Add((ops.Count, a[^1], false, null, 0, EventOpCode.BranchIfComparison));
                ops.Add(new(EventOpCode.BranchIfComparison, Value: (int)gotoComparison, Target: "0"));
                break;
            case "call_if_eq" or "call_if_ne" when a.Length >= 3:
                if (!ResolveLiteral(a[1], out var callValue)) { unsupported.Add($"literal:{a[1]}"); break; }
                var callComparison = line.Command == "call_if_eq" ? SourceComparisonOperator.Equal : SourceComparisonOperator.NotEqual;
                ops.Add(new(EventOpCode.Compare, a[0], Target: a[1]));
                fixups.Add((ops.Count, a[^1], true, null, 0, EventOpCode.CallIfComparison));
                ops.Add(new(EventOpCode.CallIfComparison, Value: (int)callComparison, Target: "0"));
                break;
            case "call_if_lt" or "call_if_ge" when a.Length >= 3:
                if (!ResolveLiteral(a[1], out var rangeValue)) { unsupported.Add($"literal:{a[1]}"); break; }
                var rangeComparison = line.Command == "call_if_lt" ? SourceComparisonOperator.LessThan : SourceComparisonOperator.GreaterThanOrEqual;
                ops.Add(new(EventOpCode.Compare, a[0], Target: a[1]));
                fixups.Add((ops.Count, a[^1], true, null, 0, EventOpCode.CallIfComparison));
                ops.Add(new(EventOpCode.CallIfComparison, Value: (int)rangeComparison, Target: "0"));
                break;
            default: unsupported.Add(line.Command); break;
        }
    }

    private static bool ResolveLiteral(string token, out int value)
    {
        if (int.TryParse(token, out value)) return true;
        value = token.Trim().ToUpperInvariant() switch
        {
            "MALE" or "FALSE" or "NO" => 0,
            "FEMALE" or "TRUE" or "YES" => 1,
            _ => int.MinValue
        };
        return value != int.MinValue;
    }

    private static string[] ParseCopyVarArguments(string args)
        => args.Split(',', StringSplitOptions.TrimEntries)
            .SelectMany(part => part.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(token => !token.StartsWith("warn=", StringComparison.OrdinalIgnoreCase))
            .ToArray();
}

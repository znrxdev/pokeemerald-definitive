using System.Text.Json;
using System.Text.RegularExpressions;

namespace Emerald.World;

public enum SourceMovementKind : byte { Directional, InPlace, Delay, OriginalDirection, Visibility, FacePlayer, Facing, FacingLock, Jump, Emote, JumpFar, JumpInPlace, LandingEffect }
public readonly record struct SourceMovementInstruction(string Command, Facing? Direction, bool Supported, SourceMovementKind Kind = SourceMovementKind.Directional, int DurationTicks = 1);
public sealed record SourceMovementProgram(string Label, string SourcePath,
    IReadOnlyList<SourceMovementInstruction> Instructions, IReadOnlyList<string> UnsupportedCommands)
{
    public bool IsSupported => Instructions.Count > 0 && UnsupportedCommands.Count == 0;
}
public sealed record SourceMovementExecutionEvidence(string Label, string SourcePath,
    MapPosition Initial, MapPosition Final, IReadOnlyList<string> Phases, bool HostLocked, bool Pass);

/// <summary>Compiles the bounded, source-authored walk subset used by event
/// movement macros. It deliberately rejects animation-only and unknown steps;
/// rejected source syntax is evidence, not an implicit gameplay success.</summary>
public static partial class NativeSourceMovementCompiler
{
    // Movement definitions in the Expansion corpus use both `label:` and
    // `label::` forms; both are authoritative labels, not different scopes.
    private static readonly Regex LabelPattern = new("^\\s*(?<label>[A-Za-z0-9_]+):{1,2}", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CommandPattern = new("^\\s*(?<command>[a-z_][a-z0-9_]*)\\b", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly IReadOnlyDictionary<string, Facing> Directions = new Dictionary<string, Facing>(StringComparer.Ordinal)
    {
        ["walk_up"] = Facing.Up, ["walk_down"] = Facing.Down, ["walk_left"] = Facing.Left, ["walk_right"] = Facing.Right,
        ["walk_slow_up"] = Facing.Up, ["walk_slow_down"] = Facing.Down, ["walk_slow_left"] = Facing.Left, ["walk_slow_right"] = Facing.Right,
        ["walk_fast_up"] = Facing.Up, ["walk_fast_down"] = Facing.Down, ["walk_fast_left"] = Facing.Left, ["walk_fast_right"] = Facing.Right,
        ["walk_faster_up"] = Facing.Up, ["walk_faster_down"] = Facing.Down, ["walk_faster_left"] = Facing.Left, ["walk_faster_right"] = Facing.Right,
        ["walk_in_place_faster_up"] = Facing.Up, ["walk_in_place_faster_down"] = Facing.Down,
        ["walk_in_place_faster_left"] = Facing.Left, ["walk_in_place_faster_right"] = Facing.Right,
        ["walk_in_place_fast_up"] = Facing.Up, ["walk_in_place_fast_down"] = Facing.Down,
        ["walk_in_place_fast_left"] = Facing.Left, ["walk_in_place_fast_right"] = Facing.Right,
        ["walk_in_place_slow_up"] = Facing.Up, ["walk_in_place_slow_down"] = Facing.Down,
        ["walk_in_place_slow_left"] = Facing.Left, ["walk_in_place_slow_right"] = Facing.Right,
        ["walk_in_place_normal_up"] = Facing.Up, ["walk_in_place_normal_down"] = Facing.Down,
        ["walk_in_place_normal_left"] = Facing.Left, ["walk_in_place_normal_right"] = Facing.Right,
        ["walk_in_place_up"] = Facing.Up, ["walk_in_place_down"] = Facing.Down,
        ["walk_in_place_left"] = Facing.Left, ["walk_in_place_right"] = Facing.Right,
        ["face_up"] = Facing.Up, ["face_down"] = Facing.Down, ["face_left"] = Facing.Left, ["face_right"] = Facing.Right
    };

    public static SourceMovementProgram Compile(string label, string? repositoryRoot = null, bool timed = false)
    {
        if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("A source movement label is required.", nameof(label));
        var root = SourceTextResolver.FindRepositoryRoot(repositoryRoot ?? Directory.GetCurrentDirectory());
        foreach (var file in EnumerateSourceScriptFiles(root))
        {
            var active = false;
            var instructions = new List<SourceMovementInstruction>();
            var unsupported = new List<string>();
            foreach (var line in File.ReadLines(file))
            {
                var labelMatch = LabelPattern.Match(line);
                if (labelMatch.Success)
                {
                    if (active) return new SourceMovementProgram(label, Path.GetRelativePath(root, file).Replace('\\', '/'), instructions, unsupported);
                    active = labelMatch.Groups["label"].Value == label;
                    continue;
                }
                if (!active) continue;
                var commandMatch = CommandPattern.Match(line);
                if (!commandMatch.Success) continue;
                var command = commandMatch.Groups["command"].Value;
                if (command == "step_end") return new SourceMovementProgram(label, Path.GetRelativePath(root, file).Replace('\\', '/'), instructions, unsupported);
                if(timed)
                {
                    var instruction=DecodeTimed(command);
                    instructions.Add(instruction);
                    if(!instruction.Supported)unsupported.Add(command);
                    continue;
                }
                if (command == "face_original_direction")
                {
                    instructions.Add(new(command, null, true, SourceMovementKind.OriginalDirection));
                    continue;
                }
                if (command is "jump_right" or "jump_left" or "jump_up" or "jump_down")
                {
                    var direction = command.EndsWith("right", StringComparison.Ordinal) ? Facing.Right :
                        command.EndsWith("left", StringComparison.Ordinal) ? Facing.Left :
                        command.EndsWith("up", StringComparison.Ordinal) ? Facing.Up : Facing.Down;
                    instructions.Add(new(command, direction, true, SourceMovementKind.Directional));
                    continue;
                }
                if (command == "set_invisible")
                {
                    instructions.Add(new(command, null, true, SourceMovementKind.Visibility));
                    continue;
                }
                if (command == "face_player")
                {
                    instructions.Add(new(command, null, true, SourceMovementKind.FacePlayer));
                    continue;
                }
                if (command is "delay_1" or "delay_2" or "delay_4" or "delay_8" or "delay_16")
                    instructions.Add(new(command, null, true, SourceMovementKind.Delay, DelayDuration(command)));
                else if (Directions.TryGetValue(command, out var direction))
                {
                    var kind = command.StartsWith("walk_in_place", StringComparison.Ordinal) ? SourceMovementKind.InPlace : SourceMovementKind.Directional;
                    instructions.Add(new(command, direction, true, kind, kind == SourceMovementKind.InPlace ? InPlaceDuration(command) : 1));
                }
                else { instructions.Add(new(command, null, false)); unsupported.Add(command); }
            }
            if (active) return new SourceMovementProgram(label, Path.GetRelativePath(root, file).Replace('\\', '/'), instructions, unsupported);
        }
        throw new FileNotFoundException($"Source movement label '{label}' was not found.");
    }

    public static SourceMovementInstruction DecodeTimed(string command)
    {
        if(command is "disable_jump_landing_ground_effect" or "enable_jump_landing_ground_effect")
            return new(command,null,true,SourceMovementKind.LandingEffect,1);
        if(command is "jump_in_place_down" or "jump_in_place_up" or "jump_in_place_left" or "jump_in_place_right")
        {
            var facing=command.EndsWith("up",StringComparison.Ordinal)?Facing.Up:command.EndsWith("down",StringComparison.Ordinal)?Facing.Down:command.EndsWith("left",StringComparison.Ordinal)?Facing.Left:Facing.Right;
            return new(command,facing,true,SourceMovementKind.JumpInPlace,16);
        }
        if (command == "nurse_joy_bow") return new(command, Facing.Down, true, SourceMovementKind.InPlace, 50);
        if(command=="emote_exclamation_mark")return new(command,null,true,SourceMovementKind.Emote,1);
        if(command is "set_invisible" or "set_visible")return new(command,null,true,SourceMovementKind.Visibility,1);
        if(command is "jump_2_up" or "jump_2_down" or "jump_2_left" or "jump_2_right")
        {
            var facing=command.EndsWith("up",StringComparison.Ordinal)?Facing.Up:command.EndsWith("down",StringComparison.Ordinal)?Facing.Down:command.EndsWith("left",StringComparison.Ordinal)?Facing.Left:Facing.Right;
            return new(command,facing,true,SourceMovementKind.JumpFar,32);
        }
        if(command is "jump_up" or "jump_down" or "jump_left" or "jump_right")
        {
            var facing=command.EndsWith("up",StringComparison.Ordinal)?Facing.Up:command.EndsWith("down",StringComparison.Ordinal)?Facing.Down:command.EndsWith("left",StringComparison.Ordinal)?Facing.Left:Facing.Right;
            return new(command,facing,true,SourceMovementKind.Jump,SourceMovementRules.NormalJumpTicks);
        }
        if(command is "lock_facing_direction" or "unlock_facing_direction")return new(command,null,true,SourceMovementKind.FacingLock,1);
        if(command=="face_original_direction")return new(command,null,true,SourceMovementKind.OriginalDirection,1);
        if(command=="face_player")return new(command,null,true,SourceMovementKind.FacePlayer,1);
        if(command is "delay_1" or "delay_2" or "delay_4" or "delay_8" or "delay_16")return new(command,null,true,SourceMovementKind.Delay,DelayDuration(command));
        if(!Directions.TryGetValue(command,out var direction))return new(command,null,false);
        if(command.StartsWith("face_",StringComparison.Ordinal))return new(command,direction,true,SourceMovementKind.Facing,1);
        bool inPlace=command.StartsWith("walk_in_place",StringComparison.Ordinal);
        // Las tablas de pasos originales definen normal16, fast8, faster4 y slow31 ticks.
        int duration=inPlace?InPlaceDuration(command):command.StartsWith("walk_slow_",StringComparison.Ordinal)?31:
            command.StartsWith("walk_faster_",StringComparison.Ordinal)?4:command.StartsWith("walk_fast_",StringComparison.Ordinal)?8:16;
        return new(command,direction,true,inPlace?SourceMovementKind.InPlace:SourceMovementKind.Directional,duration);
    }

    private static int InPlaceDuration(string command) =>
        command.Contains("_slow_", StringComparison.Ordinal) ? 31 :
        command.Contains("_normal_", StringComparison.Ordinal) ? 16 :
        command.Contains("_fast_", StringComparison.Ordinal) ? 8 : 4;

    private static int DelayDuration(string command) => command switch
    {
        "delay_1" => 1, "delay_2" => 2, "delay_4" => 4, "delay_8" => 8, "delay_16" => 16,
        _ => throw new ArgumentOutOfRangeException(nameof(command))
    };

    internal static IEnumerable<string> EnumerateSourceScriptFiles(string root)
    {
        var shared=Path.Combine(root,"data","event_scripts.s");
        if(File.Exists(shared))yield return shared;
        var scripts = Path.Combine(root, "data", "scripts");
        var maps = Path.Combine(root, "data", "maps");
        if (Directory.Exists(scripts))
            foreach (var file in Directory.EnumerateFiles(scripts, "*.inc", SearchOption.AllDirectories))
                yield return file;
        if (Directory.Exists(maps))
            foreach (var file in Directory.EnumerateFiles(maps, "*.inc", SearchOption.AllDirectories))
                yield return file;
    }

}

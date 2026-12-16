using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Emerald.World;

public static partial class NativeSourceMovementCompiler
{
    internal static EventOperation LowerApply(string[] arguments, string root)
    {
        if (arguments.Length is < 2 or > 3 || string.IsNullOrWhiteSpace(arguments[0]))
            throw new NotSupportedException("Invalid source applymovement operands.");
        string target = Target(arguments[0], arguments.Length == 3 ? arguments[2] : null);
        return new(EventOpCode.ApplyMovement, arguments[1], Target: target, Argument2: CompileTimed(arguments[1], root));
    }

    internal static EventOperation LowerWait(string[] arguments)
    {
        if (arguments.Length > 2) throw new NotSupportedException("Invalid source waitmovement operands.");
        string token = arguments.FirstOrDefault() ?? "";
        if (token is "" or "0" or "LOCALID_NONE") token = "LAST_MOVED";
        return new(EventOpCode.WaitMovement, Target: Target(token, arguments.Length == 2 ? arguments[1] : null));
    }

    private static string Target(string localId, string? map)
    {
        string target = localId == "LOCALID_PLAYER" ? "PLAYER" : localId;
        if (map is null) return target;
        if (!Regex.IsMatch(map, @"\AMAP_[A-Z0-9_]+\z") || map is "MAP_DYNAMIC" or "MAP_UNDEFINED")
            throw new NotSupportedException("Movement requires a concrete source map.");
        return $"{map}:{target}";
    }

    public static string CompileTimed(string label, string root)
    {
        var program = Compile(label, root, timed: true);
        if (!program.IsSupported)
            throw new NotSupportedException("Unsupported movement: " + string.Join(",", program.UnsupportedCommands));
        string path = Path.Combine(root, program.SourcePath);
        string text = File.ReadAllText(path);
        var block = Regex.Match(text, @"(?m)^\s*"+Regex.Escape(label)+@":{1,2}[^\r\n]*\r?\n(?<body>.*?)(?=^\s*[A-Za-z0-9_]+:{1,2}|\z)",RegexOptions.Singleline|RegexOptions.Multiline);
        if (!block.Success || !Regex.IsMatch(block.Groups["body"].Value, @"(?m)^\s*step_end\b"))
            throw new InvalidDataException("Movement requires source step_end: " + label);
        var result = new TimedMovementProgram(label, program.SourcePath,
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), program.Instructions.ToArray());
        return JsonSerializer.Serialize(result);
    }
}

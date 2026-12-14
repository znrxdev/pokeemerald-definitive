using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Emerald.World;

public sealed record TimedMovementProgram(string Label, string SourcePath, string SourceSha256, SourceMovementInstruction[] Instructions)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ConnectedMap { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool EnterDoor { get; init; }

    // Solo para diagnósticos. El reloj y las colisiones operan sobre las instrucciones individuales.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int[]? SegmentLengths { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int InitialDelayCommands { get; init; }

    internal string StepLocation(int index)
    {
        if (index < InitialDelayCommands) return "startDelayTicks";
        if (Instructions[index].Kind == SourceMovementKind.InPlace) return "finishFacing";
        index -= InitialDelayCommands;
        if (SegmentLengths is null)
            return $"steps/{index}";
        int offset = index;
        for (int segment = 0; segment < SegmentLengths.Length; segment++)
        {
            if (offset < SegmentLengths[segment])
                return $"path/{segment}, tile {offset + 1} of {SegmentLengths[segment]} (step {index + 1})";
            offset -= SegmentLengths[segment];
        }
        return $"step {index + 1}";
    }
}
public sealed record TimedMovementPose(string ExecutionId,string Token,string ObjectId,MapFramePoint From,MapFramePoint To,Facing Facing,
    string Command,int ElapsedTicks,int DurationTicks,int OffsetY=0)
{
    public bool LandingEffectDisabled008 {get;init;}
}
public sealed record ScheduledMovementSignal(long Tick,string ExecutionId,string Token,string ObjectId,string Kind,string Command,MapFramePoint Position);

public static class TimedMovementProgramCodec
{
    internal static EventOperation LowerApply(string[] arguments, string root)
    {
        if (arguments.Length is < 2 or > 3 || string.IsNullOrWhiteSpace(arguments[0]))
            throw new NotSupportedException("Invalid source applymovement operands.");
        string target = Target(arguments[0], arguments.Length == 3 ? arguments[2] : null);
        return new(EventOpCode.ApplyMovement, arguments[1], Target: target, Argument2: Compile(arguments[1], root));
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

    public static string Compile(string label,string root)
    {
        var program=NativeSourceMovementCompiler.Compile(label,root,timed:true);
        if(!program.IsSupported)throw new NotSupportedException("Unsupported movement: "+string.Join(",",program.UnsupportedCommands));
        string path=Path.Combine(root,program.SourcePath),text=File.ReadAllText(path);
        var block=Regex.Match(text,@"(?m)^\s*"+Regex.Escape(label)+@":{1,2}[^\r\n]*\r?\n(?<body>.*?)(?=^\s*[A-Za-z0-9_]+:{1,2}|\z)",RegexOptions.Singleline|RegexOptions.Multiline);
        if(!block.Success || !Regex.IsMatch(block.Groups["body"].Value,@"(?m)^\s*step_end\b"))throw new InvalidDataException("Movement requires source step_end: "+label);
        var result=new TimedMovementProgram(label,program.SourcePath,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))),program.Instructions.ToArray());
        return JsonSerializer.Serialize(result);
    }
    public static TimedMovementProgram Read(string json)
    {
        var program = JsonSerializer.Deserialize<TimedMovementProgram>(json)
            ?? throw new InvalidDataException("Empty movement program.");
        Validate(program);
        return program;
    }

    internal static void Validate(TimedMovementProgram program)
    {
        if (string.IsNullOrWhiteSpace(program.Label) || string.IsNullOrWhiteSpace(program.SourcePath) ||
            program.SourceSha256 is not { Length: 64 } || !program.SourceSha256.All(char.IsAsciiHexDigit) ||
            program.Instructions is not { Length: >= 1 and <= 1024 })
            throw new InvalidDataException("Invalid movement provenance or size.");

        if (program.InitialDelayCommands < 0 || program.InitialDelayCommands >= program.Instructions.Length ||
            program.Instructions.Take(program.InitialDelayCommands).Any(step => step.Kind != SourceMovementKind.Delay))
            throw new InvalidDataException("Invalid movement delay.");
        if (program.SegmentLengths is { } lengths)
        {
            // Only travelling steps belong to path segments. A turn can repeat without crossing tiles.
            int walkEnd = program.Instructions.Length;
            while (walkEnd > program.InitialDelayCommands &&
                program.Instructions[walkEnd - 1].Kind == SourceMovementKind.InPlace)
                walkEnd--;
            if (lengths.Length > walkEnd || lengths.Any(count => count <= 0) ||
                lengths.Sum(count => (long)count) != walkEnd - program.InitialDelayCommands)
                throw new InvalidDataException("Movement segments do not match the prepared walk.");
        }

        foreach (var instruction in program.Instructions)
        {
            if (!instruction.Supported || string.IsNullOrEmpty(instruction.Command) ||
                NativeSourceMovementCompiler.DecodeTimed(instruction.Command) != instruction)
                throw new NotSupportedException("Unverified movement instruction: " + instruction.Command);
        }
    }
}

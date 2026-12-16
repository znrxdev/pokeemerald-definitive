using System.Text.Json;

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
    public bool LandingEffectDisabled {get;init;}
}
public sealed record ScheduledMovementSignal(long Tick,string ExecutionId,string Token,string ObjectId,string Kind,string Command,MapFramePoint Position);

public static class TimedMovementProgramCodec
{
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

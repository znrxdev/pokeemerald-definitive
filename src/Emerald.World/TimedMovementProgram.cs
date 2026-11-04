using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Emerald.World;

public sealed record TimedMovementProgram(string Label,string SourcePath,string SourceSha256,SourceMovementInstruction[] Instructions);
public sealed record TimedMovementPose(string ExecutionId,string Token,string ObjectId,MapPosition From,MapPosition To,Facing Facing,
    string Command,int ElapsedTicks,int DurationTicks,int OffsetY=0)
{
    public bool LandingEffectDisabled008 {get;init;}
}
public sealed record ScheduledMovementSignal(long Tick,string ExecutionId,string Token,string ObjectId,string Kind,string Command,MapPosition Position);

public static class TimedMovementProgramCodec
{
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
        var program=JsonSerializer.Deserialize<TimedMovementProgram>(json)??throw new InvalidDataException("Empty movement program.");
        if(string.IsNullOrWhiteSpace(program.Label)||string.IsNullOrWhiteSpace(program.SourcePath)||!Regex.IsMatch(program.SourceSha256,"^[A-Fa-f0-9]{64}$")
            ||program.Instructions.Length is <1 or >1024)throw new InvalidDataException("Invalid movement provenance or size.");
        foreach(var instruction in program.Instructions)
            if(!instruction.Supported||NativeSourceMovementCompiler.DecodeTimed(instruction.Command)!=instruction)
                throw new NotSupportedException("Unverified movement instruction: "+instruction.Command);
        return program;
    }
}

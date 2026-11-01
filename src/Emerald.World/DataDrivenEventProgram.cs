using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Emerald.World;

public sealed record DataDrivenEventProgram(
    int SchemaVersion,
    string Label,
    string Backend,
    string SourcePath,
    int SourceLine,
    string SourceSha256,
    IReadOnlyList<string> UnsupportedCommands,
    IReadOnlyList<DataDrivenEventOperation> Operations)
{
    public bool IsSupported => UnsupportedCommands.Count == 0 && Operations.Count > 0;
}

public sealed record DataDrivenEventOperation(
    EventOpCode Code,
    string Argument = "",
    int Value = 0,
    string Target = "PLAYER",
    int Value2 = 0, string Argument2 = "")
{
    public EventOperation ToRuntime() => new(Code, Argument, Value, Target, Value2, Argument2);
    public static DataDrivenEventOperation FromRuntime(EventOperation operation) =>
        new(operation.Code, operation.Argument, operation.Value, operation.Target, operation.Value2, operation.Argument2);
}

public static class DataDrivenEventProgramCodec
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };
    private static readonly Regex Sha256Pattern = new("^[0-9A-Fa-f]{64}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static DataDrivenEventProgram FromCompiled(UnifiedSourceProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return new(CurrentSchemaVersion, program.Label, program.Backend, program.SourcePath,
            program.SourceLine, program.SourceSha256, program.UnsupportedCommands,
            program.Operations.Select(DataDrivenEventOperation.FromRuntime).ToArray());
    }

    public static UnifiedSourceProgram ToCompiled(DataDrivenEventProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (program.SchemaVersion != CurrentSchemaVersion)
            throw new NotSupportedException($"Unsupported event-content schema {program.SchemaVersion}; expected {CurrentSchemaVersion}.");
        ArgumentNullException.ThrowIfNull(program.UnsupportedCommands);
        ArgumentNullException.ThrowIfNull(program.Operations);
        if (string.IsNullOrWhiteSpace(program.Label) || string.IsNullOrWhiteSpace(program.Backend) || string.IsNullOrWhiteSpace(program.SourcePath) ||
            !Sha256Pattern.IsMatch(program.SourceSha256))
            throw new InvalidDataException("A data-driven event requires label, source path and source hash provenance.");
        if (program.UnsupportedCommands.Count != 0)
            throw new NotSupportedException($"Event '{program.Label}' contains unsupported source commands: {string.Join(", ", program.UnsupportedCommands)}");
        if (program.Operations.Count == 0)
            throw new InvalidDataException($"Event '{program.Label}' contains no executable operations.");
        var operations = new List<EventOperation>(program.Operations.Count);
        foreach (var operation in program.Operations)
        {
            if (operation is null) throw new InvalidDataException($"Event '{program.Label}' contains a null operation.");
            if (!Enum.IsDefined(operation.Code))
                throw new NotSupportedException($"Event '{program.Label}' contains unknown opcode value {(byte)operation.Code}.");
            ValidateOperation(program.Label, operation);
            operations.Add(operation.ToRuntime());
        }
        return new(program.Label, program.Backend, program.SourcePath, program.SourceLine,
            program.SourceSha256, operations, []);
    }

    public static SourceHashVerification VerifySourceHash(DataDrivenEventProgram program, string? repositoryRoot = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        _ = ToCompiled(program);
        var root = SourceTextResolver.FindRepositoryRoot(repositoryRoot ?? Directory.GetCurrentDirectory());
        var path = Path.Combine(root, program.SourcePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path)) return new(program.SourceSha256, null, false);
        var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        return new(program.SourceSha256, actual, string.Equals(program.SourceSha256, actual, StringComparison.OrdinalIgnoreCase));
    }

    private static void ValidateOperation(string label, DataDrivenEventOperation operation)
    {
        var needsArgument = operation.Code is EventOpCode.Special or EventOpCode.SpecialVar or EventOpCode.Message or EventOpCode.SetVar or EventOpCode.CopyVar
            or EventOpCode.SetFlag or EventOpCode.ClearFlag or EventOpCode.GiveItem or EventOpCode.RemoveItem
            or EventOpCode.CheckItem or EventOpCode.Warp or EventOpCode.WarpSilent or EventOpCode.WarpToPosition or EventOpCode.ApplyMovement
            or EventOpCode.AnimateInPlace or EventOpCode.WaitState or EventOpCode.Call or EventOpCode.Jump;
        if (needsArgument && string.IsNullOrWhiteSpace(operation.Argument))
            throw new InvalidDataException($"Event '{label}' has opcode {operation.Code} without its required argument.");
        if (operation.Code == EventOpCode.SpecialVar && (string.IsNullOrWhiteSpace(operation.Target) || string.Equals(operation.Target, "PLAYER", StringComparison.Ordinal) ||
            !operation.Target.StartsWith("VAR_", StringComparison.Ordinal)))
            throw new InvalidDataException($"Event '{label}' has specialvar without a VAR_ destination.");
        if (operation.Code is EventOpCode.Delay or EventOpCode.MovementDelay && operation.Value < 0)
            throw new InvalidDataException($"Event '{label}' has a negative delay.");
        if (operation.Code is EventOpCode.SetObjectPosition or EventOpCode.SetObjectPermanentPosition or EventOpCode.WarpToPosition
            && (operation.Value < 0 || operation.Value2 < 0))
            throw new InvalidDataException($"Event '{label}' has a negative coordinate.");
    }

    public static void Write(string path, UnifiedSourceProgram program)
    {
        var document = FromCompiled(program);
        if (!document.IsSupported)
            throw new NotSupportedException($"Cannot export unsupported event '{document.Label}'.");
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, JsonSerializer.Serialize(document, JsonOptions));
    }

    public static DataDrivenEventProgram Read(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath)) throw new FileNotFoundException("Data-driven event program was not found.", fullPath);
        var document = JsonSerializer.Deserialize<DataDrivenEventProgram>(File.ReadAllText(fullPath), JsonOptions)
            ?? throw new InvalidDataException($"Data-driven event '{fullPath}' is empty.");
        _ = ToCompiled(document); // Validate fail-closed before exposing content.
        return document;
    }

    public static EventScriptExecutor CreateExecutor(string path, string? executionId = null)
    {
        var program = ToCompiled(Read(path));
        return new EventScriptExecutor(program.Operations, executionId ?? $"data:{program.Label}");
    }
}

public sealed record SourceHashVerification(string DeclaredHash, string? ActualHash, bool Matches);

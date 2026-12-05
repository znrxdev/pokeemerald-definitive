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
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string,int>? EntryConditions {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string,int[]>? EntryDomains {get;init;}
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
        return new(program.EntryDomains is not null?4:program.EntryConditions is{Count:>0}?program.Backend=="control-flow-constraints-v2"?3:2:CurrentSchemaVersion, program.Label, program.Backend, program.SourcePath,
            program.SourceLine, program.SourceSha256, program.UnsupportedCommands,
            program.Operations.Select(DataDrivenEventOperation.FromRuntime).ToArray()){EntryConditions=program.EntryConditions,EntryDomains=program.EntryDomains};
    }

    public static UnifiedSourceProgram ToCompiled(DataDrivenEventProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        bool domains=program.SchemaVersion==4&&program.Backend==SourceEntryDomains002.Backend&&program.EntryDomains is{Count:>0}&&program.EntryConditions is null;
        if (program.SchemaVersion != CurrentSchemaVersion && !(program.SchemaVersion==2&&program.Backend=="control-flow-constraints-v1"&&program.EntryConditions is{Count:>0}) && !(program.SchemaVersion==3&&program.Backend=="control-flow-constraints-v2"&&program.EntryConditions is{Count:>0}) && !domains)
            throw new NotSupportedException($"Unsupported event-content schema {program.SchemaVersion}; expected {CurrentSchemaVersion}.");
        if(program.EntryDomains is not null&&!domains)throw new InvalidDataException("Entry domains require their explicit schema4/backend contract.");
        if(domains)SourceEntryDomains002.Validate(program.EntryDomains!);
        if(program.SchemaVersion==1&&program.EntryConditions is not null||program.EntryConditions?.Any(p=>!Regex.IsMatch(p.Key,program.SchemaVersion==3?@"^(VAR|FLAG)_[A-Za-z0-9_]+$":@"^VAR_[A-Za-z0-9_]+$")||p.Value is <0 or >65535||p.Key.StartsWith("FLAG_",StringComparison.Ordinal)&&p.Value>1)==true)throw new InvalidDataException("Invalid constrained event schema/guards.");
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
            var runtime = operation.ToRuntime();
            if (runtime.Code == EventOpCode.StartTrainerBattle)
                TrainerBattleEntry.Validate(runtime, program.Operations.Count);
            operations.Add(runtime);
        }
        return new(program.Label, program.Backend, program.SourcePath, program.SourceLine,
            program.SourceSha256, operations, []){EntryConditions=program.EntryConditions,EntryDomains=program.EntryDomains};
    }

    public static void VerifyEntry(UnifiedSourceProgram program,WorldState? world)
    {
        if(program.EntryConditions is{Count:>0} conditions && (world is null||conditions.Any(p=>Read(p.Key)!=p.Value)))
            throw new NotSupportedException("Source entry conditions not satisfied: "+program.Label);
        if(program.EntryDomains is{Count:>0} domains && (world is null||domains.Any(p=>!p.Value.Contains(Read(p.Key)))))
            throw new NotSupportedException("Source entry domain not satisfied: "+program.Label);
        int Read(string key)=>key.StartsWith("FLAG_",StringComparison.Ordinal)?world!.HasFlag(key)?1:0:world!.GetVar(key);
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
        if (operation.Code == EventOpCode.PlayMonCry && !SourceSoundService.SupportsCry(operation.Argument, operation.Argument2))
            throw new NotSupportedException("Unprojected source cry or mode.");
        if(operation.Code==EventOpCode.SourceNoOp&&operation.Argument is not("TextColorUnused" or "FollowingPokemonDisabled" or "NormalContextRematchScanInactive002" or "SourceItemDescriptionsDisabled002"))throw new InvalidDataException("Unreviewed source no-op.");
        if(operation.Code==EventOpCode.SourceNoOp&&operation.Argument=="NormalContextRematchScanInactive002"&&
            (operation.Value is <0 or >65535||!Regex.IsMatch(operation.Argument2,@"^TRAINER_[A-Z0-9_]+$")))
            throw new InvalidDataException("Invalid normal-context rematch source operand.");
        if (operation.Code == EventOpCode.Message && operation.Value is not (0 or 1))
            throw new InvalidDataException("Invalid source message timing.");
        var needsArgument = operation.Code is EventOpCode.Special or EventOpCode.SpecialVar or EventOpCode.Message or EventOpCode.SetVar or EventOpCode.CopyVar
            or EventOpCode.SetFlag or EventOpCode.ClearFlag or EventOpCode.GiveItem or EventOpCode.RemoveItem
            or EventOpCode.SetDynamicWarp or EventOpCode.SetRespawn or EventOpCode.CheckItem or EventOpCode.Warp or EventOpCode.WarpSilent or EventOpCode.WarpToPosition or EventOpCode.ApplyMovement
            or EventOpCode.AnimateInPlace or EventOpCode.WaitState or EventOpCode.Call or EventOpCode.Jump;
        if (needsArgument && string.IsNullOrWhiteSpace(operation.Argument))
            throw new InvalidDataException($"Event '{label}' has opcode {operation.Code} without its required argument.");
        if (operation.Code == EventOpCode.SpecialVar && (string.IsNullOrWhiteSpace(operation.Target) || string.Equals(operation.Target, "PLAYER", StringComparison.Ordinal) ||
            !operation.Target.StartsWith("VAR_", StringComparison.Ordinal)))
            throw new InvalidDataException($"Event '{label}' has specialvar without a VAR_ destination.");
        if (operation.Code is EventOpCode.Delay or EventOpCode.MovementDelay && operation.Value < 0)
            throw new InvalidDataException($"Event '{label}' has a negative delay.");
        if (operation.Code is EventOpCode.SetObjectPosition or EventOpCode.SetObjectPermanentPosition or EventOpCode.WarpToPosition or EventOpCode.SetDynamicWarp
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

    public static EventScriptExecutor CreateExecutor(string path, string? executionId = null,WorldState? world=null)
    {
        var program = ToCompiled(Read(path));
        VerifyEntry(program,world);
        var executor=new EventScriptExecutor(program.Operations, executionId ?? $"data:{program.Label}");
        if(world is not null)
        {
            foreach(var pair in world.Vars)executor.Context.Vars[pair.Key]=pair.Value;
            foreach(string flag in world.Flags)executor.Context.Flags.Add(flag);
        }
        return executor;
    }
}

public sealed record SourceHashVerification(string DeclaredHash, string? ActualHash, bool Matches);

namespace Emerald.World;

public sealed record WorldAuthoredTrainer(Emerald.Content.NativeTrainerDefinition Definition, string DefeatFlag);

public sealed record NativeTrainerBattleRequest098(string ExecutionId,string TrainerSymbol,string IntroText,string DefeatText,SourceObjectEvent? SourceObject)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool NoIntroContinue131 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public bool AuthoredNoIntro { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public int Instruction { get; init; }
}

public enum NativeTrainerBattleProgress { Pending, Skipped, Won }

/// <summary>Application owns the battle; World suspends the same source opcode until completion.</summary>
public interface INativeTrainerBattleService098
{
    NativeTrainerBattleProgress Update(NativeTrainerBattleRequest098 request);
    void Cancel(string executionId);
}

public static class TrainerBattleEntry
{
    public const int Normal = 0;
    public const int NoIntro = 1;
    public const int WithVictoryScript = 2;
    public const int AuthoredNoIntro = 3;

    public static void Validate(EventOperation operation, int programLength)
    {
        if (string.IsNullOrWhiteSpace(operation.Argument) || string.IsNullOrWhiteSpace(operation.Argument2) ||
            (operation.Value is NoIntro or AuthoredNoIntro ? operation.Target.Length != 0 : string.IsNullOrWhiteSpace(operation.Target)) ||
            (operation.Value switch
            {
                Normal or NoIntro or AuthoredNoIntro => operation.Value2 != 0,
                WithVictoryScript => operation.Value2 < 0 || operation.Value2 >= programLength,
                _ => true
            }))
            throw new InvalidDataException("Invalid trainer battle entry or victory continuation.");
    }
}

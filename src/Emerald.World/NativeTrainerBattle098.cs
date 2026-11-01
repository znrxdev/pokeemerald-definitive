namespace Emerald.World;

public sealed record NativeTrainerBattleRequest098(string ExecutionId,string TrainerSymbol,string IntroText,string DefeatText,SourceObjectEvent? SourceObject)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool NoIntroContinue131 {get;init;}
}
/// <summary>Application owns the battle; World suspends the same source opcode until completion.</summary>
public interface INativeTrainerBattleService098
{
    bool Update(NativeTrainerBattleRequest098 request);
    void Cancel(string executionId);
}

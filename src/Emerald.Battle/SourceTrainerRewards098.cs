using System.Text.Json;
namespace Emerald.Battle;

public sealed record SourceTrainerReward098(string Symbol,ushort TrainerId,ushort DefeatFlagIndex,string ClassSymbol,uint ClassMoney,byte LastLevel,string BattleType,uint NormalSinglePayout)
{
    internal string? ProjectDefeatFlag { get; init; }
    public string DefeatFlag => ProjectDefeatFlag ?? "FLAG_NATIVE_BIT_" + DefeatFlagIndex;
}

/// <summary>Source default moneyMultiplier1 and native flag context. No team generation, AI or money-modifier authority.</summary>
public static class SourceTrainerRewards098
{
    private sealed record Document(int Schema,ushort FlagBase,SourceTrainerReward098[] Records,Dictionary<string,string> SourceHashes);
    private static readonly IReadOnlyDictionary<string,SourceTrainerReward098> Entries=Load();
    private static IReadOnlyDictionary<string,SourceTrainerReward098> Load()
    {
        using var stream=typeof(SourceTrainerRewards098).Assembly.GetManifestResourceStream("Emerald.Battle.Data.trainer-rewards-098.json")??throw new InvalidDataException("Missing trainer reward source profile.");
        var data=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty trainer reward profile.");
        if(data.Schema!=1||data.FlagBase!=0x500||data.Records.Length==0||data.SourceHashes.Count!=6||data.SourceHashes.Values.Any(h=>h.Length!=64)||data.Records.Any(r=>r.DefeatFlagIndex!=data.FlagBase+r.TrainerId||r.LastLevel is <1 or >100||r.NormalSinglePayout!=4u*r.LastLevel*r.ClassMoney))throw new InvalidDataException("Unreviewed trainer reward source data.");
        return data.Records.ToDictionary(r=>r.Symbol,StringComparer.Ordinal);
    }
    public static SourceTrainerReward098 GetNormalSingle(string symbol)
    {
        if (!Entries.TryGetValue(symbol, out var value))
        {
            var profile = ProjectTrainerCatalog.Find(symbol)
                ?? throw new NotSupportedException("Trainer reward source context is unavailable: " + symbol);
            byte level = profile.Members[^1].Level;
            return new(symbol, profile.Id, 0, profile.ClassSymbol, profile.ClassMoney, level,
                "TRAINER_BATTLE_TYPE_SINGLES", 4u * level * profile.ClassMoney) { ProjectDefeatFlag = profile.DefeatFlag };
        }
        if(value.BattleType!="TRAINER_BATTLE_TYPE_SINGLES")throw new NotSupportedException("Trainer payout requires a separately verified battle format: "+value.BattleType);
        return value;
    }
}

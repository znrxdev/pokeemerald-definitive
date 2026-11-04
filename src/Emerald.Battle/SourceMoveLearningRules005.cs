using System.Text.Json;

namespace Emerald.Battle;

/// <summary>CannotForgetMove from the effective source config; independent of the damage generation.</summary>
public static class SourceMoveLearningRules005
{
    private sealed record HiddenMove(int Id,string Identifier);
    private sealed record Rules(int Schema,int Generation,bool CanForgetHiddenMove,HiddenMove[] HiddenMoves,
        Dictionary<string,string> SourceHashes);
    private static readonly Rules Data=Load();
    private static readonly HashSet<MoveId> Hidden=Data.HiddenMoves.Select(move=>(MoveId)move.Id).ToHashSet();

    private static Rules Load()
    {
        using var stream=typeof(SourceMoveLearningRules005).Assembly.GetManifestResourceStream(
            "Emerald.Battle.Data.move-learning-rules-005.json")??throw new InvalidDataException("Move-learning source rules are absent.");
        var data=JsonSerializer.Deserialize<Rules>(stream)??throw new InvalidDataException("Empty move-learning rules.");
        if(data.Schema!=1||data.Generation!=BattleSourceRules.Generation||data.HiddenMoves.Length!=8||
            data.HiddenMoves.Select(move=>move.Id).Distinct().Count()!=8||data.SourceHashes.Count<7||
            data.SourceHashes.Values.Any(hash=>hash.Length!=64))
            throw new InvalidDataException("Unverified move-learning source profile.");
        return data;
    }

    public static bool CanForget(MoveId move)=>Data.CanForgetHiddenMove||!Hidden.Contains(move);
}

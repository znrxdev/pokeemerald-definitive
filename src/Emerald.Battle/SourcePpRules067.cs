using System.Text.Json;
namespace Emerald.Battle;

/// <summary>Ordinary single-battle PP boundary. Ability suppression,
/// reflected/copied moves and multi-turn continuations are not modeled here.</summary>
public static class SourcePpRules067
{
    private sealed record MoveRule(ushort Id,string Target,bool ForcePressure,bool EncoreBanned);
    private sealed record Document(int Schema,ushort PressureAbility,MoveRule[] Moves);
    private static readonly Document Data=Load();
    private static readonly IReadOnlyDictionary<MoveId,MoveRule> Moves=Data.Moves.ToDictionary(m=>(MoveId)m.Id);
    private static Document Load()
    {
        using var stream=typeof(SourcePpRules067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.pp-rules-067.json")??throw new InvalidDataException("Missing PP rules.");
        var doc=JsonSerializer.Deserialize<Document>(stream)??throw new InvalidDataException("Empty PP rules.");
        doc = doc with { Moves = doc.Moves.Concat(SourceMoveSupplement107.Rows.Select(row => new MoveRule(row.Id,row.Target,row.InteractionFlags.Contains("forcePressure"),row.InteractionFlags.Contains("bannedByEncore")))).ToArray() };
        if(doc.Schema!=1||doc.PressureAbility==0||!doc.Moves.Select(m=>(MoveId)m.Id).Order().SequenceEqual(Enum.GetValues<MoveId>().Order()))
            throw new InvalidDataException("Unreviewed PP rules.");
        return doc;
    }
    public static byte Cost(MoveId move,ushort opposingAbility)
    {
        if(move==MoveId.Struggle)return 0;
        var rule=Moves[move];
        bool targetsOpponent=rule.ForcePressure||rule.Target switch
        {
            "TARGET_SELECTED" or "TARGET_BOTH" or "TARGET_ALL_BATTLERS" or "TARGET_FIELD" or "TARGET_FOES_AND_ALLY"=>true,
            // A single-battle ally move falls back to the user, so the foe's
            // Pressure cannot affect its PP. Partner PP rules need doubles review.
            "TARGET_USER" or "TARGET_USER_AND_ALLY" or "TARGET_OPPONENTS_FIELD" or "TARGET_ALLY"=>false,
            _=>throw new NotSupportedException("PP target requires explicit resolution: "+rule.Target)
        };
        return (byte)(targetsOpponent&&opposingAbility==Data.PressureAbility?2:1);
    }
    public static bool EncoreBanned(MoveId move)=>Moves[move].EncoreBanned;
}

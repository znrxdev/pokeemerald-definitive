using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public sealed record MoveEndStat067(int Actor,IReadOnlyList<SecondaryStatResult> Changes);
public static class SourceMoveEndStats067
{
    private sealed record Modifier(string Stat,sbyte Delta);
    private sealed record Row(ushort Id,Modifier[] Changes);
    private sealed record Profile(int Schema,int Generation,Row[] Moves);
    private static readonly IReadOnlyDictionary<MoveId,SecondaryEffectData> Effects=Load();
    private static IReadOnlyDictionary<MoveId,SecondaryEffectData> Load()
    {
        using var stream=typeof(SourceMoveEndStats067).Assembly.GetManifestResourceStream("Emerald.Battle.Data.move-end-stats-067.json")!;
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||d.Moves.Length!=1||d.Moves[0].Id!=(ushort)MoveId.ScaleShot)throw new InvalidDataException("Unreviewed move-end stat profile.");
        return d.Moves.ToDictionary(r=>(MoveId)r.Id,r=>new SecondaryEffectData(SecondaryEffectKind.StatGroup,0,Self:true,Changes:r.Changes.Select(m=>new SecondaryStatModifier(Enum.Parse<Stat>(m.Stat),m.Delta)).ToArray()));
    }
    public static SecondaryEffectData? Effect(MoveId move)=>Effects.GetValueOrDefault(move);
}
public sealed partial class BattleState
{
    private ActionResult CompleteMoveStatPhase067(ActionResult result,bool player)
    {
        if(!result.Executed||!result.Hit||result.Move is not{} move||SourceMoveEndStats067.Effect(move) is not{} effect||result.FixedStrikes is not{Applied:>0})return result;
        int actor=player?_attackerIndex:_defenderIndex;
        if(_participants[actor].Hp==0)return result;
        var stats=ResolveStatEffect(effect,player,0,true);
        return result with{MoveEndStats=new(actor,stats.Changes!)};
    }
}

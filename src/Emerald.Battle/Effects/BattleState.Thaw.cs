using Emerald.Core;
using System.Text.Json;
namespace Emerald.Battle;

public static class SourceThawRules
{
    private sealed record Profile(int Schema,int Generation,ushort[] SelfThawMoves,bool FireDamageThawsTarget,bool SelfThawMovesThawTarget);
    private static readonly HashSet<MoveId> SelfMoves=Load();
    private static HashSet<MoveId> Load()
    {
        using var stream=BattleResources.Open("thaw.json");
        var d=JsonSerializer.Deserialize<Profile>(stream)!;
        if(d.Schema!=1||d.Generation!=9||!d.FireDamageThawsTarget||!d.SelfThawMovesThawTarget||!d.SelfThawMoves.SequenceEqual(new[]{(ushort)MoveId.FlareBlitz}))throw new InvalidDataException("Unreviewed thaw profile.");
        return d.SelfThawMoves.Select(id=>(MoveId)id).ToHashSet();
    }
    public static bool ThawsUser(MoveId move)=>SelfMoves.Contains(move)||SourceMoveSupplement.Flag(move,"thawsUser");
}

public sealed partial class BattleState
{
    private bool ApplyTargetThaw(MoveData move,int actor,int target,bool damageHit)
    {
        var victim=_participants[target];
        if(!damageHit||actor==target||victim.Hp==0||victim.Status.Condition!=PrimaryStatusCondition.Freeze)return false;
        // Fire thaws even if contact has fainted its user. Other reviewed
        // self-thaw moves require the user alive in the native second branch.
        if(move.Type!=PokemonType.Fire&&!(SourceThawRules.ThawsUser(move.Id)&&_participants[actor].Hp>0))return false;
        victim.Status.Clear();return true;
    }
}

using Emerald.Core;
namespace Emerald.Battle;

/// <summary>Synchronizes battle PP without losing a party member's PP-Up capacity.</summary>
public static class MovePpPersistence
{
    public static MoveState[] Update(IReadOnlyList<MoveState> previous,IReadOnlyDictionary<MoveId,byte> current,IReadOnlyList<MoveId>? order=null)
        =>(order??current.Keys.ToArray()).Select(id=>new MoveState((int)id,current[id],
            previous.Any(move=>move.MoveId==(int)id)
                ?previous.First(move=>move.MoveId==(int)id).MaxPp:MoveCatalog.Get(id).Pp)).ToArray();

    public static MoveState[] Learn(IReadOnlyList<MoveState> previous,IEnumerable<MoveId> moves)
        =>moves.Select(move=>
        {
            var old=previous.FirstOrDefault(state=>state.MoveId==(int)move);
            return old.MaxPp>0?old:new MoveState((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp);
        }).ToArray();
}

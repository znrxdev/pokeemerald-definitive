using Emerald.Core;

namespace Emerald.Battle;

public sealed record StockpileEffect067(byte Before, byte After, bool Succeeded, bool Consumed,
    IReadOnlyList<SecondaryStatResult> Changes);

public sealed partial class BattleState
{
    private static void PreflightStockpile067(int actor, MoveId move, IReadOnlyList<BattleParticipant067> members)
    {
        if (move is not (MoveId.Stockpile or MoveId.SpitUp or MoveId.Swallow)) return;
        ushort ability = members[actor].Pokemon.AbilityId;
        bool order = move != MoveId.SpitUp && SourceRecoveryRules067.UnsupportedOrder(ability)
            && (move == MoveId.Swallow || ability != 205);
        if (order || move == MoveId.SpitUp && ability == 185
            || members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == SourceRecoilRules067.Gas))
            throw new NotSupportedException("Stockpile family priority, extra strike or suppression requires source review; no command committed.");
    }

    private ActionResult ExecuteStockpile067(bool player)
    {
        var participant = player ? Acting : Target;
        var state = participant.Volatile;
        byte before = state.Stockpiles;
        if (before == 3)
            return new(true,false,MoveId.Stockpile,null,null,Stockpile:new(before,before,false,false,[]));

        state.Stockpiles++;
        var effect = new SecondaryEffectData(SecondaryEffectKind.StatGroup,0,Self:true,
            Changes:[new(Stat.Defense,1),new(Stat.SpecialDefense,1)]);
        var changes = ResolveStatEffect(effect,player,0,true);
        // Source counts successful positive stat-change operations separately.
        // Simple modifies the stage delta, while the stored counter increments once.
        foreach (var change in changes.Changes!)
        {
            if (change.After <= change.Before) continue;
            if (change.Stat == Stat.Defense) state.StockpileDefense++;
            else state.StockpileSpecialDefense++;
        }
        return new(true,true,MoveId.Stockpile,null,null,SecondaryEffects:[changes],
            Stockpile:new(before,state.Stockpiles,true,false,changes.Changes!));
    }

    private ActionResult ExecuteSwallow067(bool player)
    {
        int actor = player ? _attackerIndex : _defenderIndex;
        var participant = _participants[actor];
        if (participant.Volatile.Stockpiles == 0)
            return new(true,false,MoveId.Swallow,null,null,Stockpile:new(0,0,false,false,[]));

        ushort before = participant.Hp;
        ushort maximum = participant.Pokemon.CalculateStats().Hp;
        ushort amount = (ushort)Math.Max(1,maximum / (1 << (3 - participant.Volatile.Stockpiles)));
        participant.Hp = (ushort)Math.Min(maximum,before + amount);
        ushort restored = (ushort)(participant.Hp - before);
        var recovery = new MoveRecovery067(actor,before,participant.Hp,amount,restored,
            restored == 0 ? "AlreadyAtFullHp" : "Swallow");
        return new(true,restored > 0,MoveId.Swallow,null,null,Recovery:recovery);
    }

    private ActionResult CompleteStockpile067(ActionResult result, bool player)
    {
        if (!result.Executed || result.Move is not (MoveId.SpitUp or MoveId.Swallow)) return result;
        var state = (player ? Acting : Target).Volatile;
        byte before = state.Stockpiles;
        if (before == 0) return result;

        var modifiers = new List<SecondaryStatModifier>();
        if (state.StockpileDefense != 0) modifiers.Add(new(Stat.Defense,(sbyte)-state.StockpileDefense));
        if (state.StockpileSpecialDefense != 0) modifiers.Add(new(Stat.SpecialDefense,(sbyte)-state.StockpileSpecialDefense));
        state.Stockpiles = state.StockpileDefense = state.StockpileSpecialDefense = 0;
        IReadOnlyList<SecondaryStatResult> changes = [];
        if (modifiers.Count > 0)
            changes = ResolveStatEffect(new(SecondaryEffectKind.StatGroup,0,Self:true,Changes:modifiers),
                player,0,true).Changes!;
        return result with { Stockpile = new(before,0,result.Hit,true,changes) };
    }
}

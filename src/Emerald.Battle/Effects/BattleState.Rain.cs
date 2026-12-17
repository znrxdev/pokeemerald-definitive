using Emerald.Core;

namespace Emerald.Battle;

public sealed record RainEndTurn(byte TurnsBefore, byte TurnsAfter, IReadOnlyList<MoveRecovery>? Recoveries);

public sealed partial class BattleState
{
    private const ushort Drizzle = 2;
    private const ushort SwiftSwim = 33;
    private const ushort RainDish = 44;
    public const ushort HydrationAbility = 93;
    private byte _rainTurns;
    public byte RainTurns => _rainTurns;

    internal bool RainAffectsBattle => _rainTurns != 0
        && !_participants.Any(p => p.Hp > 0 && p.Pokemon.AbilityId is 13 or 76); // Cloud Nine / Air Lock.

    internal ushort EffectiveSpeed(bool player) => BattlerSpeed(player ? _attackerIndex : _defenderIndex);

    private void PreflightRain(IReadOnlyList<BattleParticipant> members, bool startsRain)
    {
        if (_rainTurns == 0 && !startsRain) return;
        if (members.Any(p => p.Hp > 0 && (p.Pokemon.AbilityId is 45 or 59 or 70 or 87 or 117
                or 122 or 189 or 190 or 191 or 256 or 281 or 288 or 315
            || (ushort?)p.HeldItem is 447 or 513)))
            throw new NotSupportedException("This weather ability or held item requires its source rain phase; no command committed.");
    }

    private bool TryStartRain()
    {
        if (_rainTurns != 0) return false;
        _rainTurns = 5;
        return true;
    }

    private RainEndTurn? ApplyEndTurnRain(IReadOnlyList<int> order)
    {
        if (_rainTurns == 0) return null;

        byte before = _rainTurns--;
        List<MoveRecovery>? recovery = null;
        if (RainAffectsBattle)
        {
            foreach (int actor in order)
            {
                var participant = _participants[actor];
                if (participant.Hp == 0 || participant.Pokemon.AbilityId != RainDish) continue;
                ushort maximum = participant.Pokemon.CalculateStats().Hp;
                ushort hp = participant.Hp;
                if (hp == maximum) continue;
                ushort amount = (ushort)Math.Max(1, maximum / 16);
                participant.Hp = (ushort)Math.Min(maximum, hp + amount);
                (recovery ??= []).Add(new(actor, hp, participant.Hp, amount,
                    (ushort)(participant.Hp - hp), "RainDish"));
            }
        }
        return new(before, _rainTurns, recovery?.AsReadOnly());
    }
}

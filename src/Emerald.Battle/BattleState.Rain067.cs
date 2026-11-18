using Emerald.Core;

namespace Emerald.Battle;

public sealed record RainEndTurn067(byte TurnsBefore, byte TurnsAfter, IReadOnlyList<MoveRecovery067>? Recoveries);

public sealed partial class BattleState
{
    private const ushort Drizzle067 = 2;
    private const ushort SwiftSwim067 = 33;
    private const ushort RainDish067 = 44;
    public const ushort HydrationAbility067 = 93;
    private byte _rainTurns;
    public byte RainTurns => _rainTurns;

    internal bool RainAffectsBattle067 => _rainTurns != 0
        && !_participants.Any(p => p.Hp > 0 && p.Pokemon.AbilityId is 13 or 76); // Cloud Nine / Air Lock.

    internal ushort EffectiveSpeed067(bool player) => BattlerSpeed(player ? _attackerIndex : _defenderIndex);

    private void PreflightRain067(IReadOnlyList<BattleParticipant067> members, bool startsRain)
    {
        if (_rainTurns == 0 && !startsRain) return;
        if (members.Any(p => p.Hp > 0 && (p.Pokemon.AbilityId is 45 or 59 or 70 or 87 or 117
                or 122 or 189 or 190 or 191 or 256 or 281 or 288 or 315
            || (ushort?)p.HeldItem is 447 or 513)))
            throw new NotSupportedException("This weather ability or held item requires its source rain phase; no command committed.");
    }

    private bool TryStartRain067()
    {
        if (_rainTurns != 0) return false;
        _rainTurns = 5;
        return true;
    }

    private RainEndTurn067? ApplyEndTurnRain067(IReadOnlyList<int> order)
    {
        if (_rainTurns == 0) return null;

        byte before = _rainTurns--;
        List<MoveRecovery067>? recovery = null;
        if (RainAffectsBattle067)
        {
            foreach (int actor in order)
            {
                var participant = _participants[actor];
                if (participant.Hp == 0 || participant.Pokemon.AbilityId != RainDish067) continue;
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

namespace Emerald.Battle;

public static class SourceTruantRules
{
    public const ushort Truant = 54;
    public const ushort VitalSpirit = 72;
}

public sealed partial class BattleState
{
    private bool LoafsAround(int actor)
    {
        var battler = _participants[actor];
        if (battler.Pokemon.AbilityId != SourceTruantRules.Truant) return false;
        bool loaf = battler.Volatile.LoafsOnNextMove;
        battler.Volatile.LoafsOnNextMove = !loaf;
        if (loaf)
        {
            battler.Volatile.Bide = null;
            battler.Volatile.ChargedMove = null;
            battler.Volatile.RolloutHits = 0;
        }
        return loaf;
    }
}

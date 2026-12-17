using Emerald.Core;
namespace Emerald.Battle;

public sealed partial class BattleState
{
    /// <summary>Ordinary voluntary singles boundary. Forced KO replacement never
    /// calls switch-out abilities. Suppression/grounding not represented is rejected.</summary>
    public void ValidateVoluntarySwitch(bool player = true)
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction)
            throw new InvalidOperationException("Switching requires an active command boundary.");
        var actor = _participants[player ? 0 : 1];
        var foe = _participants[player ? 1 : 0];
        if (actor.Hp == 0)
            throw new InvalidOperationException("A fainted member needs a replacement, not a voluntary action.");
        if (RequiredMove(player) is not null)
            throw new InvalidOperationException("The current move must finish before switching.");
        if (_participants.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == 256) || _participants.Any(p => (ushort?)p.HeldItem == 758))
            throw new NotSupportedException("Switch-out ability suppression/shield requires its reviewed phase; no command committed.");
        if ((ushort?)actor.HeldItem is 484 or 497)
            throw new NotSupportedException("Item grounding in switch restrictions is not yet represented.");
        if (BindingBlocksSwitch(actor))
            throw new InvalidOperationException("Binding prevents this voluntary switch.");
        var types = actor.Types;
        // The ability-trap check uses raw Shed Shell, including under Klutz.
        if (types.Contains(PokemonType.Ghost) || (ushort?)actor.HeldItem == 490 || foe.Hp == 0)
            return;
        bool trapped = foe.Pokemon.AbilityId switch
        {
            23 => actor.Pokemon.AbilityId != 23,
            71 => IsGroundedForHazards(actor),
            42 => types.Contains(PokemonType.Steel),
            _ => false
        };
        if (trapped)
            throw new InvalidOperationException("The opposing ability prevents this voluntary switch.");
    }

    /// <summary>After all incoming/response preflights, before the outgoing party
    /// synchronization. Deterministic native callbacks, applied to the old actor.</summary>
    public void ApplySwitchOut(bool player = true)
    {
        ValidateVoluntarySwitch(player);
        var actor = _participants[player ? 0 : 1];
        if (actor.Pokemon.AbilityId == 30)
            actor.Status.Clear();
        else if (actor.Pokemon.AbilityId == 144)
        {
            int maximum = actor.Pokemon.CalculateStats().Hp;
            actor.Hp = (ushort)Math.Min(maximum, actor.Hp + maximum / 3);
        }
    }
}

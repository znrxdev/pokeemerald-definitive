using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    /// <summary>Loads a party member into the active slot, resetting battle-local stages and volatiles.</summary>
    public void SwitchPlayer(PartyPokemon member, bool forced = false)
    {
        RequireSingles();
        if ((!forced && Status != BattleStatus.AwaitingAction) || (forced && Status != BattleStatus.Lost))
            throw new InvalidOperationException("Player switching is not legal in the current battle state.");
        member.Validate();
        if (!forced && RequiredMove(true) is not null)
            throw new InvalidOperationException("The current move must finish before switching.");
        if (!forced && BindingBlocksSwitch(_participants[0]))
            throw new InvalidOperationException("Binding prevents this voluntary switch.");
        LoadReplacement(0, member);
        Status = BattleStatus.AwaitingAction;
        LastMessage = $"{Player.Species} entered battle";
    }

    /// <summary>Loads a trainer reserve after its previous active member fainted.</summary>
    public void SwitchOpponent(PartyPokemon member, bool forced = false)
    {
        RequireSingles();
        if ((!forced && Status != BattleStatus.AwaitingAction) || (forced && Status != BattleStatus.Won))
            throw new InvalidOperationException("Opponent switching is not legal in the current battle state.");
        member.Validate();
        if (!forced && RequiredMove(false) is not null)
            throw new InvalidOperationException("The current move must finish before switching.");
        if (!forced && BindingBlocksSwitch(_participants[1]))
            throw new InvalidOperationException("Binding prevents this voluntary switch.");
        LoadReplacement(1, member);
        Status = BattleStatus.AwaitingAction;
        LastMessage = $"{Opponent.Species} entered battle";
    }

    // Both sides reuse the active participant and its collections. Preflight both
    // choices first when replacing a double knockout in singles.
    private void LoadReplacement(int slot, PartyPokemon member, bool preflightEntry = true)
    {
        if (preflightEntry)
            PreflightIncoming((slot, CreateBattleParticipant(slot, member)));
        ClearBindingOnExit(slot);
        _participants[slot].UpdateOriginal(member, FindActivatedForm(slot, member));
        _pendingEntries.Add(slot);
        _actionEpoch++;

        var participant = slot == 0 ? Acting : Target;
        participant.HeldItem = member.HeldItem;
        _singlesHeldItemSeen |= member.HeldItem.HasValue;
        participant.Hp = member.CurrentHp;
        participant.Pp.Clear();
        participant.Moves.Clear();
        foreach (var move in member.Moves)
        {
            var moveId = (MoveId)move.MoveId;
            participant.Pp[moveId] = move.CurrentPp;
            participant.Moves.Add(moveId);
        }

        participant.Status.RestoreOnEntry(member.Status);
        ResetStatStages(participant);
        participant.Volatile.Reset();
        if (slot == 1)
        {
            CurrentOpponentRewarded = false;
            _effortAwarded = false;
        }
    }

    /// <summary>Both choices are committed before another action; no half-replaced active turn.</summary>
    public void ReplaceBothFainted(PartyPokemon player, PartyPokemon opponent)
    {
        RequireSingles();
        if (Status != BattleStatus.Draw || PlayerHp != 0 || OpponentHp != 0)
            throw new InvalidOperationException("Two fainted active participants are required.");
        player.Validate();
        opponent.Validate();
        if (player.IsFainted || opponent.IsFainted)
            throw new InvalidOperationException("Both replacements must be usable.");
        PreflightIncoming((0, CreateBattleParticipant(0, player)), (1, CreateBattleParticipant(1, opponent)));
        LoadReplacement(0, player, preflightEntry: false);
        LoadReplacement(1, opponent, preflightEntry: false);
        Status = BattleStatus.AwaitingAction;
        LastMessage = "Both parties sent out their replacements";
    }
}

using Emerald.Core;

namespace Emerald.Battle;

public enum PartyBattlePhase : byte { Active, AwaitingForcedSwitch, Won, Lost, OpponentFled, Escaped, Captured, Interrupted }

/// <summary>
/// Connects one ordered PartyState to the existing BattleState without copying
/// ownership. Active HP/PP/status are synchronized back to the party before a
/// voluntary or forced replacement.
/// </summary>
public sealed class PartyBattleSession
{
    public PartyState Party { get; }
    public BattleState Battle { get; private set; }
    public PartyBattlePhase Phase { get; private set; } = PartyBattlePhase.Active;
    public int ActiveSlot => Party.ActiveSlot;
    public PartyPokemon ActivePokemon => Party.Active ?? throw new InvalidOperationException("No active party Pokémon.");

    public PartyBattleSession(PartyState party, PersistentPokemon opponent, IEnumerable<MoveId> opponentMoves, IEnumerable<LevelUpMove>? levelUpLearnset = null,bool deferVictoryRewards=false,BattleCriticalOptions? criticalOptions=null)
    {
        Party = party ?? throw new ArgumentNullException(nameof(party));
        var active = Party.Active ?? throw new ArgumentException("Select a healthy active party Pokémon before starting a battle.", nameof(party));
        var moves = ToMoveIds(active.Moves);
        Battle = new BattleState(active.Pokemon, opponent, moves, opponentMoves, levelUpLearnset,deferVictoryRewards,criticalOptions);
        Battle.ReserveAvailable002=playerSide=>playerSide&&Party.UsableSlots(includeActive:false).Count>0;
        // BattleState's ordinary constructor starts a standalone battle at full HP/PP.
        // A party session must instead enter through the production-equivalent switch
        // boundary so loaded HP, PP and persistent status are honored from frame zero.
        Battle.SwitchPlayer(active);
    }

    public TurnResult ResolveTurn(MoveId move, Sfc32Random random)
    {
        return ResolveTurn(move, ref random);
    }

    public TurnResult ResolveTurn(MoveId move, ref Sfc32Random random,MoveId? selectedOpponentMove=null,
        BattleFormRule? playerForm = null, bool reportRejectedAction = false)
    {
        EnsureActive();
        var result = Battle.ResolveTurn(move, ref random,selectedOpponentMove,playerForm,reportRejectedAction);
        SynchronizeActive();
        UpdatePhaseAfterBattleResult();
        return result;
    }

    /// <summary>Voluntary switching consumes this turn and lets the opponent use its normal move.</summary>
    public TurnResult SwitchActive(int slot, Sfc32Random random)
    {
        return SwitchActive(slot, ref random);
    }

    public TurnResult SwitchActive(int slot, ref Sfc32Random random)
    {
        EnsureActive();
        if (slot == Party.ActiveSlot || !Party.IsSelectable(slot))
            throw new InvalidOperationException("The selected party slot is not a legal voluntary switch target.");
        Battle.ValidateVoluntarySwitch002();
        var opponentMove=Battle.PrepareOpponentMove(incomingPlayer:Party.Slots[slot]!);
        var pursuit = Battle.BeginPursuitSwitch(opponentMove, player: false, ref random);
        if (Battle.Status == BattleStatus.AwaitingAction)
        {
            Battle.ApplySwitchOut002();
            SynchronizeActive();
            Battle.SwitchPlayer(Party.Slots[slot]!, forced: false);
            Party.SelectActive(slot);
        }
        var result = pursuit is { } interception
            ? Battle.FinishPursuitSwitch(interception, player: false, ref random)
            : Battle.ResolveOpponentResponse(opponentMove, ref random);
        SynchronizeActive();
        UpdatePhaseAfterBattleResult();
        return result;
    }

    /// <summary>Replaces a fainted active Pokémon without granting another action to the opponent.</summary>
    public void ForceSwitch(int slot)
    {
        if (Phase != PartyBattlePhase.AwaitingForcedSwitch) throw new InvalidOperationException("A forced replacement is not pending.");
        if (!Party.IsSelectable(slot) || slot == Party.ActiveSlot)
            throw new InvalidOperationException("The selected party slot is not a legal forced replacement.");
        Battle.SwitchPlayer(Party.Slots[slot]!, forced: true);
        Party.SelectActive(slot);
        Phase = PartyBattlePhase.Active;
    }

    public EntryPhase067? ResolveEntryEvents067(ref Sfc32Random random)
    {
        var result=Battle.ResolveEntryEvents067(ref random);SynchronizeActive();UpdatePhaseAfterBattleResult();return result;
    }
    public PartyStateSnapshot Snapshot()
    {
        SynchronizeActive();
        return Party.Snapshot();
    }

    public TurnResult ResolveOpponentResponse(MoveId move,ref Sfc32Random random)
    {
        EnsureActive();var result=Battle.ResolveOpponentResponse(move,ref random);
        SynchronizeActive();UpdatePhaseAfterBattleResult();return result;
    }

    public TurnResult? CommitCaptureTurn(CaptureTurnPreparation067 prepared,ref Sfc32Random random)
    {
        EnsureActive();var result=Battle.CommitCaptureTurn(prepared,ref random);
        SynchronizeActive();UpdatePhaseAfterBattleResult();return result;
    }

    private void SynchronizeActive()
    {
        if (Party.ActiveSlot < 0 || Battle.Player is null) return;
        var slot = Party.ActiveSlot;
        var current=Party.Slots[slot]!;
        var moves=MovePpPersistence.Update(current.Moves,Battle.PlayerPp,Battle.PlayerMoves);
        if(current.Pokemon==Battle.OwnedPlayer&&current.CurrentHp==Battle.PlayerHp&&current.HeldItem==Battle.PlayerHeldItem&&current.Status==Battle.PlayerPersistentStatus&&current.Moves.SequenceEqual(moves))return;
        Party.UpdateSlot(slot, member => member with
        {
            Pokemon = Battle.OwnedPlayer,
            CurrentHp = Battle.PlayerHp,
            HeldItem = Battle.PlayerHeldItem,
            Moves = moves,
            Status = Battle.PlayerPersistentStatus,
        });
    }

    private void UpdatePhaseAfterBattleResult()
    {
        if(Battle.Status==BattleStatus.OpponentFled){Phase=PartyBattlePhase.OpponentFled;return;}
        if(Battle.Status==BattleStatus.Ran){Phase=PartyBattlePhase.Escaped;return;}
        if(Battle.Status==BattleStatus.Captured){Phase=PartyBattlePhase.Captured;return;}
        if(Battle.Status==BattleStatus.Interrupted){Phase=PartyBattlePhase.Interrupted;return;}
        if (Battle.Status == BattleStatus.Won)
        {
            Phase = PartyBattlePhase.Won;
            return;
        }
        if(Battle.Status==BattleStatus.Draw){Phase=Party.UsableSlots(includeActive:false).Count>0?PartyBattlePhase.Won:PartyBattlePhase.Lost;return;}
        if (Battle.Status != BattleStatus.Lost) return;
        Phase = Party.UsableSlots(includeActive: false).Count > 0
            ? PartyBattlePhase.AwaitingForcedSwitch
            : PartyBattlePhase.Lost;
    }
    public void OpponentFlee(){EnsureActive();Battle.ConcludeOpponentFlee();SynchronizeActive();UpdatePhaseAfterBattleResult();}
    public void Capture(){EnsureActive();Battle.ConcludeCapture();SynchronizeActive();UpdatePhaseAfterBattleResult();}
    public void Escape(){EnsureActive();Battle.Run();SynchronizeActive();UpdatePhaseAfterBattleResult();}
    public void Interrupt(){EnsureActive();Battle.Interrupt();SynchronizeActive();UpdatePhaseAfterBattleResult();}

    private void EnsureActive()
    {
        if (Phase != PartyBattlePhase.Active) throw new InvalidOperationException("The party battle is not accepting a normal action.");
    }

    private static IReadOnlyList<MoveId> ToMoveIds(IEnumerable<MoveState> moves)
    {
        var result = moves.Select(move => (MoveId)move.MoveId).ToArray();
        if (result.Length == 0) throw new ArgumentException("An active party Pokémon needs at least one move.", nameof(moves));
        foreach (var move in result) _ = MoveCatalog.Get(move);
        return result;
    }
}

using Emerald.Battle;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class WorldEventSession
{
    public TrainerCampaignSession098? TrainerBattles { get; }

    internal void CompleteTrainerEvolution105()
    {
        if (!IsActive || _executor?.Context.Phase != WorldEventPhase.SuspendedForBattle ||
            TrainerBattles?.Phase != TrainerCampaignPhase098.Evolving105)
            throw new InvalidOperationException("The original trainer continuation is unavailable.");
        TrainerBattles.CompleteEvolutions105();
        Resume(false);
    }

    public TurnResult? SubmitTrainerMove098(string executionId, MoveId move, bool activateForm = false)
        => SubmitTrainerMove098(executionId, move, activateForm, out _);

    internal TurnResult? SubmitTrainerMove098(string executionId, MoveId move, bool activateForm, out string? rejectedReason)
    {
        rejectedReason = null;
        if (!OwnsTrainerCommand(executionId)) return null;
        if (activateForm && !TrainerBattles!.CanChooseBattleForm) return null;
        try
        {
            var result = TrainerBattles!.SubmitMove(executionId, move, activateForm);
            RefreshTrainer098(executionId); return result;
        }
        catch (Exception ex) when (ex is BattleMoveRejectedException or BattleFormTurnRejected)
        {
            rejectedReason = ex.Message;
            return null;
        }
        catch (Exception ex) { Recover(ex); return null; }
    }

    public TrainerItemTurn103 SubmitTrainerItem103(string executionId, ItemId item, int slot, int moveSlot = -1)
    {
        if (!OwnsTrainerCommand(executionId)) return new(false, "Stale trainer event.");
        try
        {
            var result = TrainerBattles!.SubmitItem(executionId, item, slot, moveSlot);
            RefreshTrainer098(executionId); return result;
        }
        catch (Exception ex) { Recover(ex); return new(false, "Technical trainer failure: " + ex.Message); }
    }

    public bool SwitchTrainerPlayer098(string executionId, int slot, bool forced = false)
    {
        if (!OwnsTrainerCommand(executionId)) return false;
        try { TrainerBattles!.SwitchPlayer(executionId, slot, forced); RefreshTrainer098(executionId); return true; }
        // Rejected choices/preflight profiles are atomic and leave the live
        // session available. They are not an instruction to cancel the event.
        catch (Exception ex) when(ex is InvalidOperationException or NotSupportedException) { return false; }
        catch (Exception ex) { Recover(ex); return false; }
    }

    public bool ResolveTrainerLearning098(string executionId, int? inactiveSlot, int? replacementSlot, bool decline)
    {
        if (!OwnsTrainerCommand(executionId)) return false;
        try { TrainerBattles!.ResolveLearning(executionId, inactiveSlot, replacementSlot, decline); RefreshTrainer098(executionId); return true; }
        catch (Exception ex) { Recover(ex); return false; }
    }

    public void RefreshTrainer098(string executionId)
    {
        if (!IsActive || _executor?.ExecutionId != executionId) return;
        if (TrainerBattles?.Phase == TrainerCampaignPhase098.Lost)
        {
            if(_world.IsFreshNewGame)return; // Traversal transfers the same event owner into source home whiteout.
            // A confirmed loss ends this source continuation; no post-victory ops run.
            // The canonical world has no implicit healing/save/whiteout implementation.
            _executor.Cancel("Confirmed trainer defeat; party recovery required", _services);
            Finish("TrainerLost");
        }
    }

    private bool OwnsTrainerCommand(string executionId) => IsActive && _executor?.ExecutionId == executionId
        && TrainerBattles?.Phase == TrainerCampaignPhase098.Active;
}

using Emerald.Core;
namespace Emerald.Battle;

/// <summary>An opaque, single-turn capture plan. Creating it changes neither Battle nor the caller's RNG.</summary>
public sealed class CaptureTurnPreparation067
{
    internal BattleState Owner {get;}
    internal long Epoch {get;}
    internal Sfc32State Before {get;}
    internal Sfc32State After {get;}
    internal int TieIndex {get;}
    internal MoveId OpponentMove {get;}
    internal OrderPreparation067 Order {get;}
    public ActiveCaptureResult Capture {get;}
    internal CaptureTurnPreparation067(BattleState owner,long epoch,Sfc32State before,Sfc32State after,int tieIndex,MoveId move,OrderPreparation067 order,ActiveCaptureResult capture)
    {
        Owner=owner;Epoch=epoch;Before=before;After=after;TieIndex=tieIndex;OpponentMove=move;Order=order;Capture=capture;
    }
}

public sealed partial class BattleState
{
    /// <summary>Source ordinary singles: the player throws a ball, so only the rival's move samples order effects.
    /// The capture calculation follows that prefix exactly once on a private RNG copy.</summary>
    public CaptureTurnPreparation067 PrepareCaptureTurn(ItemId ball,CaptureContext context,Sfc32Random random)
    {
        if (OpponentAirborne002)
            throw new InvalidOperationException("Cannot throw a ball! There's no Pokémon in sight!");
        var move=PrepareOpponentMove();
        _=SourceTurnOrderRules067.Parameter(OpponentHeldItem);
        var before=random.Capture();
        int tie=_nextTieIndex??ActionOrderResolver.DrawTieIndex(ref random);
        var order=SourceTurnOrderRules067.Prepare(1,Opponent.AbilityId,OpponentHeldItem,move,ref random);
        var capture=CaptureMechanics.AttemptActive(Opponent,OpponentHp,OpponentPersistentStatus,ball,context,ref random);
        return new(this,_actionEpoch,before,random.Capture(),tie,move,order,capture);
    }

    /// <summary>Application confirms inventory first. A success ends capture without executing the rival;
    /// a failure uses the same prepared move and then the shared response/end-turn resolver.</summary>
    public TurnResult? CommitCaptureTurn(CaptureTurnPreparation067 prepared,ref Sfc32Random random)
    {
        RequireSingles();
        if(prepared.Owner!=this||prepared.Epoch!=_actionEpoch||prepared.Before!=random.Capture()||Status!=BattleStatus.AwaitingAction||!prepared.Capture.Eligible)
            throw new InvalidOperationException("Capture preparation does not belong to the current active turn and RNG.");
        ValidateSelectedMove(prepared.OpponentMove,false);
        _actionEpoch++;
        random.Restore(prepared.After);
        CurrentTurnTieIndex=prepared.TieIndex;_nextTieIndex=null;
        LastOrderPreparation=Array.AsReadOnly(new[]{prepared.Order});
        if(prepared.Capture.Success){ConcludeCapture();return null;}
        return ExecuteSingleActionResponse002(prepared.OpponentMove,false,ref random);
    }
}

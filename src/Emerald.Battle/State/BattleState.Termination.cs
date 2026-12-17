using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    /// <summary>Executes the ordinary wild-battle Run action. It is a battle
    /// result, not a caller-side flag mutation, so world scripts can apply
    /// their source-defined RAN branch after the production action boundary.</summary>
    public void Run()
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction)
            throw new InvalidOperationException("Running is only legal while the battle awaits an action.");
        Status = BattleStatus.Ran;
        LastMessage = "The player ran from the battle";
    }

    public void ConcludeOpponentFlee()
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction)
            throw new InvalidOperationException("Battle cannot accept an opponent flee action.");
        Status = BattleStatus.OpponentFled;
        LastMessage = $"Wild {Opponent.Species} fled!";
    }
    public void ConcludeCapture()
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction || OpponentHp == 0)
            throw new InvalidOperationException("Capture is not legal in this battle state.");
        Status = BattleStatus.Captured;
        LastMessage = $"Wild {Opponent.Species} was caught!";
    }
    public void Interrupt()
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction)
            throw new InvalidOperationException("Only an active battle can be interrupted.");
        Status = BattleStatus.Interrupted;
        LastMessage = "Battle interrupted";
    }
}

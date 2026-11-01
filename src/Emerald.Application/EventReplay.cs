using Emerald.World;
namespace Emerald.Application;

public sealed record EventReplayInput(int Tick,string Key,bool Pressed);
public sealed record EventReplayDefinition(int TotalTicks,EventReplayInput[] Inputs,string Description);
public sealed record EventReplayFrame(TraversalSnapshot World,EventSessionSnapshot Event);

public static class EventProductCommands
{
    public static EventCommandResult Activate(TraversalSession session)
    {
        var dialogue=session.Events?.Snapshot.Dialogue;
        return dialogue is null?session.Interact():session.Events!.Confirm(dialogue.ExecutionId,dialogue.Revision);
    }
    public static Facing? HeldDirection(IReadOnlySet<string> held)
        =>held.Contains("Up")?Facing.Up:held.Contains("Down")?Facing.Down:held.Contains("Left")?Facing.Left:held.Contains("Right")?Facing.Right:null;
}

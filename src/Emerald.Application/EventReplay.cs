using Emerald.World;
namespace Emerald.Application;

public sealed record EventReplayInput(int Tick,string Key,bool Pressed);
public sealed record EventReplayDefinition(int TotalTicks,EventReplayInput[] Inputs,string Description);
public sealed record EventReplayFrame(TraversalSnapshot World,EventSessionSnapshot Event);

public static class EventProductCommands
{
    // These original scripts play their own interaction sound.
    private static bool SilentInteraction(string script) => script is
        "LittlerootTown_BrendansHouse_2F_EventScript_PC" or "LittlerootTown_MaysHouse_2F_EventScript_PC" or
        "EventScript_PalletTown_PlayersHouse_2F_TurnOnPC" or "SecretBase_EventScript_PC" or
        "SecretBase_EventScript_RecordMixingPC" or "SecretBase_EventScript_DollInteract" or
        "SecretBase_EventScript_CushionInteract" or "EventScript_PC";

    public static EventCommandResult Activate(TraversalSession session)
    {
        var dialogue=session.Events?.Snapshot.Dialogue;
        if (dialogue is not null) return session.Events!.Confirm(dialogue.ExecutionId, dialogue.Revision);
        int previousCount = session.Events?.Sounds?.Requests.Count ?? 0;
        var result = session.Interact();
        if (result.Accepted && session.Events is { Snapshot: { ExecutionId: { } owner, EventId: { } script }, Sounds: { } sounds } &&
            !SilentInteraction(script) && !sounds.Requests.Skip(previousCount).Any(cue => cue.Identity == "SE_SELECT"))
            sounds.Play(owner, "SE_SELECT");
        return result;
    }
    public static Facing? HeldDirection(IReadOnlySet<string> held)
        =>held.Contains("Up")?Facing.Up:held.Contains("Down")?Facing.Down:held.Contains("Left")?Facing.Left:held.Contains("Right")?Facing.Right:null;
}

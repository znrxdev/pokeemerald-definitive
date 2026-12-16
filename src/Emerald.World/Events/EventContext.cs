namespace Emerald.World;

public enum WorldEventPhase : byte
{
    Ready = 0,
    Running = 1,
    SuspendedForStarter = 2,
    SuspendedForBattle = 3,
    SuspendedForChoice = 4,
    SuspendedForMovement = 5,
    SuspendedForDelay = 6,
    SuspendedForFanfare = 7,
    Completed = 8,
    Failed = 9,
    Cancelled = 10,
    SuspendedForDoor = 11,
    SuspendedForWarp = 12,
    SuspendedForSpecial = 13,
    SuspendedForText = 14,
    SuspendedForSound = 15,
    SuspendedForEmote = 16,
    SuspendedForCamera = 17,
    SuspendedForPokemonSelection = 18,
    SuspendedForWildBattle = 19,
}

public readonly record struct EventTrace(int Pc, EventOpCode Code, string Argument, WorldEventPhase Phase);

public sealed class EventContext
{
    public Dictionary<string, int> Vars { get; } = new(StringComparer.Ordinal);
    /// <summary>Source event variables which carry object identifiers rather
    /// than numeric state (for example VAR_0x8004).</summary>
    public Dictionary<string, string> ObjectVars { get; } = new(StringComparer.Ordinal);
    public HashSet<string> Flags { get; } = new(StringComparer.Ordinal);
    public List<EventTrace> Trace { get; } = [];
    public WorldEventPhase Phase { get; internal set; } = WorldEventPhase.Ready;
    public EventChoiceMenu? PendingChoiceMenu { get; internal set; }
    public string? PendingChoiceVariable { get; internal set; }
    public string? SelectedStarter { get; internal set; }
    public string? CancellationReason { get; internal set; }
    public int? ComparisonResult { get; internal set; }
    public string? MovementToken { get; internal set; }
    internal string? LastMovementObjectId { get; set; }
    internal Dictionary<string, string> MovementTokens { get; } = new(StringComparer.Ordinal);
    public IReadOnlyList<string> MovementActors => MovementTokens.Keys.ToArray();
    public int DelayRemaining { get; internal set; }
    public string? DelayKind { get; internal set; }
    public string? PendingTrainerBattleIntro { get; internal set; }
    public string? PendingTrainerBattleDefeat { get; internal set; }
    public string? PendingTrainerBattleFlag { get; internal set; }
    /// <summary>Source object selected by the world interaction router. This
    /// scope is per event execution and is cleared when the interaction ends;
    /// it is never a process-wide trainer registry.</summary>
    public SourceObjectEvent? SelectedObject { get; private set; }

    public void SelectObject(SourceObjectEvent selected)
    {
        SelectedObject = selected;
    }

    public void ClearSelectedObject()
    {
        SelectedObject = null;
    }
}

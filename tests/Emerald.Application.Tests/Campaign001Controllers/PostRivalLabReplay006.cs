using Emerald.World;

namespace Emerald.Application;

/// <summary>Directed test controller. Walks the existing connections and observes
/// original source events; it never sets a location, flag, item, party or RNG.</summary>
public sealed class PostRivalLabReplay006
{
    public bool Complete(TraversalSession session) => session.WorldSnapshot.Vars.GetValueOrDefault("VAR_BIRCH_LAB_STATE") == 5 &&
        session.WorldSnapshot.Flags.Contains("FLAG_ADVENTURE_STARTED") && session.SaveBlockedReason is null;

    public StoryReplayDecision Decide(TraversalSession s)
    {
        var e = s.Events!;
        if (s.WildMenu?.Snapshot is { } wild)
            return new(BattleCommand: wild.Phase == "Actions"
                ? BattleMenuGrid001.Toward(wild.ActionSelection, 3) : CampaignBattleCommand.Confirm);
        if(e.Snapshot.Dialogue is not null && !e.CanConfirmDialogue)return new();
        if (e.Snapshot.Dialogue is not null) return new(Confirm: true);
        if (e.IsActive || e.RequiresNeutralInput || s.WildRequiresNeutralInput || s.Snapshot.Phase != "Idle" ||
            s.WarpSnapshot.InputLocked || s.WarpSnapshot.RequiresNeutralInput || s.Lifecycle?.InputLocked == true)
            return new();
        var p = s.Snapshot;
        return p.Map switch
        {
            "MAP_ROUTE103" => new(p is { X: 10, Y: 21 } ? Facing.Down : StoryReplay066.Toward(s, 10, 21)),
            "MAP_OLDALE_TOWN" => new(p is { X: 10, Y: 19 } ? Facing.Down : StoryReplay066.Toward(s, 10, 19)),
            "MAP_ROUTE101" => new(p is { X: 10, Y: 19 } ? Facing.Down : StoryReplay066.Toward(s, 10, 19)),
            "MAP_LITTLEROOT_TOWN" => OpeningAcceptanceReplay001.ToWarp(s, "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB"),
            "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB" => new(),
            _ => throw new NotSupportedException("Post-rival walk reached an unexpected map: " + p.Map)
        };
    }
}

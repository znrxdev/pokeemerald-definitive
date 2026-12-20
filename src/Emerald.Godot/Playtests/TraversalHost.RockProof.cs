using Emerald.Battle;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveGraniteRocks(bool authorized)
    {
        const string map = "MAP_GRANITE_CAVE_B2F";
        const string rock = "cave-flag_temp_11";
        var approach = new MapPosition(map, 6, 14);
        var rockCell = new MapPosition(map, 5, 14);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");
        if (_session.WorldSnapshot.Flags.Contains("FLAG_BADGE03_GET") != authorized)
            throw new InvalidOperationException("Incorrect private badge fixture.");

        // Prepare a field-move user only in the temporary session.
        var lead = _session.Party.Active ?? throw new InvalidOperationException("Missing fixture Pokémon.");
        _session.Party.SetSlot(_session.Party.ActiveSlot, lead with { Moves = [new((int)MoveId.RockSmash, 15, 15)] });
        _overworldOwner!.EnableDeveloperAccess();
        try { _session.TravelForDevelopment(approach); }
        finally { _overworldOwner.DisableDeveloperAccess(); }
        await WaitForge(() => _session.SaveBlockedReason is null, "settle B2F");

        int Rocks() => _session.Actors.Count(actor => actor.LocalId.StartsWith("cave-flag_temp_", StringComparison.Ordinal) &&
            !actor.IsInvisible);
        if (Rocks() != 7) throw new InvalidOperationException("B2F did not load all seven visible rocks.");

        Inject(nameof(Facing.Left));
        await WaitForge(() => _session.Snapshot.Facing == Facing.Left, "face the rock");
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle in front of the rock");

        if (!authorized)
        {
            await ForgeDialogue("A rock blocks the path. ROCK SMASH is required.", "granite-rock-locked");
            if (Rocks() != 7 || _session.WorldSnapshot.Position != approach)
                throw new InvalidOperationException("The rock changed without authorization.");
            return;
        }

        TrainerProofKey(Key.Z);
        await AcknowledgeForgeDialogue("Break this rock?", "granite-rock-prompt", settle: false);
        await WaitForge(() => _session.Events?.AuthoredChoice is not null, "open the break choice");
        TrainerProofKey(Key.X);
        await WaitForge(() => _session.SaveBlockedReason is null, "cancel the choice");
        if (Rocks() != 7) throw new InvalidOperationException("Cancelling removed a rock.");

        await ForgePauseEntry("POKéMON");
        TrainerProofKey(Key.Z);
        var menu = _session.Events!.Menus!;
        for (int move = 0; move < 12 && menu.Snapshot.Entries[menu.Snapshot.Selection] != "ROCK SMASH"; move++)
            TrainerProofKey(Key.Down);
        if (menu.Snapshot.Entries[menu.Snapshot.Selection] != "ROCK SMASH")
            throw new InvalidOperationException("The party menu omitted the field move.");
        TrainerProofKey(Key.Z);
        await AcknowledgeForgeDialogue("Break this rock?", "granite-rock-party-prompt", settle: false);
        await WaitForge(() => _session.Events.AuthoredChoice is not null, "select Rock Smash from the team");
        await CaptureForgeViewport("granite-rock-choice");
        TrainerProofKey(Key.Z);
        await WaitForge(() => _session.SaveBlockedReason is null, "clear the rock");
        if (Rocks() != 6 || _session.Actors.Any(actor => actor.LocalId == rock && !actor.IsInvisible))
            throw new InvalidOperationException("The wrong obstacle was removed.");
        await ForgeStep(Facing.Left);
        if (_session.WorldSnapshot.Position != rockCell) throw new InvalidOperationException("The cleared cell still blocks movement.");
        await CaptureForgeViewport("granite-rock-cleared");
    }
}

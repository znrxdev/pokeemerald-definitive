using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveHouseVisit(bool observe)
    {
        const string town = "MAP_OLDALE_TOWN";
        const string house = "MAP_OLDALE_TOWN_HOUSE1";
        var events = _session.Events!;
        var door = new MapPosition(town, 5, 7);
        Inject(nameof(Facing.Up));
        await WaitForge(() => events.IsActive, "activate the house visit");
        Inject(null);
        await AcknowledgeForgeDialogue("How would you like to visit?", "visit-choice-prompt", settle: false);
        await WaitForge(() => events.AuthoredChoice is not null, "show the visit options");
        if (observe)
        {
            TrainerProofKey(Key.Down);
            await WaitForge(() => events.AuthoredChoice?.Selection == 1, "select the doorway demonstration");
        }
        TrainerProofKey(Key.Z);
        if (observe)
        {
            await WaitForge(() => events.MovementPoses.Any(pose =>
                pose.ObjectId == "LOCALID_1" && pose.From.Y == 7), "show the NPC leaving the entrance");
            await CaptureForgeViewport("visit-npc-exit");
            await AcknowledgeForgeDialogue("I will be back inside.", "visit-npc-outside", settle: false);
            await WaitForge(() => events.MovementPoses.Any(pose =>
                pose.ObjectId == "LOCALID_1" && pose.To.Y == 7), "watch the NPC return");
            await CaptureForgeViewport("visit-npc-entry");
            await AcknowledgeForgeDialogue("The door is closed.", "visit-npc-closed");
            if (_session.WorldSnapshot.Position != new MapPosition(town, 5, 9) ||
                _session.IsPlayerHidden || events.SceneDarkness != 0 || events.IsActive)
                throw new InvalidOperationException("NPC-only doorway use changed the player's context.");
            await ForgeStep(Facing.Down);
            GD.Print("HOUSE_OBSERVE PASS");
            _sourceSounds005?.PrepareProcessShutdown005();
            GetTree().Quit();
            return;
        }
        await AcknowledgeForgeDialogue("The house is ready. Come inside.", "visit-invitation", settle: false);
        await WaitForge(() => events.Doors?.AllowsPassage(door) == true, "open the entrance");
        await CaptureForgeViewport("visit-door-open");
        await WaitForge(() => _session.IsPlayerHidden, "hide the protagonist in the doorway");
        if (_session.WorldSnapshot.Position != door || events.SceneDarkness != 0)
            throw new InvalidOperationException("The player left the exterior or faded early.");
        await CaptureForgeViewport("visit-player-hidden");
        foreach (string actor in new[] { "LOCALID_1", "LOCALID_FOOTPRINTS_MAN" })
        {
            await WaitForge(() => events.MovementPoses.Any(pose =>
                pose.ObjectId == actor && pose.To.Y == 7 && pose.ElapsedTicks > 4), "walk an NPC into the entrance");
            if (_session.WorldSnapshot.Position.Map != town || !_session.IsPlayerHidden || events.SceneDarkness != 0)
                throw new InvalidOperationException("The NPC entrance changed map, player visibility or fade.");
            await CaptureForgeViewport("visit-entrance-" + actor);
        }
        await WaitForge(() => events.SceneDarkness == 1, "fade out after closing the door");
        await WaitForge(() => _session.WorldSnapshot.Position.Map == house, "transfer to the interior");
        if (_session.WorldSnapshot.Position != new MapPosition(house, 5, 5) ||
            events.SceneDarkness != 1 || !events.IsActive || _session.SaveBlockedReason is null)
            throw new InvalidOperationException("Transfer lost its placement, darkness or event owner.");
        await WaitForge(() => events.Snapshot.Dialogue?.RawText is "Welcome inside. We can talk now." or "Welcome inside. Please join us.",
            "start the continuation in the interior");
        if (_session.IsPlayerHidden || events.SceneDarkness != 0 ||
            !_session.Actors.Any(actor => actor.LocalId == "LOCALID_1" && actor.X == 5 && actor.Y == 4))
            throw new InvalidOperationException("The interior revealed without the destination placement.");
        await AcknowledgeForgeDialogue(events.Snapshot.Dialogue!.RawText, "visit-interior");
        await TakeServiceDoor(town);
        await CaptureForgeViewport("visit-ordinary-exit");
        await TakeServiceDoor(house);
        await CaptureForgeViewport("visit-ordinary-entry");
        GD.Print("HOUSE_VISIT PASS");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();
    }
}

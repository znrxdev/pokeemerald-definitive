using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProvePokenav(bool reload)
    {
        const string stone = "FLAG_ENABLE_MR_STONE_POKENAV";
        const string city = "MAP_RUSTBORO_CITY";
        const string firstFloor = "MAP_RUSTBORO_CITY_DEVON_CORP_1F";
        var events = _session.Events!;
        var menu = events.Menus!;

        await WaitForge(() => _session.SaveBlockedReason is null, "settle PokéNav Continue");
        if (!reload)
        {
            TrainerProofKey(Key.Enter);
            if (menu.Snapshot.Entries.Contains("POKéNAV"))
                throw new InvalidOperationException("PokéNav appeared before Devon awarded it.");
            TrainerProofKey(Key.X);

            await PreparePokenavPosition(new("MAP_RUSTBORO_CITY_DEVON_CORP_2F", 2, 2));
            long before = _session.Snapshot.StepId;
            Inject(nameof(Facing.Up));
            await WaitForge(() => _session.Snapshot.StepId > before, "take the stairs to the Devon president");
            Inject(null);
            await AdvancePokenavScene(() => _session.SaveBlockedReason is null, "Devon audience");
            if (!_session.WorldSnapshot.Flags.Contains("FLAG_SYS_POKENAV_GET"))
                throw new InvalidOperationException("Devon did not award PokéNav.");

            await PreparePokenavPosition(new(firstFloor, 5, 7));
            Inject(nameof(Facing.Down));
            await WaitForge(() => _session.Snapshot.Map == city, "leave Devon by its normal exit");
            Inject(null);
            await AdvancePokenavScene(() => menu.Page == "PokenavStartTutorial", "scientist tutorial");
            await CaptureForgeViewport("pokenav-tutorial-pause");
            TrainerProofKey(Key.Z);
            await AdvancePokenavScene(() => menu.Page == "PokenavStartTutorial", "reject the wrong tutorial option");
            await ChoosePokenavEntry(menu, "POKéNAV");
            await WaitForge(() => menu.Page == "PokenavTutorial", "show the scientist's first-call instructions");
            TrainerProofKey(Key.Z);
            await WaitForge(() => menu.Page == "MatchCall", "open Match Call");
            await ChoosePokenavEntry(menu, "MR. STONE");
            await ChoosePokenavEntry(menu, "CALL");
            await WaitForge(() => menu.Page == "MatchCallMessage", "connect the first call");
            await CaptureForgeViewport("pokenav-first-call");
            TrainerProofKey(Key.Z);
            await AdvancePokenavScene(() => _session.SaveBlockedReason is null, "return from the tutorial");
            if (_session.WorldSnapshot.Vars.GetValueOrDefault("VAR_RUSTBORO_CITY_STATE") != 7)
                throw new InvalidOperationException("The scientist did not finish the tutorial.");
        }
        if (!_session.WorldSnapshot.Flags.Contains(stone))
            throw new InvalidOperationException("The Mr. Stone registration was lost.");

        var origin = _session.WorldSnapshot.Position;
        TrainerProofKey(Key.Enter);
        await ChoosePokenavEntry(menu, "POKéNAV");
        await ChoosePokenavEntry(menu, "HOENN MAP");
        await WaitForge(() => events.FieldRegionMap?.Phase == "Ready", "show the Hoenn map");
        var cursor = events.FieldRegionMap!;
        Inject(nameof(Facing.Right));
        await WaitForge(() => events.FieldRegionMap is { Phase: "Moving" }, "start the map cursor movement");
        Inject(null);
        await WaitForge(() => events.FieldRegionMap is { Phase: "Ready" } map &&
            (cursor.CursorX != map.CursorX || cursor.CursorY != map.CursorY), "move the map cursor");
        await CaptureForgeViewport("pokenav-hoenn-map");
        TrainerProofKey(Key.X);
        await WaitForge(() => events.FieldRegionMap is null, "close the Hoenn map");
        await ChoosePokenavEntry(menu, "MATCH CALL");
        await ChoosePokenavEntry(menu, "MR. STONE");
        await ChoosePokenavEntry(menu, "CALL");
        await WaitForge(() => menu.Page == "MatchCallMessage", "call from the field menu");
        TrainerProofKey(Key.X);
        TrainerProofKey(Key.X);
        TrainerProofKey(Key.X);
        TrainerProofKey(Key.X);
        await WaitForge(() => _session.SaveBlockedReason is null, "release field input");
        if (_session.WorldSnapshot.Position != origin)
            throw new InvalidOperationException("PokéNav changed the player position.");
        if (!reload)
            await SaveForgeCampaignProof(overwrite: true);
        await ForgeStep(Facing.Down);
    }

    private async Task ChoosePokenavEntry(CampaignMenuSession menu, string label)
    {
        await WaitForge(() => menu.Snapshot.Entries.Contains(label), "offer " + label);
        var snapshot = menu.Snapshot;
        int target = Array.IndexOf(snapshot.Entries.ToArray(), label);
        for (int index = snapshot.Selection; index != target; index += Math.Sign(target - index))
            TrainerProofKey(index < target ? Key.Down : Key.Up);
        TrainerProofKey(Key.Z);
    }

    private async Task AdvancePokenavScene(Func<bool> complete, string step)
    {
        var events = _session.Events!;
        for (int frame = 0; frame < 6500; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (events.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal))
                throw new InvalidOperationException(events.Snapshot.LastResult);
            if (complete()) return;
            if (events.Snapshot.Dialogue is { } dialogue && _campaignOverlay?.DialogueVisible == true)
                await AcknowledgeForgeDialogue(dialogue.RawText, "pokenav-" + step.Replace(' ', '-') + "-" + frame, settle: false);
        }
        var trace = string.Join(", ", events.Snapshot.Trace.TakeLast(5));
        var motion = string.Join(", ", events.MovementSignals.TakeLast(6));
        throw new InvalidOperationException($"Timed out during {step} at {_session.WorldSnapshot.Position}: " +
            $"{events.Snapshot.LastResult}. {trace}. {motion}");
    }

    private async Task PreparePokenavPosition(MapPosition position)
    {
        _overworldOwner!.EnableDeveloperAccess();
        try { _session.TravelForDevelopment(position); }
        finally { _overworldOwner.DisableDeveloperAccess(); }
        await WaitForge(() => _session.SaveBlockedReason is null, "prepare the next Devon entry");
    }
}

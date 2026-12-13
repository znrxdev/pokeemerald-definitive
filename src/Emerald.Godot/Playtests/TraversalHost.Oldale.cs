using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private const string OldaleTown = "MAP_OLDALE_TOWN";
    private const string OldaleMart = "MAP_OLDALE_TOWN_MART";

    private async Task ProveOldale(string mode)
    {
        var town = _session.Catalogue.Find(OldaleTown)!;
        if (town.AdaptedByPackage != "campaign-oldaletown" ||
            _session.Catalogue.Maps.Count(map => map.AdaptedByPackage == town.AdaptedByPackage) != 5)
            throw new InvalidOperationException("Expected the complete Oldale campaign package.");

        if (mode == "oldale-rival")
        {
            await WaitForge(() => _session.SaveBlockedReason is null, "restore the starter save");
            _overworldOwner!.EnableDeveloperAccess();
            try { _session.PrepareOldaleRivalVisit(8); }
            finally { _overworldOwner.DisableDeveloperAccess(); }
            var events = _session.Events!;
            await WaitForge(() => _session.SaveBlockedReason is null, "settle the Oldale visit");
            Inject(nameof(Facing.Down));
            await WaitForge(() => events.IsActive, "step onto the first rival trigger");
            Inject(null);
            await WaitForge(() => events.Snapshot.Dialogue is not null, "see the rival approach");
            await AcknowledgeForgeDialogue(events.Snapshot.Dialogue!.RawText, "rival-greeting", settle: false);
            await WaitForge(() => events.MovementPoses.Any(pose =>
                pose.ObjectId == "LOCALID_OLDALE_RIVAL" && pose.To.Y == 22), "cross the Route 101 connection");
            await CaptureForgeViewport("rival-departure");
            await WaitForge(() => !events.IsActive && _session.SaveBlockedReason is null &&
                !events.RequiresNeutralInput, "release the rival scene", 600);
            if (_session.WorldSnapshot.Vars.GetValueOrDefault("VAR_OLDALE_RIVAL_STATE") != 2 ||
                !_session.WorldSnapshot.Flags.Contains("FLAG_HIDE_OLDALE_TOWN_RIVAL") ||
                _session.Actors.Any(actor => actor.LocalId == "LOCALID_OLDALE_RIVAL"))
                throw new InvalidOperationException("Rival departure did not commit.");
            await ForgeStep(Facing.Right);
            if (events.IsActive) throw new InvalidOperationException("The next trigger repeated the scene.");
            await CaptureForgeViewport("rival-return");
            GD.Print("OLDALE_PASS oldale-rival");
            _sourceSounds005?.PrepareProcessShutdown005();
            GetTree().Quit();
            return;
        }

        if (mode is "oldale-tour" or "oldale-tour-reload")
        {
            await ProveMartTour(mode == "oldale-tour-reload");
            GD.Print($"OLDALE_PASS {mode} map={_session.Snapshot.Map}");
            _sourceSounds005?.PrepareProcessShutdown005();
            GetTree().Quit();
            return;
        }

        bool reload = mode is "oldale-reload" or "oldale-services-reload";
        if (reload)
        {
            if (_session.Snapshot.Map != OldaleMart)
                throw new InvalidOperationException("The Oldale save did not restore the original shop ID.");
            if (mode == "oldale-services-reload")
            {
                CheckHealedLead();
                if (_session.GameState.Wallet.Money != 2650 || _session.GameState.Inventory.Count(ItemId.Potion) == 0)
                    throw new InvalidOperationException("Continue lost the purchase or sale from the rescue save.");
            }
            await TakeServiceDoor(OldaleTown);
        }
        else if (_forgeLaunch is null)
        {
            await TakeServiceDoor("MAP_LITTLEROOT_TOWN");
            await EnterServiceMap("MAP_ROUTE101", 11, 0, Facing.Up);
            await EnterServiceMap(OldaleTown, 10, 0, Facing.Up);
        }

        // Studio abre el punto de aparición del mapa. El jugador llega andando hasta la conversación.
        await WalkToService(14, 11);
        await ForgeStep(Facing.Right);
        if (_session.Snapshot is not { Map: OldaleTown, X: 15, Y: 11 } ||
            _session.SourceMapMusic005 != "MUS_OLDALE" ||
            !_session.Actors.Any(actor => actor.LocalId == "LOCALID_1" && actor.X == 16 && actor.Y == 11))
            throw new InvalidOperationException($"The registered town, music or actor changed: {_session.Snapshot}.");
        string text = mode == "oldale-edited" || mode == "oldale-reload" && _forgeLaunch is not null
            ? "I saved my progress here in OLDALE TOWN."
            : @"I want to take a rest, so I'm saving my\nprogress.";
        await ForgeDialogue(text, mode + "-girl");
        await ForgeStep(Facing.Left);

        if (!reload)
        {
            if (mode == "oldale-services")
                await CheckCenterVisit(OldaleTown, "MAP_OLDALE_TOWN_POKEMON_CENTER_1F", "oldale");
            await TakeServiceDoor(OldaleMart);
            await CheckShopCounter(mode, 1, 5, trade: mode is "oldale-services" or "oldale-shop");
            await SaveForgeCampaignProof(overwrite: _forgeLaunch is null);
        }

        _contentReview?.Report();
        GD.Print($"OLDALE_PASS {mode} map={_session.Snapshot.Map} source={(_forgeLaunch is null ? "campaign" : "Forge")}");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();
    }

    private async Task ProveMartTour(bool reload)
    {
        var events = _session.Events!;
        const string received = "FLAG_RECEIVED_POTION_OLDALE";
        int before = _session.GameState.Inventory.Count(ItemId.Potion);
        if (_session.WorldSnapshot.Flags.Contains(received) != reload)
            throw new InvalidOperationException("Expected the previous visit's gift state.");
        if (!reload && _session.Snapshot.Map == OldaleMart)
            await TakeServiceDoor(OldaleTown);
        var employee = _session.Actors.Single(actor => actor.LocalId == "LOCALID_OLDALE_MART_EMPLOYEE");
        await WalkToService(employee.X, employee.Y + 2);
        await ForgeStep(Facing.Up);
        TrainerProofKey(Key.Z);
        await WaitForge(() => events.IsActive, "begin the Mart employee conversation");
        bool walked = false, spoke = false;
        for (int frame = 0; frame < 2000 && events.IsActive; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (!walked && _session.Snapshot.Y < employee.Y)
            {
                walked = true;
                await CaptureForgeViewport("oldale-escort");
            }
            if (frame % 8 != 0 || !events.CanConfirmDialogue) continue;
            if (!spoke)
            {
                if (events.LastActionSource?.Contains("/OldaleTown_EventScript_MartEmployee/") != true)
                    throw new InvalidOperationException($"Expected authored escort, got {events.LastActionSource}.");
                GD.Print($"ESCORT_DIALOGUE {events.LastActionSource} {events.Snapshot.Dialogue?.Text}");
                await CaptureForgeViewport(reload ? "oldale-repeat" : "oldale-invitation");
                spoke = true;
            }
            TrainerProofKey(Key.Z);
        }
        if (!spoke || walked == reload || events.IsActive || !_session.WorldSnapshot.Flags.Contains(received) ||
            _session.GameState.Inventory.Count(ItemId.Potion) != before + (reload ? 0 : 1))
            throw new InvalidOperationException($"Escort failed at {events.LastActionSource}: {events.Snapshot.LastResult}, {events.ProgramCounter}");
        await WaitForge(() => _session.SaveBlockedReason is null, "finish the escort");
        await ForgeStep(Facing.Down);
        if (!reload)
            await SaveForgeCampaignProof(overwrite: File.Exists(SaveFile));
    }
}

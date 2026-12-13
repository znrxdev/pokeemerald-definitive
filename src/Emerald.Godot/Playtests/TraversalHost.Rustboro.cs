using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private async Task ProveRustboro(string mode)
    {
        const string city = "MAP_RUSTBORO_CITY";
        const string center = city + "_POKEMON_CENTER_1F";
        const string shop = city + "_MART";
        const string package = "campaign-rustborosupplycoop";
        if (_session.Catalogue.Find(shop)?.AdaptedByPackage != package ||
            _session.Catalogue.Find(center)?.AdaptedByPackage != package)
            throw new InvalidOperationException("Both Rustboro services must come from the installed campaign.");

        bool reload = mode == "rustboro-services-reload";
        if (!reload)
        {
            // La única preparación de posición lleva al exterior. Se recorren ambas puertas con entradas normales.
            await WaitForge(() => _session.SaveBlockedReason is null, "restore the starter save");
            _overworldOwner!.EnableDeveloperAccess();
            try { _session.TravelForDevelopment(new(city, 16, 48)); }
            finally { _overworldOwner.DisableDeveloperAccess(); }
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await CaptureForgeViewport("rustboro-exterior");
            await CheckCenterVisit(city, center, "rustboro");
            await CaptureForgeViewport("rustboro-center-exit");
            await TakeServiceDoor(shop);
            await CheckShopCounter(mode, 7, 4, trade: true);
        }

        CheckHealedLead();
        if (_session.Snapshot.Map != shop || _session.Respawn != "HEAL_LOCATION_RUSTBORO_CITY" ||
            _session.GameState.Wallet.Money != 2650 || _session.GameState.Inventory.Count(ItemId.Potion) == 0 ||
            _overworldOwner!.DeveloperAccessEnabled)
            throw new InvalidOperationException($"Expected Rustboro shop, healing point and trade state. Found {_session.Snapshot}, {_session.Respawn}.");

        if (reload)
        {
            await CaptureForgeViewport("rustboro-shop-reloaded");
            await TakeServiceDoor(city);
            if (_session.Snapshot is not { X: 16, Y: 46 })
                throw new InvalidOperationException($"Wrong Supply Coop exit: {_session.Snapshot}.");
            await ForgeStep(Emerald.World.Facing.Down);
            await CaptureForgeViewport("rustboro-shop-exit");
        }
        else
            await SaveForgeCampaignProof(overwrite: true);
        GD.Print($"RUSTBORO_PASS {mode} map={_session.Snapshot.Map} respawn={_session.Respawn}");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();
    }
}

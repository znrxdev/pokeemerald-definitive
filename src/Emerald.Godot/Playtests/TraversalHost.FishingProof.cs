using Godot;
using Emerald.Application;
using Emerald.Core;
using Emerald.World;

public partial class TraversalHost
{
    private async Task ProveFishingLocal(MapPosition? location = null)
    {
        await WaitForge(() => _session.SaveBlockedReason is null, "settle");
        _overworldOwner!.EnableDeveloperAccess();
        try
        {
            _session.TravelForDevelopment(location ?? new("MAP_DEWFORD_TOWN", 13, 9));
            if (location is not null) _session.SetDeveloperLevel(_session.Party.ActiveSlot, 55);
        }
        finally { _overworldOwner.DisableDeveloperAccess(); }
        await WaitForge(() => _session.SaveBlockedReason is null, "arrive");
        var rod = ItemCatalog.ResolveRuntimeId("ITEM_OLD_ROD");
        if (_session.GameState.Inventory.Count(rod) == 0 && !_session.GameState.Inventory.TryAdd(rod, 1)) throw new InvalidOperationException("rod");
        if (location is not null && _session.Catalogue.Find(location.Value.Map)?.OldRodEncounters is null)
            throw new InvalidOperationException("No authored Old Rod table.");

        if (_session.Snapshot.Facing != Facing.Right)
        {
            Inject(nameof(Facing.Right));
            await WaitForge(() => _session.Snapshot.Facing == Facing.Right, "face the water");
            Inject(null);
            await WaitForge(() => _session.SaveBlockedReason is null, "settle turn");
        }
        var menu = _session.Events!.Menus!;
        TrainerProofKey(Key.Enter);
        for (int move = 0; move < 12 && menu.Snapshot.Entries[menu.Snapshot.Selection] != "BAG"; move++)
            TrainerProofKey(Key.Down);
        TrainerProofKey(Key.Z);
        for (int move = 0; move < 5 && menu.Snapshot.Pocket != 4; move++)
            TrainerProofKey(Key.Right);
        for (int move = 0; move < 15 && !menu.Snapshot.Entries[menu.Snapshot.Selection].Contains("Old Rod", StringComparison.OrdinalIgnoreCase); move++)
            TrainerProofKey(Key.Down);
        TrainerProofKey(Key.Z);
        if (menu.Page != "BagAction") throw new InvalidOperationException("No rod action.");
        for (int move = 0; move < 5 && menu.Snapshot.Entries[menu.Snapshot.Selection] != "REGISTER"; move++)
            TrainerProofKey(Key.Right);
        if (menu.Snapshot.Entries[menu.Snapshot.Selection] != "REGISTER") throw new InvalidOperationException("No register action.");
        TrainerProofKey(Key.Z);
        if (_session.GameState.RegisteredKeyItem!=rod) throw new InvalidOperationException("registration failed");
        for (int move = 0; move < 5 && menu.IsOpen; move++) TrainerProofKey(Key.X);
        TrainerProofKey(Key.Shift);
        await WaitForge(() => _session.Fishing?.Phase == FishingPhase.Casting, "cast");
        await CaptureForgeViewport("cast");
        TrainerProofKey(Key.X);
        await WaitForge(() => !_session.FishingOwnsInput, "cancel");
        for (int attempt = 0; attempt < 100; attempt++)
        {
            await WaitForge(() => _session.SaveBlockedReason is null, "settle before recast");
            TrainerProofKey(Key.Shift);
            await WaitForge(() => _session.Fishing?.Phase is FishingPhase.Bite or FishingPhase.NoBite, "bite or no bite");
            if (_session.Fishing?.Phase == FishingPhase.Bite) break;
            TrainerProofKey(Key.Z);
        }
        await WaitForge(() => _session.Fishing?.Phase == FishingPhase.Bite, "find bite");
        await CaptureForgeViewport("bite");
        TrainerProofKey(Key.Z);
        await WaitForWildActions();
        if (location is not null && _session.WildMenu!.Snapshot is not
            { Opponent: (SpeciesId)129 or (SpeciesId)72, OpponentLevel: >= 5 and <= 10 })
            throw new InvalidOperationException("The Old Rod encounter did not match the authored species and levels.");
        await CaptureForgeViewport("battle");
        await FleeProofEncounter();
        await CaptureForgeViewport("returned");
    }

    private async Task WaitForWildActions()
    {
        for (int frame = 0; frame < 750 && (_battleVisual.Busy || _session.WildMenu?.Snapshot.Phase != "Actions"); frame++)
        {
            if (frame % 12 == 0 && _battleVisual.WaitingForConfirmation) TrainerProofKey(Key.Z);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        if (_battleVisual.Busy || _session.WildMenu?.Snapshot.Phase != "Actions") throw new InvalidOperationException("battle menu");
    }

    private async Task FleeProofEncounter()
    {
        var position = _session.WorldSnapshot.Position;
        for (int frame = 0; frame < 1000 && _session.SaveBlockedReason is not null; frame++)
        {
            if (frame % 12 == 0)
            {
                if (_battleVisual.WaitingForConfirmation) TrainerProofKey(Key.Z);
                else if (!_battleVisual.Busy && _session.WildMenu?.Snapshot is {} battle)
                {
                    if (battle.Phase == "Actions") PressBattleCommand(BattleMenuGrid.Toward(battle.ActionSelection, 3));
                    else TrainerProofKey(Key.Z);
                }
            }
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        if (_session.SaveBlockedReason is not null || _session.WorldSnapshot.Position != position)
            throw new InvalidOperationException("The wild battle did not return control to the same cell.");
    }
}

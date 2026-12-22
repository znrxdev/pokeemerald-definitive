using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private const string MuseumCity = "MAP_SLATEPORT_CITY";
    private const string MuseumFirstFloor = "MAP_SLATEPORT_CITY_OCEANIC_MUSEUM_1F";
    private const string MuseumSecondFloor = "MAP_SLATEPORT_CITY_OCEANIC_MUSEUM_2F";
    private const string MuseumDeliveryFlag = "FLAG_DELIVERED_DEVON_GOODS";
    private const string MuseumRoadFlag = "FLAG_HIDE_ROUTE_110_TEAM_AQUA";

    private async Task ProveSlateportMuseum(bool reload)
    {
        var events = _session.Events!;
        var inventory = _session.GameState.Inventory;
        await WaitForge(() => _session.SaveBlockedReason is null, "settle normal Continue");
        if (reload)
        {
            RequireMuseumDelivery();
            if (_session.WorldSnapshot.Position != new MapPosition(MuseumCity, 30, 27))
                throw new InvalidOperationException("The player did not settle outside the museum entrance.");
            await ForgeStep(Facing.Down);
            await CaptureForgeViewport("museum-delivery-reloaded");
            await ProveMuseumRouteToBicycleShop();
            return;
        }

        // Prepare a disposable save before the tested sequence. The proof uses only normal input after this point.
        if (_session.WorldSnapshot.Flags.Contains(MuseumDeliveryFlag) ||
            _session.WorldSnapshot.Flags.Contains("FLAG_DOCK_REJECTED_DEVON_GOODS"))
            throw new InvalidOperationException("Start with a private save before Dock's first conversation.");
        if (inventory.Count(ItemId.DevonParts) == 0 && !inventory.TryAdd(ItemId.DevonParts, 1))
            throw new InvalidOperationException("The fixture could not hold the Devon Parts.");
        await PositionOfflineInteriorFixture(new(MuseumCity, 26, 39));
        const MoveId testMove = MoveId.Thunderbolt;
        byte pp = MoveCatalog.Get(testMove).Pp;
        _overworldOwner!.EnableDeveloperAccess();
        try { _session.SetDeveloperLevel(_session.Party.ActiveSlot, 55); }
        finally { _overworldOwner.DisableDeveloperAccess(); }
        _session.Party.UpdateSlot(_session.Party.ActiveSlot, pokemon => pokemon with
        {
            CurrentHp = pokemon.MaxHp,
            Moves = [new MoveState((int)testMove, pp, pp)]
        });

        const string shipyard = "MAP_SLATEPORT_CITY_STERNS_SHIPYARD_1F";
        await CrossInteriorPortal(Facing.Up, shipyard);
        await WalkForgeRoute(_session.Catalogue.Find(shipyard)!, 4, 5);
        await ForgeCollision(nameof(Facing.Right), "Object");
        await AcknowledgeDewfordInteriorInteraction("museum-dock");
        if (!_session.WorldSnapshot.Flags.Contains("FLAG_DOCK_REJECTED_DEVON_GOODS"))
            throw new InvalidOperationException("Dock did not send the player to Stern.");
        await WalkForgeRoute(_session.Catalogue.Find(shipyard)!, 2, 13);
        await CrossInteriorPortal(Facing.Down, MuseumCity);

        var city = _session.Catalogue.Find(MuseumCity)!;
        await WalkMuseumRoute(city, 30, 27);
        uint money = _session.GameState.Wallet.Money;
        await CrossInteriorPortal(Facing.Up, MuseumFirstFloor);
        if (events.AuthoredChoice is null && !events.IsActive)
        {
            Inject(nameof(Facing.Up));
            await WaitForge(() => events.IsActive, "step onto the fee trigger");
            Inject(null);
        }
        await AdvanceMuseumUntil(() => events.AuthoredChoice is not null && events.Snapshot.Dialogue?.TextComplete == true,
            "show the museum admission choice");
        var choice = events.AuthoredChoice!;
        if (choice.Options[choice.Selection].Label != "Yes")
            throw new InvalidOperationException("The museum entry did not offer the expected choice.");
        await CaptureForgeViewport("museum-entry-choice");
        TrainerProofKey(Key.Z);
        await AdvanceMuseumUntil(() => _session.SaveBlockedReason is null && !events.RequiresNeutralInput, "pay the museum fee");
        if (_session.GameState.Wallet.Money != money - 50)
            throw new InvalidOperationException("The museum did not collect the exact entry price once.");

        var first = _session.Catalogue.Find(MuseumFirstFloor)!;
        await WalkForgeRoute(first, 6, 2);
        await CrossInteriorPortal(Facing.Up, MuseumSecondFloor);
        var second = _session.Catalogue.Find(MuseumSecondFloor)!;
        await WalkMuseumRoute(second, 13, 5);
        await ForgeCollision(nameof(Facing.Down), "Object");
        TrainerProofKey(Key.Z);
        var trainers = events.TrainerBattles!;
        for (int fight = 1; fight <= 2; fight++)
        {
            await AdvanceMuseumUntil(() => trainers.Phase == TrainerCampaignPhase.Active, $"start the actual Aqua battle {fight}");
            var expectedParty = fight == 1 ? new[] { (SpeciesId.Carvanha, 15) }
                : [(SpeciesId.Zubat, 14), (SpeciesId.Carvanha, 14)];
            var actualParty = trainers.ActiveSession!.TrainerParty.Slots.OfType<PartyPokemon>()
                .Select(member => (member.Pokemon.Species, (int)member.Pokemon.Level));
            if (trainers.Request?.TrainerSymbol.EndsWith($"museum-grunt-{fight}", StringComparison.Ordinal) != true ||
                !actualParty.SequenceEqual(expectedParty))
                throw new InvalidOperationException($"The museum started the wrong trainer party for battle {fight}.");
            if (inventory.Count(ItemId.DevonParts) != 1 || _session.WorldSnapshot.Flags.Contains(MuseumDeliveryFlag))
                throw new InvalidOperationException("The handoff occurred before both real victories.");
            await WinForgeTrainerBattle(events, testMove, defeatText: null, $"museum-aqua-{fight}");
        }
        await AdvanceMuseumUntil(() => events.IsActive == false && _session.SaveBlockedReason is null && !events.RequiresNeutralInput,
            "finish Stern's handoff and release the field");
        RequireMuseumDelivery();
        await CaptureForgeViewport("museum-stern-complete");
        await WalkMuseumRoute(second, 6, 2);
        await CrossInteriorPortal(Facing.Up, MuseumFirstFloor);
        if (_session.WorldSnapshot.Position.Y == 1)
            await ForgeStep(Facing.Down);
        await WalkForgeRoute(first, 9, 7);
        await CrossInteriorPortal(Facing.Down, MuseumCity);
        if (_session.WorldSnapshot.Position.Y == 26)
            await ForgeStep(Facing.Down);
        if (_session.WorldSnapshot.Position != new MapPosition(MuseumCity, 30, 27))
            throw new InvalidOperationException("The player did not settle outside the museum entrance.");
        await SaveForgeCampaignProof(overwrite: true);

        void RequireMuseumDelivery()
        {
            if (inventory.Count(ItemId.DevonParts) != 0 ||
                !_session.WorldSnapshot.Flags.Contains(MuseumDeliveryFlag) ||
                !_session.WorldSnapshot.Flags.Contains(MuseumRoadFlag))
                throw new InvalidOperationException("The parts, museum completion and road unlock did not persist together.");
        }
    }

    private async Task ProveMuseumRouteToBicycleShop()
    {
        const string routeId = "MAP_ROUTE110";
        const string cityId = "MAP_MAUVILLE_CITY";
        const string shopId = "MAP_MAUVILLE_CITY_BIKE_SHOP";
        var events = _session.Events!;
        await WalkMuseumRoute(_session.Catalogue.Find(MuseumCity)!, 17, 0);
        await CrossInteriorPortal(Facing.Up, routeId);
        if (_session.Actors.Any(actor => !actor.IsInvisible && actor.LocalId.StartsWith("aqua-queue-", StringComparison.Ordinal)))
            throw new InvalidOperationException("The delivery did not clear the Aqua queue in Route 110.");
        // Cross both underpasses with normal walking. The runtime preserves the entering
        // elevation across mixed-height cells, so the ordinary Forge BFS cannot plan their exits.
        (Facing Direction, int Length)[] footpath =
        [
            (Facing.Up, 10), (Facing.Left, 4), (Facing.Up, 3), (Facing.Left, 3), (Facing.Up, 11),
            (Facing.Right, 1), (Facing.Up, 4), (Facing.Right, 22), (Facing.Up, 31), (Facing.Left, 1),
            (Facing.Up, 1), (Facing.Left, 26), (Facing.Up, 1), (Facing.Left, 1), (Facing.Up, 19),
            (Facing.Right, 2), (Facing.Up, 1), (Facing.Right, 5), (Facing.Up, 18)
        ];
        bool rivalIntegrated = _session.Catalogue.Find(routeId)!.CoordEvents.Any(trigger =>
            trigger.Script.EndsWith(":route110-rival-1", StringComparison.Ordinal));
        foreach (var (direction, length) in footpath)
        for (int step = 0; step < length; step++)
        {
            if (rivalIntegrated && direction == Facing.Up && _session.WorldSnapshot.Position == new MapPosition(routeId, 33, 57))
            {
                Inject(nameof(Facing.Up));
                await WaitForge(() => events.IsActive, "trigger the rival on the normal road north");
                Inject(null);
                await ResolveDynamoRival();
            }
            else await ForgeStep(direction);
        }
        if (rivalIntegrated && _session.GameState.Inventory.Count(ItemId.DowsingMachine) != 1)
            throw new InvalidOperationException("The ordinary route did not deliver the rival reward.");
        if (_session.WorldSnapshot.Position != new MapPosition(routeId, 12, 0))
            throw new InvalidOperationException($"The Route 110 footpath changed: {_session.WorldSnapshot.Position}.");
        await CaptureForgeViewport("museum-route110-north");
        await CrossInteriorPortal(Facing.Up, cityId);
        var city = _session.Catalogue.Find(cityId)!;
        await WalkForgeRoute(city, 35, 6);
        await CrossInteriorPortal(Facing.Up, shopId);
        await WalkForgeRoute(_session.Catalogue.Find(shopId)!, 3, 5);
        await ForgeCollision(nameof(Facing.Left), "Object");
        if (_session.GameState.Inventory.Count(ItemCatalog.MachBike) != 0)
            throw new InvalidOperationException("The test save must enter the shop without a Mach Bike.");
        TrainerProofKey(Key.Z);
        await SelectOption("Yes");
        await SelectOption("Mach Bike");
        await AdvanceMuseumUntil(() => !events.IsActive && !events.RequiresNeutralInput && _session.SaveBlockedReason is null,
            "finish receiving the bicycle");
        if (_session.GameState.Inventory.Count(ItemCatalog.MachBike) != 1 ||
            !_session.WorldSnapshot.Flags.Contains("FLAG_RECEIVED_BIKE"))
            throw new InvalidOperationException("Rydel did not grant the bicycle from the normal campaign.");
        await CaptureForgeViewport("museum-route110-bike-shop");
        await ForgeStep(Facing.Right);

        async Task SelectOption(string label)
        {
            await AdvanceMuseumUntil(() => events.AuthoredChoice is not null && events.Snapshot.Dialogue?.TextComplete == true,
                "show the shop choice " + label);
            var choice = events.AuthoredChoice!;
            if (choice.Options[choice.Selection].Label != label)
                throw new InvalidOperationException("Unexpected selection in the shop: " + label);
            TrainerProofKey(Key.Z);
            await WaitForge(() => events.AuthoredChoice?.Revision != choice.Revision, "confirm the shop choice");
        }
    }

    private async Task AdvanceMuseumUntil(Func<bool> ready, string description)
    {
        var events = _session.Events!;
        for (int frame = 0; frame < 4800; frame++)
        {
            if (ready()) return;
            if (frame % 8 == 0 && (_battleVisual.WaitingForConfirmation || events.CanConfirmDialogue))
                TrainerProofKey(Key.Z);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        await CaptureForgeViewport("museum-stalled");
        var snapshot = events.Snapshot;
        throw new InvalidOperationException($"The campaign did not {description}. {snapshot.Phase} {snapshot.LastResult}; " +
            $"active={snapshot.Active}, canConfirm={events.CanConfirmDialogue}, input={_session.SaveBlockedReason}; " +
            $"dialogue={snapshot.Dialogue?.MessageId} {snapshot.Dialogue?.TextComplete} {snapshot.Dialogue?.RawText}; " +
            $"signals={string.Join(" | ", events.Signals.TakeLast(8))}");
    }

    private Task WalkMuseumRoute(WorldMap map, int x, int y)
    {
        // Keep visible blockers. Hidden actors remain in the map definition for earlier saves.
        var occupied = _session.Actors.Where(actor => !actor.IsInvisible && actor.Map == map.Id).ToArray();
        var live = map.Objects.Join(occupied, actor => actor.LocalId, actor => actor.LocalId,
            (actor, actual) => actor with { X = actual.X, Y = actual.Y }).ToArray();
        return WalkForgeRoute(map with { Objects = live }, x, y, MuseumStep);
    }

    private async Task MuseumStep(Facing direction)
    {
        var events = _session.Events!;
        long before = _session.Snapshot.StepId;
        Inject(direction.ToString());
        await WaitForge(() => _session.Snapshot.StepId > before, $"start {direction} step");
        Inject(null);
        await WaitForge(() => events.IsActive || _session.SaveBlockedReason is null, $"settle {direction} step");
        if (!events.IsActive) return;
        if (events.Snapshot.EventId != "EventScript_SprayWoreOff")
            throw new InvalidOperationException($"Unexpected event while walking: {events.Snapshot.Dialogue?.RawText}");
        await AdvanceMuseumUntil(() => _session.SaveBlockedReason is null && !events.RequiresNeutralInput,
            "acknowledge the expired Repel");
    }
}

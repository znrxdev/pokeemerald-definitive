using Emerald.Application;
using Emerald.Battle;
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
            await TakeOldaleDoor(OldaleTown);
        }
        else if (_forgeLaunch is null)
        {
            await TakeOldaleDoor("MAP_LITTLEROOT_TOWN");
            await VisitOldaleMap("MAP_ROUTE101", 11, 0, Facing.Up);
            await VisitOldaleMap(OldaleTown, 10, 0, Facing.Up);
        }

        // Studio abre el punto de aparición del mapa. El jugador llega andando hasta la conversación.
        await WalkOldale(14, 11);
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
                await VisitOldaleCenter();
            await TakeOldaleDoor(OldaleMart);
            await FaceOldaleCounter(1, 5);
            TrainerProofKey(Key.Z);
            var events = _session.Events!;
            await WaitForge(() => events.Snapshot.Dialogue is { TextComplete: true }, "meet the clerk through the counter", 500);
            await CaptureForgeViewport(mode + "-clerk");
            for (int i = 0; i < 300 && !events.Menus001!.IsOpen; i++)
            {
                if (i % 8 == 0 && events.CanConfirmDialogue)
                    TrainerProofKey(Key.Z);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            }
            if (!events.Menus001!.IsOpen)
                throw new InvalidOperationException($"Oldale clerk did not open the shop: {events.Snapshot.LastResult}.");
            await CaptureForgeViewport(mode + "-mart");
            if (mode is "oldale-services" or "oldale-shop")
                await TradeInOldale(mode == "oldale-shop");
            TrainerProofKey(Key.X);
            for (int i = 0; i < 450 && _session.SaveBlockedReason is not null; i++)
            {
                if (i % 8 == 0 && events.CanConfirmDialogue)
                    TrainerProofKey(Key.Z);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            }
            await WaitForge(() => _session.SaveBlockedReason is null, "return control after closing the shop");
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
        if (!reload)
            await TakeOldaleDoor(OldaleTown);
        var employee = _session.Actors.Single(actor => actor.LocalId == "LOCALID_OLDALE_MART_EMPLOYEE");
        await WalkOldale(employee.X, employee.Y + 2);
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
            await SaveForgeCampaignProof(overwrite: true);
    }

    private async Task FaceOldaleCounter(int x, int y)
    {
        await WalkOldale(x, y);
        Inject(nameof(Facing.Up));
        await WaitForge(() => _session.Snapshot is { Facing: Facing.Up, Phase: "Blocked" }, "face the counter");
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle at the counter");
    }

    private async Task TradeInOldale(bool edited)
    {
        var menu = _session.Events!.Menus001!;
        var state = _session.GameState;
        var before = state.Wallet.Money;
        var potions = state.Inventory.Count(ItemId.Potion);
        if (!edited && before != 3000)
            throw new InvalidOperationException($"Expected the rescue save with 3000, found {before}.");

        await Press(Key.Z, "Buy");
        var stock = menu.Snapshot.Commerce!.Stock.Select(row => row.Item).ToArray();
        var expected = SourceShopCatalog.Select(OldaleMart, flag => _session.WorldSnapshot.Flags.Contains(flag));
        var authored = _session.Catalogue.Find(OldaleMart)?.StockForStage(expected.RequiredFlag)
            ?? throw new InvalidOperationException("The loaded shop is missing its Forge inventory.");
        int potion = Array.IndexOf(stock, ItemId.Potion);
        bool unchanged = stock.SequenceEqual(expected.Items.Select(ItemCatalog.ResolveRuntimeId));
        if (potion < 0 || !stock.SequenceEqual(authored) || unchanged == edited)
            throw new InvalidOperationException($"Unexpected stock for {expected.Label}, edited={edited}: {string.Join(", ", stock)}.");
        GD.Print($"OLDALE_STOCK edited={edited} items={string.Join(",", stock)}");
        await CaptureForgeViewport("oldale-stock");
        for (int i = 0; i < potion; i++)
            await Press(Key.Down, "Buy");
        await Press(Key.Z, "Quantity");
        await Press(Key.Up, "Quantity");
        await Press(Key.Z, "Confirm");
        await CaptureForgeViewport("oldale-buy");
        await Press(Key.Z, "Notice");
        if (state.Inventory.Count(ItemId.Potion) != potions + 2 || state.Wallet.Money != before - 400)
            throw new InvalidOperationException("Buying two Potions must cost 400.");
        await Press(Key.Z, "Buy");
        await Press(Key.X, "Notice");
        await Press(Key.Z, "Mart");
        await Press(Key.Down, "Mart");
        await Press(Key.Z, "Sell");
        var bag = menu.Snapshot;
        int slot = Array.FindIndex(bag.Items.ToArray(), item => item.Id == ItemId.Potion);
        if (slot < 0)
            throw new InvalidOperationException("The purchased Potions are absent from the Sell list.");
        for (int i = 0; i < Math.Abs(slot - bag.Selection); i++)
            await Press(slot > bag.Selection ? Key.Down : Key.Up, "Sell");
        if (bag.Items[slot].Quantity > 1)
            await Press(Key.Z, "Quantity");
        await Press(Key.Z, "Confirm");
        await CaptureForgeViewport("oldale-sell");
        await Press(Key.Z, "Notice");
        if (state.Inventory.Count(ItemId.Potion) != potions + 1 || state.Wallet.Money != before - 350)
            throw new InvalidOperationException("Selling one Potion must return 50.");
        await Press(Key.Z, "Sell");
        await Press(Key.X, "Notice");
        await Press(Key.Z, "Mart");
        GD.Print($"OLDALE_TRADE money={state.Wallet.Money} potions={state.Inventory.Count(ItemId.Potion)}");

        async Task Press(Key key, string next)
        {
            string previous = menu.Page;
            TrainerProofKey(key);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (menu.Page != next)
                throw new InvalidOperationException($"{previous} + {key} entered {menu.Page} instead of {next}.");
        }
    }

    private async Task VisitOldaleCenter()
    {
        await TakeOldaleDoor("MAP_OLDALE_TOWN_POKEMON_CENTER_1F");
        await FaceOldaleCounter(7, 4);
        // Solo preparamos el daño en la partida privada. Cada respuesta y la curación pasan por la interfaz real.
        _session.Party.UpdateSlot(0, member => member with
        {
            CurrentHp = 1,
            Status = new(PrimaryStatusCondition.Paralysis),
            Moves = member.Moves.Select(move => move with { CurrentPp = 0 }).ToArray()
        });
        await AnswerOldaleNurse(false);
        if (_session.Party.Slots[0] is not { CurrentHp: 1, Status.Condition: PrimaryStatusCondition.Paralysis } hurt ||
            hurt.Moves.Any(move => move.CurrentPp != 0))
            throw new InvalidOperationException("Declining treatment changed the party.");
        await AnswerOldaleNurse(true);
        CheckHealedLead();
        await TakeOldaleDoor(OldaleTown);
    }

    private void CheckHealedLead()
    {
        var lead = _session.Party.Slots[0]!;
        if (lead.CurrentHp != lead.MaxHp || lead.Status.Condition != PrimaryStatusCondition.None ||
            lead.Moves.Any(move => move.CurrentPp != move.MaxPp))
            throw new InvalidOperationException("The nurse did not restore HP, PP and status.");
    }

    private async Task AnswerOldaleNurse(bool accept)
    {
        var events = _session.Events!;
        TrainerProofKey(Key.Z);
        await WaitForge(() => events.IsActive, "start the nurse conversation");
        bool answered = false, flashing = false, fanfare = false;
        for (int frame = 0; frame < 1400 && events.IsActive; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (!flashing && events.PokemonCenterHeal005 is { MonitorVisible: true })
            {
                flashing = true;
                await CaptureForgeViewport("oldale-healing");
            }
            fanfare |= events.Fanfare?.Snapshot is { Identity: "MUS_HEAL", TaskActive: true };
            if (frame % 8 != 0)
                continue;
            if (events.Choice is { } choice)
            {
                if (choice.Yes != accept)
                    TrainerProofKey(Key.Down);
                else
                {
                    await CaptureForgeViewport(accept ? "oldale-nurse-yes" : "oldale-nurse-no");
                    TrainerProofKey(Key.Z);
                    answered = true;
                }
            }
            else if (events.CanConfirmDialogue)
                TrainerProofKey(Key.Z);
        }
        await WaitForge(() => _session.SaveBlockedReason is null && !events.RequiresNeutralInput, "leave the nurse conversation");
        if (!answered || flashing != accept || fanfare != accept)
            throw new InvalidOperationException($"Nurse accept={accept}, choice={answered}, animation={flashing}, fanfare={fanfare}.");
        GD.Print($"OLDALE_NURSE accepted={accept} animation={flashing} fanfare={fanfare}");
    }

    // Las salidas de tienda se pisan en una dirección concreta. El trazador de campaña
    // conoce estas flechas y evita los actores en su posición actual, aunque estén paseando.
    private async Task WalkOldale(int x, int y)
    {
        for (int step = 0; step < 60; step++)
        {
            if (_session.Snapshot.X == x && _session.Snapshot.Y == y)
                return;
            var direction = StoryReplay066.Toward(_session, x, y)
                ?? throw new InvalidOperationException($"No direction towards ({x},{y}).");
            await ForgeStep(direction);
        }
        throw new InvalidOperationException($"Could not reach ({x},{y}) from {_session.Snapshot}.");
    }

    private Task TakeOldaleDoor(string destination)
    {
        var map = _session.Catalogue.Find(_session.Snapshot.Map)!;
        var door = map.Warps.First(warp => warp.DestinationMap == destination);
        return VisitOldaleMap(destination, door.X, door.Y);
    }

    // El recorrido parte del guardado real del rescate. Los encuentros de la ruta siguen activos.
    private async Task VisitOldaleMap(string destination, int x, int y, Facing? crossing = null)
    {
        var events = _session.Events!;
        for (int frame = 0; frame < 4000; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var view = _session.Snapshot;
            if (view.Map == destination)
            {
                Inject(null);
                await WaitForge(() => _session.SaveBlockedReason is null, "finish entering " + destination, 450);
                return;
            }
            if (_battleVisual003.Busy || _session.WildMenu is not null)
            {
                Inject(null);
                if (frame % 8 != 0)
                    continue;
                if (_battleVisual003.WaitingForConfirmation)
                    TrainerProofKey(Key.Z);
                else if (!_battleVisual003.Busy && _session.WildMenu is { } wild)
                {
                    var battle = wild.Snapshot;
                    TrainerProofKey(battle.Phase == "Actions" && battle.ActionSelection != 3
                        ? battle.ActionSelection < 2 ? Key.Down : Key.Right : Key.Z);
                }
                continue;
            }
            if (events.IsActive || events.RequiresNeutralInput || _session.WildRequiresNeutralInput ||
                _session.Lifecycle?.InputLocked == true || _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput)
            {
                Inject(null);
                if (frame % 8 == 0 && events.CanConfirmDialogue)
                    TrainerProofKey(Key.Z);
                continue;
            }
            if (view.RemainingTicks == 0)
            {
                var direction = view.X == x && view.Y == y && crossing is not null
                    ? crossing : StoryReplay066.Toward(_session, x, y);
                Inject(direction?.ToString());
            }
        }
        throw new InvalidOperationException($"Could not enter {destination}: {_session.Snapshot}, {events.Snapshot.LastResult}.");
    }
}

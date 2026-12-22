using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private Sprite2D? _developerCollision;
    private string? _developerCollisionMap;

    private void ShowDeveloperMap() => _developerFieldMenu!.ShowEntries(DeveloperText.Map,
    [
        new(DeveloperText.FastTravel, DeveloperText.FastTravelDetails, ShowDeveloperDestinations),
        new(DeveloperText.CurrentMap, DeveloperText.CurrentMapDetails, ShowDeveloperMapInfo),
        new(DeveloperText.WarpCoordinates, DeveloperText.WarpCoordinatesDetails, ShowDeveloperCoordinates),
        new(DeveloperText.CollisionViewer, DeveloperText.CollisionViewerDetails, ToggleDeveloperCollision)
    ], ShowDeveloperTools);

    private void ShowDeveloperDestinations() => _developerFieldMenu!.ShowEntries(DeveloperText.FastTravel,
        _session.DeveloperDestinations().Select(destination => new DeveloperMenuEntry(destination.Name,
            $"{destination.Position.Map} ({destination.Position.X}, {destination.Position.Y})",
            () => DeveloperWarp(destination.Position), destination.Position.Map)).ToArray(), ShowDeveloperMap,
        DeveloperText.NoDestinations, filterable: true);

    private void DeveloperWarp(MapPosition destination)
    {
        TransferFromDeveloperMenu(() => _session.TravelForDevelopment(destination));
        _departingActorSprites.Clear();
    }

    private void ShowDeveloperCoordinates()
    {
        var current = _session.Snapshot;
        if (_session.Catalogue.Find(current.Map) is not { } map) return;
        string name = _session.SaveLocationName(map.Id);
        _developerFieldMenu!.ShowNumber(DeveloperText.WarpX, name, current.X, 0, map.Width - 1, x =>
            _developerFieldMenu.ShowNumber(DeveloperText.WarpY, name, current.Y, 0, map.Height - 1,
                y => DeveloperWarp(new(map.Id, (ushort)x, (ushort)y)), ShowDeveloperCoordinates), ShowDeveloperMap);
    }

    private void ShowDeveloperMapInfo()
    {
        var current = _session.Snapshot;
        if (_session.Catalogue.Find(current.Map) is not { } map) return;
        _developerFieldMenu!.ShowEntries(DeveloperText.CurrentMap,
        [
            new(DeveloperText.Value(DeveloperText.Tile, $"({current.X}, {current.Y})"), DeveloperText.TileDetails(
                map.Id, current.Elevation, map.Cell(current.X, current.Y)?.Collision), null),
            new(DeveloperText.Connections, DeveloperText.CurrentMapDetails, () => _developerFieldMenu.ShowEntries(
                DeveloperText.Connections, map.Connections.Select(connection => new DeveloperMenuEntry(
                    DeveloperText.Value(connection.Direction.ToString(), DeveloperMapName(connection.DestinationMap)),
                    DeveloperText.ConnectionDetails(connection.DestinationMap, connection.Offset), null)).ToArray(),
                ShowDeveloperMapInfo, DeveloperText.NoConnections)),
            new(DeveloperText.Warps, DeveloperText.CurrentMapDetails, () => _developerFieldMenu.ShowEntries(
                DeveloperText.Warps, map.Warps.Select(warp => new DeveloperMenuEntry(
                    $"({warp.X}, {warp.Y})  →  {DeveloperMapName(warp.DestinationMap)}",
                    _session.Catalogue.Find(warp.DestinationMap) is not null
                        ? DeveloperText.WarpDetails(warp.DestinationMap, warp.DestinationWarpId) : DeveloperText.UnavailableMapTarget,
                    null)).ToArray(), ShowDeveloperMapInfo, DeveloperText.NoWarps))
        ], ShowDeveloperMap);
    }

    private string DeveloperMapName(string map) =>
        _session.Catalogue.Find(map) is null ? map : _session.SaveLocationName(map);

    private void ToggleDeveloperCollision()
    {
        if (_developerCollision is null)
        {
            _developerCollision = new() { Centered = false, ZIndex = 24, Scale = new(16, 16),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest };
            _viewport.AddChild(_developerCollision);
        }
        else _developerCollision.Visible = !_developerCollision.Visible;
        UpdateDeveloperCollision();
        _developerFieldMenu!.Status(_developerCollision.Visible ? DeveloperText.CollisionShown : DeveloperText.CollisionHidden);
    }

    private void UpdateDeveloperCollision()
    {
        if (_developerCollision is not { Visible: true } overlay) return;
        if (!ShowFieldDeveloperOptions)
        {
            overlay.Hide();
            return;
        }
        string id = _session.Snapshot.Map;
        if (_developerCollisionMap == id || _session.Catalogue.Find(id) is not { } map) return;
        using var image = Image.CreateEmpty(map.Width, map.Height, false, Image.Format.Rgba8);
        var blocked = new Color(0.76f, 0.08f, 0.12f, 0.39f);
        var unsupported = new Color(0.94f, 0.58f, 0.10f, 0.32f);
        foreach (var coordinate in map.Cells)
        {
            var cell = _session.EffectiveCell(coordinate.X, coordinate.Y) ?? coordinate;
            if (cell.Collision != 0) image.SetPixel(cell.X, cell.Y, blocked);
            else if (!TerrainRules.SupportsWalking(cell)) image.SetPixel(cell.X, cell.Y, unsupported);
        }
        var previous = overlay.Texture;
        overlay.Texture = ImageTexture.CreateFromImage(image);
        var placement = _placements[id];
        overlay.Position = new(placement.X, placement.Y);
        _developerCollisionMap = id;
        previous?.Dispose();
    }

    private void ShowDeveloperInventory() => _developerFieldMenu!.ShowEntries(DeveloperText.Inventory,
    [
        new(DeveloperText.AddItem, DeveloperText.ChooseAvailableItem, () => ShowDeveloperItems(DeveloperText.AddItem, _ => true)),
        new(DeveloperText.RemoveItem, DeveloperText.ChooseOwnedItem, () => ShowDeveloperItems(DeveloperText.RemoveItem,
            item => _session.GameState.Inventory.Count(item.Item) > 0, remove: true)),
        new(DeveloperText.RefillSupplies, DeveloperText.RefillSuppliesDetails, () => ApplyDeveloperTool(_session.SupplyDeveloperParty, DeveloperText.SuppliesRestocked)),
        new(DeveloperText.SetMoney, DeveloperText.InventoryDetails, ShowDeveloperMoney),
        new(DeveloperText.GiveTm, DeveloperText.ChooseAvailableItem, () => ShowDeveloperItems(DeveloperText.GiveTm,
            item => item.Pocket == "POCKET_TM_HM")),
        new(DeveloperText.KeyItems, DeveloperText.ChooseAvailableItem, () => ShowDeveloperItems(DeveloperText.KeyItems,
            item => item.Pocket == "POCKET_KEY_ITEMS")),
        new(DeveloperText.TestItems, DeveloperText.ChooseAvailableItem, () => ShowDeveloperItems(DeveloperText.TestItems,
            item => item.Item is ItemId.ThunderStone or ItemId.Manectite or ItemId.MegaRing || TraversalSession.CanDeveloperHoldItem(item.Item)))
    ], ShowDeveloperTools);

    private void ShowDeveloperMoney() => _developerFieldMenu!.ShowNumber(DeveloperText.SetMoney, DeveloperText.InventoryDetails,
        (int)_session.GameState.Wallet.Money, 0, (int)WalletState.MaxMoney, amount =>
        {
            _session.SetDeveloperMoney((uint)amount);
            ShowDeveloperInventory();
            _developerFieldMenu.Status(DeveloperText.MoneySet);
        }, ShowDeveloperInventory);

    private void ShowDeveloperItems(string title, Func<CampaignItemDefinition, bool> include, bool remove = false)
    {
        void CloseItem() => ShowDeveloperItems(title, include, remove);
        var bag = _session.GameState.Inventory;
        _developerFieldMenu!.ShowEntries(title, _session.DeveloperBagItems().Where(include)
            .Select(item => new DeveloperMenuEntry(DeveloperText.ItemQuantity(item.Name, bag.Count(item.Item)),
                item.Description.Replace('\n', ' '), () => ShowDeveloperItemQuantity(item, remove, CloseItem), item.Pocket))
            .ToArray(), ShowDeveloperInventory, DeveloperText.NoItems, filterable: true);
    }

    private void ShowDeveloperItemQuantity(CampaignItemDefinition item, bool remove, Action back)
    {
        ushort count = _session.GameState.Inventory.Count(item.Item);
        if (!remove && item.Pocket == "POCKET_KEY_ITEMS" && count > 0)
        {
            _developerFieldMenu!.Status(DeveloperText.KeyItemLimit);
            return;
        }
        int maximum = remove ? count : item.Pocket == "POCKET_KEY_ITEMS" ? 1 : 999;
        if (maximum == 0) return;
        _developerFieldMenu!.ShowNumber(DeveloperText.Quantity, item.Name, 1, 1, maximum, quantity =>
        {
            if (remove)
            {
                _developerFieldMenu.ShowEntries(DeveloperText.ConfirmRemoval,
                [
                    new(DeveloperText.Cancel, DeveloperText.KeepItems, back),
                    new(DeveloperText.RemoveItem, DeveloperText.ItemQuantity(item.Name, quantity), () =>
                    {
                        _session.RemoveDeveloperBagItem(item.Item, (ushort)quantity);
                        back();
                        _developerFieldMenu.Status(DeveloperText.ItemRemoved);
                    })
                ], back, rememberSelection: false);
            }
            else
            {
                _session.AddDeveloperBagItem(item.Item, (ushort)quantity);
                back();
                _developerFieldMenu.Status(DeveloperText.ItemAdded);
            }
        }, back);
    }

    private void ShowDeveloperProgression() => _developerFieldMenu!.ShowEntries(DeveloperText.Progression,
    [
        new(DeveloperText.Badges, DeveloperText.ProgressionDetails, () => ShowDeveloperFlags(DeveloperText.Badges,
            flag => flag.StartsWith("FLAG_BADGE", StringComparison.Ordinal) ||
                flag is "FLAG_SYS_B_DASH" or "FLAG_SYS_POKEDEX_GET" or "FLAG_ADVENTURE_STARTED")),
        new(DeveloperText.GrantFieldBadge, DeveloperText.GrantFieldBadgeDetails, ShowDeveloperFieldBadges),
        new(DeveloperText.WorldFlags, DeveloperText.ActiveFlag, () => ShowDeveloperFlags(DeveloperText.WorldFlags, _ => true)),
        new(DeveloperText.WorldVariables, DeveloperText.CampaignVariable, ShowDeveloperVariables),
        new(DeveloperText.TrainerStates, DeveloperText.ProgressionDetails, ShowDeveloperTrainers),
        new(DeveloperText.EventState, DeveloperText.ProgressionDetails, ShowDeveloperEvent)
    ], ShowDeveloperTools);

    private void ShowDeveloperFieldBadges() => _developerFieldMenu!.ShowEntries(DeveloperText.GrantFieldBadge,
        Enumerable.Range(1, 8).Select(badge => new DeveloperMenuEntry(
            $"Badge {badge}", DeveloperText.GrantFieldBadgeDetails, () =>
            {
                _session.GrantDeveloperFieldBadge(badge);
                ShowDeveloperProgression();
                _developerFieldMenu.Status(DeveloperText.FieldBadgeGranted);
            })).ToArray(), ShowDeveloperProgression);

    private void ShowDeveloperFlags(string title, Func<string, bool> include) => _developerFieldMenu!.ShowEntries(title,
        _session.WorldSnapshot.Flags.Where(include).Order(StringComparer.Ordinal)
            .Select(flag => new DeveloperMenuEntry(flag, DeveloperText.ActiveFlag, null)).ToArray(),
        ShowDeveloperProgression, DeveloperText.NoMapState, filterable: true);

    private void ShowDeveloperVariables() => _developerFieldMenu!.ShowEntries(DeveloperText.WorldVariables,
        _session.WorldSnapshot.Vars.OrderBy(variable => variable.Key, StringComparer.Ordinal)
            .Select(variable => new DeveloperMenuEntry(DeveloperText.Value(variable.Key, variable.Value),
                DeveloperText.CampaignVariable, null)).ToArray(), ShowDeveloperProgression, DeveloperText.NoMapState, filterable: true);

    private void ShowDeveloperTrainers()
    {
        var flags = _session.WorldSnapshot.Flags;
        var entries = ProjectTrainerCatalog.Trainers.OrderBy(trainer => trainer.Name, StringComparer.OrdinalIgnoreCase)
            .Select(trainer => new DeveloperMenuEntry(
                trainer.Symbol.EndsWith("_REMATCH", StringComparison.Ordinal) ? DeveloperText.TrainerRematch(trainer.Name) : trainer.Name,
                DeveloperText.Value(trainer.DefeatFlag, flags.Contains(trainer.DefeatFlag)
                    ? DeveloperText.TrainerDefeated : DeveloperText.TrainerPending), null, trainer.Symbol))
            .Concat(flags.Where(flag => flag.StartsWith("FLAG_NATIVE_BIT_", StringComparison.Ordinal)).Order(StringComparer.Ordinal)
                .Select(flag => new DeveloperMenuEntry(flag, DeveloperText.ActiveFlag, null))).ToArray();
        _developerFieldMenu!.ShowEntries(DeveloperText.TrainerStates, entries, ShowDeveloperProgression,
            DeveloperText.NoMapState, filterable: true);
    }

    private void ShowDeveloperEvent()
    {
        var state = _session.Events?.Snapshot;
        var entries = state is null ? [] : new DeveloperMenuEntry[]
        {
            new(state.EventId ?? DeveloperText.NoActiveEvent, state.Phase, null),
            new(DeveloperText.LastEventResult, state.LastResult, null)
        };
        _developerFieldMenu!.ShowEntries(DeveloperText.EventState, entries, ShowDeveloperProgression, DeveloperText.NoActiveEvent);
    }
}

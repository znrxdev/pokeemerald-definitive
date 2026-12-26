using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;
using File = System.IO.File;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private const string ForgeProofGarden = "MAP_FORGE_GARDEN";
    private const string ForgeProofTerrace = "MAP_FORGE_TERRACE";
    private const string ForgeProofCabin = "MAP_FORGE_CABIN";
    private const string CompositionDemo = "forge-creekside-composition";
    private static string ForgeProofFlag => NativeWorldAdapter.FlagKey("met-guide");
    private static string TrailNotice => NativeWorldAdapter.VariableKey("read-trail-notice");

    private async void RunForgeProof(string mode)
    {
        try
        {
            await WaitForge(() => _session.SaveBlockedReason is null, "settle package spawn");
            if (mode is "acro-terrain" or "acro-terrain-reload")
            {
                await ProveAcroTerrain(mode == "acro-terrain-reload");
                GD.Print($"FORGE_PLAYTEST PASS {mode}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (mode is "dynamo-gym-switches" or "dynamo-gym-switches-reload")
            {
                await ProveDynamoGymSwitches(mode.EndsWith("-reload", StringComparison.Ordinal));
                return;
            }
            if (mode is "bike-shop" or "bike-shop-reload")
            {
                await ProveBikeShop(mode == "bike-shop-reload");
                return;
            }
            if (mode == "authored-wild")
            {
                await ProveAuthoredWildBattle();
                return;
            }
            if (mode is "house-visit" or "house-observe")
            {
                await ProveHouseVisit(mode == "house-observe");
                return;
            }
            if (mode == "pokemon-selection")
            {
                await ProvePokemonSelection();
                return;
            }
            if (mode is "courier" or "courier-reload")
            {
                await ProveCourier(mode == "courier-reload");
                return;
            }
            if (mode is "requirements" or "requirements-reload")
            {
                await ProveRequirements(mode == "requirements-reload");
                return;
            }
            if (mode.StartsWith("oldale-", StringComparison.Ordinal))
            {
                await ProveOldale(mode);
                return;
            }
            if (mode.StartsWith("sequence-", StringComparison.Ordinal))
            {
                await ProveForgeNativeCampaign(mode);
                return;
            }
            if (mode.StartsWith("woods-", StringComparison.Ordinal))
            {
                await ProvePetalburgWoods(mode);
                return;
            }
            if (mode == "drain-trainer")
            {
                await ProveRoute104Drain();
                return;
            }
            if (mode == "drain-wild")
            {
                await ProveWoodsWildDrain();
                return;
            }
            if (mode == "route104-sight")
            {
                await ProveRoute104TrainerSight();
                return;
            }
            if (mode.StartsWith("route104-music-", StringComparison.Ordinal))
            {
                await ProveRoute104Music(mode);
                return;
            }
            if (mode is "route104-bridge" or "route104-bridge-reload")
            {
                await ProveRoute104Bridge(mode);
                return;
            }
            if (mode == "route104-ambient")
            {
                await ProveRoute104Ambient();
                return;
            }
            bool gameArtwork = _session.Catalogue.Find("MAP_FORGE_CREEK") is not null;
            var garden = _session.Catalogue.Find(gameArtwork ? "MAP_FORGE_CREEK" : ForgeProofGarden)
                ?? throw new InvalidOperationException("A Forge demonstration is required.");
            var terrace = _session.Catalogue.Find(gameArtwork ? "MAP_FORGE_ORCHARD" : ForgeProofTerrace)
                ?? throw new InvalidOperationException("The connected development map is missing.");
            var cabin = _session.Catalogue.Find(gameArtwork ? "MAP_FORGE_WORKSHOP" : ForgeProofCabin)
                ?? throw new InvalidOperationException("The interior is missing.");
            var warp = garden.Warps.Single(item => item.DestinationMap == cabin.Id);
            var gardenDoor = new MapPosition(garden.Id, checked((ushort)warp.X), checked((ushort)warp.Y));
            if (!_session.IsCampaign || _campaignOverlay is null || _sourceSounds is null || _servicesOverlay is null ||
                _session.Catalogue.Find("MAP_ROUTE101") is null)
                throw new InvalidOperationException("Forge did not open through the normal campaign services.");
            if (mode is "write" or "edited") await ProveForgeTraversal(garden, terrace, cabin, gardenDoor, mode == "edited", gameArtwork);
            else if (_session.WorldSnapshot.Position != gardenDoor ||
                     !_session.WorldSnapshot.Flags.Contains(ForgeProofFlag) || _session.GameState.Inventory.Count(ItemId.Potion) != 31 ||
                     _forgeLaunch!.Package.Project.Id == CompositionDemo && _session.WorldSnapshot.Vars.GetValueOrDefault(TrailNotice) != 1)
                throw new InvalidOperationException("The package did not restore native position and event state.");

            await CaptureForgeViewport($"forge-{mode}-final");
            File.WriteAllText(Path.Combine(_evidence!, "forge-result.json"), JsonSerializer.Serialize(new
            {
                status = "PASS", mode, processId = System.Environment.ProcessId, package = _forgeLaunch!.Package.Project.Id,
                fingerprint = _forgeLaunch.Package.Fingerprint, world = _session.Snapshot,
                flags = _session.WorldSnapshot.Flags, events = _session.Events!.Signals,
                file = SaveFile, signals = _session.Signals.Where(signal => signal.Kind is not ("StepStarted" or "PositionEntered")).ToArray()
            }, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"FORGE_PLAYTEST PASS {mode}");
            GetTree().Quit();
        }
        catch (Exception error) { Fail(error); }
    }

    private async Task ProveForgeTraversal(WorldMap garden, WorldMap terrace, WorldMap cabin, MapPosition gardenDoor, bool studioEdited, bool gameArtwork)
    {
        if (_session.WorldSnapshot.Position != new MapPosition(garden.Id, 2, 4) || File.Exists(SaveFile))
            throw new InvalidOperationException("Use a fresh Forge playtest session on the sample.");
        int supplies = _session.GameState.Inventory.Count(ItemId.Potion);
        string? packageId = _forgeLaunch?.Package.Project.Id;
        bool composition = packageId == CompositionDemo;
        bool semantic = composition || packageId == "forge-creekside-semantic";
        if (gameArtwork)
        {
            var guide = garden.Objects.Single(actor => actor.LocalId == "guide");
            if (!_campaignActorDefinitions.TryGetValue(_npcs[$"{garden.Id}:{guide.LocalId}"], out var art) ||
                art.GraphicsId != guide.GraphicsId || !_npcs[$"{garden.Id}:{guide.LocalId}"].Visible)
                throw new InvalidOperationException("The demonstration NPC did not use its campaign sprite.");
            var ground = _nodes[garden.Id].GetNode<TileMapLayer>("ground");
            var flowers = ground.GetCellAtlasCoords(new(9, 3));
            if (ground.TileSet.GetSource(0) is not TileSetAtlasSource atlas || atlas.GetTileAnimationFramesCount(flowers) != 4)
                throw new InvalidOperationException("The authored flower tile did not retain the original animation frames.");
            if (composition && _forgeLaunch!.Package.Project.Maps.Single(map => map.Id == garden.Id).Terrain
                .Count(terrain => terrain == Emerald.Content.NativeTerrain.Water) != (studioEdited ? 21 : 18))
                throw new InvalidOperationException("Creekside must have only the single rounded pond.");
        }
        await ForgeCollision("Right", "Terrain");
        await ForgeCollision("Up", "Object");
        await ForgeDialogue(gameArtwork ? "The footpath is open." : "Welcome to the survey garden.", "forge-guide-first");
        if (!_session.WorldSnapshot.Flags.Contains(ForgeProofFlag))
            throw new InvalidOperationException("The guide's authored flag was not set.");
        await ForgeDialogue(gameArtwork ? "Keep east for the orchard." : "The terrace is east of here.", "forge-guide-repeat");
        await ForgePauseEntry("BAG");
        await WaitForge(() => _session.Events!.Menus!.Page == "Bag", "open the campaign Bag");
        await CaptureForgeViewport("forge-campaign-bag");
        TrainerProofKey(Key.X);
        if (_session.Events!.Menus!.IsOpen) TrainerProofKey(Key.X);
        await WaitForge(() => !_productPause, "return from the campaign Bag");
        TrainerProofKey(Key.F10);
        await WaitForge(() => _developerFieldMenu?.Visible == true, "open DEV OPTIONS on the active authored map");
        TrainerProofKey(Key.F10);
        await WaitForge(() => _developerFieldMenu?.Visible == false, "close DEV OPTIONS");
        if (gameArtwork)
        {
            var beforeBattle = _session.WorldSnapshot.Position;
            await BeginDeveloperBattleFromPause("forge-native");
            await PlayDeveloperBattleToField("forge-native", "Won", MoveId.QuickAttack);
            if (_session.WorldSnapshot.Position != beforeBattle)
                throw new InvalidOperationException("The campaign battle did not return to its authored tile.");
            await ForgeCollision("Up", "Object");
            await ForgeDialogue("Keep east for the orchard.", "forge-after-battle");
        }
        if (studioEdited)
        {
            await WalkForgeRoute(garden, 1, 7);
            await ForgeCollision("Down", "Terrain");
            if (semantic)
            {
                var guide = garden.Objects.Single(actor => actor.LocalId == "studio-guide");
                if (!_campaignActorDefinitions.TryGetValue(_npcs[$"{garden.Id}:{guide.LocalId}"], out var graphics) ||
                    graphics.GraphicsId != guide.GraphicsId || !_npcs[$"{garden.Id}:{guide.LocalId}"].Visible)
                    throw new InvalidOperationException("The NPC placed in Studio did not use its campaign sprite.");
                await WalkForgeRoute(garden, guide.X, guide.Y - 1);
                await ForgeCollision("Down", "Object");
                await ForgeDialogue("This is the Studio checkpoint.", "forge-studio-event");
                await WalkForgeRoute(garden, guide.X, guide.Y - 1);
                await ForgeCollision("Down", "Object");
                await ForgeDialogue("Welcome back.", "forge-studio-event-repeat");
            }
        }
        if (semantic)
        {
            await WalkForgeRoute(garden, 5, 0);
            var canopy = _nodes[garden.Id].GetNode<TileMapLayer>("canopy");
            if (canopy.GetCellSourceId(new(5, 0)) < 0 || canopy.ZIndex <= _actorLayer.ZIndex)
                throw new InvalidOperationException("The walkable house roof must draw above the actor layer.");
            await CaptureForgeViewport("forge-roof-foreground");
            if (composition) await ProveTreeForeground(garden);
            await WalkForgeRoute(garden, 9, 8);
            await ForgeCollision("Right", "UnsupportedMode");
            await CaptureForgeViewport("forge-pond-shore");
        }

        var edge = Enumerable.Range(0, garden.Height).OrderBy(y => Math.Abs(y - (composition ? 5 : 4)))
            .Select(y => (From: garden.Cell(garden.Width - 1, y), To: terrace.Cell(0, y)))
            .First(pair => pair.From is { } from && pair.To is { } to && AllowedForgeStep(from, to, Facing.Right));
        await WalkForgeRoute(garden, edge.From!.X, edge.From.Y);
        if (gameArtwork) await WaitForge(() => _followerSprite?.Visible == true, "show the campaign follower on the authored route");
        await ForgeStep(Facing.Right);
        if (_session.Snapshot.Map != terrace.Id) throw new InvalidOperationException("The east connection did not enter the terrace.");
        await CaptureForgeViewport("forge-terrace");
        if (composition) await ProveTrailNotice(terrace);
        await ForgeStep(Facing.Left);
        if (_session.Snapshot.Map != garden.Id) throw new InvalidOperationException("The west connection did not return to the garden.");

        await WalkForgeRoute(garden, gardenDoor.X, gardenDoor.Y);
        if (_session.WorldSnapshot.Position != new MapPosition(cabin.Id, 3, 5))
            throw new InvalidOperationException("The portal did not enter the authored cabin destination.");
        await CaptureForgeViewport("forge-cabin");
        await WalkForgeRoute(cabin, 5, 4);
        await ForgeCollision("Up", "Object");
        await ForgeDialogue("A Potion for your walk.", "forge-workshop-gift");
        await ForgeDialogue("The workshop is yours to explore.", "forge-workshop-repeat");
        if (_session.GameState.Inventory.Count(ItemId.Potion) != supplies + 1)
            throw new InvalidOperationException("The workshop did not give exactly one Potion.");
        await WalkForgeRoute(cabin, 3, 5);
        if (_session.WorldSnapshot.Position != gardenDoor)
            throw new InvalidOperationException("The reciprocal portal did not return to the garden.");

        await SaveForgeCampaignProof();
    }

    private async Task SaveForgeCampaignProof(bool overwrite = false)
    {
        await ForgePauseEntry("SAVE");
        await WaitForge(() => _sourceSave == SourceSavePhase.Confirm, "open the campaign save prompt");
        TrainerProofKey(Key.Z);
        if (overwrite)
        {
            await WaitForge(() => _sourceSave is SourceSavePhase.Overwrite or SourceSavePhase.Warning,
                "review the existing campaign save");
            if (_sourceSave != SourceSavePhase.Overwrite || !_sourceSaveYes)
                throw new InvalidOperationException("The save no longer belongs to the loaded adventure.");
            TrainerProofKey(Key.Z);
        }
        await WaitForge(() => _sourceSave is SourceSavePhase.Success or SourceSavePhase.Error,
            "write the campaign save");
        if (_sourceSave == SourceSavePhase.Error)
            throw new InvalidOperationException("The ordinary save menu could not write the campaign.");
        await WaitForge(() => _sourceSounds?.CuesBusy != true, "finish the campaign save sound");
        TrainerProofKey(Key.Z);
        await WaitForge(() => _sourceSave == SourceSavePhase.Closed && File.Exists(SaveFile), "close the campaign save");
    }

    private async Task ForgePauseEntry(string entry)
    {
        var menus = _session.Events!.Menus!;
        TrainerProofKey(Key.Enter);
        await WaitForge(() => menus.Page == "Pause", "open the campaign pause menu");
        for (int step = 0; step < menus.Snapshot.Entries.Count; step++)
        {
            if (menus.Snapshot.Entries[menus.Snapshot.Selection] == entry)
            {
                TrainerProofKey(Key.Z);
                return;
            }
            TrainerProofKey(Key.Down);
        }
        throw new InvalidOperationException($"The campaign pause menu lacks {entry}.");
    }

    private async Task ForgeCollision(string direction, string expected)
    {
        var at = _session.WorldSnapshot.Position;
        Inject(direction);
        await WaitForge(() => _session.Snapshot is { Phase: "Blocked" } sample && sample.LastOutcome == expected,
            $"verify {expected} blocking");
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle blocked step");
        if (at != _session.WorldSnapshot.Position) throw new InvalidOperationException("A blocked step moved the player.");
    }

    private async Task ForgeDialogue(string text, string image)
    {
        TrainerProofKey(Key.Z);
        await AcknowledgeForgeDialogue(text, image);
    }

    private async Task AcknowledgeForgeDialogue(string text, string image, bool settle = true)
    {
        await WaitForge(() => _session.Events!.Snapshot.Dialogue?.RawText == text && _campaignOverlay?.DialogueVisible == true,
            "open authored dialogue in the campaign window");
        if (!_session.Events!.Snapshot.InputLocked) throw new InvalidOperationException("The dialogue did not own field input.");
        int pages = _session.Events.Snapshot.Dialogue!.PageCount;
        for (int page = 1; page <= pages; page++)
        {
            int printedPage = page;
            await WaitForge(() => _session.Events.Snapshot.Dialogue is { TextComplete: true } box && box.Page == printedPage,
                "print authored text through campaign playback", frameLimit: 600);
            if (page == 1) await CaptureForgeViewport(image);
            TrainerProofKey(Key.Z);
        }
        if (settle)
            await WaitForge(() => _session.SaveBlockedReason is null && !_session.Events!.RequiresNeutralInput, "finish authored dialogue");
    }

    private async Task ProveTrailNotice(WorldMap orchard)
    {
        Inject("Right");
        await WaitForge(() => _session.WorldSnapshot.Position == new MapPosition(orchard.Id, 1, 5), "reach the Orchard notice");
        Inject(null);
        await AcknowledgeForgeDialogue("Stay on the path near the tall grass.", "forge-trail-notice");
        if (_session.WorldSnapshot.Vars.GetValueOrDefault(TrailNotice) != 1)
            throw new InvalidOperationException("The authored step trigger did not persist its progression variable.");
        await ForgeStep(Facing.Left);
        await ForgeStep(Facing.Right);
        await ForgeStep(Facing.Left);
    }

    private async Task ProveTreeForeground(WorldMap map)
    {
        await WalkForgeRoute(map, 3, 3);
        await ForgeStep(Facing.Right);
        await WaitForge(() => _followerSprite?.Visible == true, "show both actors under the tree");
        var canopy = _nodes[map.Id].GetNode<TileMapLayer>("canopy");
        var tree = _placements[map.Id];
        var origin = new Vector2(tree.X + 3 * 16, tree.Y + 3 * 16) - _camera.GetScreenCenterPosition() + new Vector2(120, 80);
        var left = new Vector2I((int)origin.X, (int)origin.Y);
        var right = left + new Vector2I(16, 0);
        if (!_followerSprite!.Position.IsEqualApprox(new(tree.X + 3 * 16 + 8, tree.Y + 4 * 16)) ||
            !_avatar.Position.IsEqualApprox(new(tree.X + 4 * 16 + 8, tree.Y + 4 * 16)))
            throw new InvalidOperationException("The follower and player must stand on adjacent walkable canopy cells.");

        await CaptureForgeViewport("forge-tree-behind");
        using var composed = await ForgeFrame();
        try
        {
            _actorLayer.Hide();
            using var canopyOnly = await ForgeFrame();
            canopy.Hide();
            using var groundOnly = await ForgeFrame();
            _actorLayer.Show();
            using var actorsOnly = await ForgeFrame();
            foreach (var corner in new[] { left, right })
            {
                int exposed = VisiblePixels(actorsOnly, groundOnly, corner);
                int covered = VisiblePixels(composed, canopyOnly, corner);
                if (covered == 0 || exposed <= covered)
                    throw new InvalidOperationException($"The tree should cover part of each actor's sprite (visible {covered}/{exposed}).");
            }
        }
        finally
        {
            _actorLayer.Show();
            canopy.Show();
        }
        await ForgeCollision("Down", "Terrain");
        await WalkForgeRoute(map, 3, 6);
        await CaptureForgeViewport("forge-tree-in-front");

        static int VisiblePixels(Image actors, Image empty, Vector2I at)
        {
            int changed = 0;
            for (int y = at.Y; y < at.Y + 16; y++)
            for (int x = at.X; x < at.X + 16; x++)
                if (actors.GetPixel(x, y) != empty.GetPixel(x, y)) changed++;
            return changed;
        }
    }

    private async Task<Image> ForgeFrame()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return _viewport.GetTexture().GetImage();
    }

    private async Task ForgeStep(Facing direction)
    {
        long before = _session.Snapshot.StepId;
        Inject(direction.ToString());
        await WaitForge(() => _session.Snapshot.StepId > before, $"complete {direction} input");
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, $"settle {direction} step");
    }

    private async Task WalkForgeRoute(WorldMap map, int x, int y, Func<Facing, Task>? stepInput = null)
    {
        var position = _session.WorldSnapshot.Position;
        if (position.Map != map.Id) throw new InvalidOperationException("Route must start on the expected map.");
        var first = (X: (int)position.X, Y: (int)position.Y);
        var target = (X: x, Y: y);
        var pending = new Queue<(int X, int Y)>();
        var previous = new Dictionary<(int X, int Y), (int X, int Y, Facing Direction)> { [first] = default };
        pending.Enqueue(first);
        while (!previous.ContainsKey(target) && pending.TryDequeue(out var from))
        {
            var cell = map.Cell(from.X, from.Y)!;
            foreach (var (direction, dx, dy) in new[] { (Facing.Up, 0, -1), (Facing.Down, 0, 1), (Facing.Left, -1, 0), (Facing.Right, 1, 0) })
            {
                var next = (X: from.X + dx, Y: from.Y + dy);
                if (previous.ContainsKey(next) || map.Cell(next.X, next.Y) is not { } arrival ||
                    arrival.Behavior == 0x61 && next != target || !AllowedForgeStep(cell, arrival, direction) ||
                    map.Objects.Any(actor => actor.X == next.X && actor.Y == next.Y)) continue;
                previous.Add(next, (from.X, from.Y, direction));
                pending.Enqueue(next);
            }
        }
        if (!previous.ContainsKey(target)) throw new InvalidOperationException("No walkable route in the authored fixture.");
        var route = new Stack<Facing>();
        for (var step = target; step != first;)
        {
            var next = previous[step];
            route.Push(next.Direction);
            step = (next.X, next.Y);
        }
        foreach (var direction in route) await (stepInput ?? ForgeStep)(direction);
    }

    private static bool AllowedForgeStep(WorldCell source, WorldCell target, Facing direction) => TerrainRules.Check(
        source.Behavior == 0x61 ? source with { Behavior = 0 } : source,
        target.Behavior == 0x61 ? target with { Behavior = 0 } : target, direction, source.Elevation) == WorldMovementBlockReason.None;

    private async Task WaitForge(Func<bool> complete, string description, int frameLimit = 180)
    {
        for (int frame = 0; frame < frameLimit; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (complete()) return;
        }
        throw new InvalidOperationException($"Forge playtest timed out while attempting to {description}. {_session.Snapshot} " +
            $"Event={_session.Events?.Snapshot.LastResult}, battle={CurrentBattleSnapshot()?.Phase}, " +
            $"saveMenu={_sourceSave}, pause={_productPause}, saveBlock={_session.SaveBlockedReason}.");
    }

    private async Task CaptureForgeViewport(string label)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Directory.CreateDirectory(_evidence!);
        using var viewport = _viewport.GetTexture().GetImage();
        if (viewport.SavePng(Path.Combine(_evidence!, label + ".png")) != Error.Ok)
            throw new IOException("Failed to capture the private Forge viewport.");
    }
}

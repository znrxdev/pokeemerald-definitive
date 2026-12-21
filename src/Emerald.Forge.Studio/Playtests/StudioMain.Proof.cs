using System.Text.Json;
using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain : Control
{
    // En el escritorio privado, el lanzador externo asigna audio y directorios de prueba a cada proceso.
    private string? _playtestProofDirectory;
    private ForgePlaytest? _preparedPlaytest;

    private async void StartDialogueProof(string projectPath, string[] args)
    {
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(projectPath, evidence);
            string mapId = Argument(args, "--map=") ?? "MAP_FORGE_CREEK";
            LoadNative(copy, mapId);
            await NextFrame();
            var original = _source!.Project;
            var map = ActiveMap!;
            string eventId;
            int index;
            string text;
            if (Argument(args, "--actor=") is { } actorId)
            {
                var actor = map.Actors.Single(item => item.Id == actorId);
                eventId = actor.Event;
                index = 0;
                text = Argument(args, "--text=") ?? throw new ArgumentException("Specify the new dialogue with --text.");
                await SelectWorkspaceProof(Workspace.Actors);
                await Click(_inspect.GetGlobalRect().GetCenter());
                await Click(CanvasPoint(actor.At));
                await Capture(Path.Combine(evidence, "workspace-actors.png"));
                await Click(_editActor.GetGlobalRect().GetCenter());
                Require(ActorDialogOpen && _editedActor == actor && _existingDialogue.Visible,
                    $"The NPC must own one unshared dialogue on '{mapId}': '{actorId}'.");
                _existingDialogue.Text = text;
                _existingDialogue.GrabFocus();
                await NextFrame();
                await Capture(Path.Combine(evidence, "npc-dialogue.png"));
                _actorDialog.GetOkButton().EmitSignal(Button.SignalName.Pressed);
                Require(!ActorDialogOpen, $"The NPC form did not apply. {_actorError.Text}");
            }
            else
            {
                eventId = "ranger-trial";
                index = 2;
                text = "By the creek, wait here for Ranger Vale.";
                await EditTrialDialogue(eventId, index, text, evidence);
            }

            var entry = map.Events.Single(item => item.Id == eventId);
            var actions = (NativeAction[])entry.Actions.Clone();
            actions[index] = ((SayAction)actions[index]) with { Text = text };
            var expected = ForgeWorkspace.PutEvent(original, mapId, entry with { Actions = actions });
            byte[] expectedBytes = NativeContentFiles.Encode(expected);
            Require(Dirty && _play.Disabled && expectedBytes.SequenceEqual(NativeContentFiles.Encode(_source.Project)),
                "The dialogue edit changed unrelated project data or left Build & Play enabled before saving.");
            await Click(_undoCommand.GetGlobalRect().GetCenter());
            Require(!Dirty && _source.Project == original, "Undo failed to restore the original dialogue.");
            await Click(_redoCommand.GetGlobalRect().GetCenter());
            await Click(_save.GetGlobalRect().GetCenter());
            Require(!Dirty && !_play.Disabled, $"Save failed. {_status.Text}");
            LoadNative(copy, mapId);
            Require(expectedBytes.SequenceEqual(NativeContentFiles.Encode(_source.Project)), "The reopened dialogue differs.");
            await NextFrame();
            await Click(_validate.GetGlobalRect().GetCenter());
            Require(_diagnosticsPanel.Visible && ForgeWorkspace.Validate(_source).Count == 0, "Validation failed.");

            string folder = Path.Combine(evidence, "dialogue-package");
            Directory.CreateDirectory(folder);
            await Click(_buildPackage.GetGlobalRect().GetCenter());
            Require(_packageChooser.Visible, "Build package did not open.");
            _packageChooser.EmitSignal(FileDialog.SignalName.DirSelected, folder);
            _packageChooser.Hide();
            string manifest = Path.Combine(folder, NativeContentJson.PackageFileName);
            var built = NativePackage.Open(manifest);
            Require(NativeContentFiles.Encode(ForgeWorkspace.Compile(expected)).SequenceEqual(NativeContentFiles.Encode(built.Project)),
                "The runtime package lost the dialogue or other event actions.");
            if (Argument(args, "--game=") is { } game)
            {
                _playtestProofDirectory = Path.Combine(evidence, "playtest-package");
                _playtestGame = game;
                await Click(_play.GetGlobalRect().GetCenter());
                var test = _preparedPlaytest ?? throw new InvalidOperationException($"Build & Play failed. {_status.Text}");
                Require(test.Map == mapId && test.Spawn == map.Spawn && NativePackage.Open(test.Manifest).Fingerprint == built.Fingerprint,
                    "Build & Play prepared a different revision or spawn.");
                File.WriteAllText(Path.Combine(evidence, "playtest-arguments.json"), JsonSerializer.Serialize(test.GameArguments));
            }
            GD.Print($"Forge Studio dialogue proof passed: {mapId}/{eventId}/{index} · {manifest}");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"Forge Studio dialogue proof failed: {error}");
            GetTree().Quit(1);
        }
    }

    private async Task EditTrialDialogue(string eventId, int index, string text, string evidence)
    {
        await SelectWorkspaceProof(Workspace.Events);
        SelectInspectorEntry(Enumerable.Range(0, _selectionList.ItemCount).Single(i => _selectionList.GetItemText(i) == eventId));
        await Capture(Path.Combine(evidence, "workspace-events.png"));
        await Click(_editEvents.GetGlobalRect().GetCenter());
        Require(EventDialogOpen, "The Events command did not open.");
        Vector2 ItemPosition(ItemList list, int item) =>
            (Vector2)_eventDialog.Position + list.GetGlobalRect().Position + list.GetItemRect(item).GetCenter();
        int row = Enumerable.Range(0, _eventPicker.ItemCount).Single(item => EventPickerId(item) == eventId);
        await Click(ItemPosition(_eventPicker, row));
        await Click(ItemPosition(_eventActionList, index));
        var field = _eventProperties.GetChild<TextEdit>(0);
        Require(field.Text == "Wait here by the path. Ranger Vale is coming.", "Unexpected starting dialogue.");
        var confirm = (Vector2)_eventDialog.Position + _eventDialog.GetOkButton().GetGlobalRect().GetCenter();
        field.Text = new string('X', 85);
        field.EmitSignal(TextEdit.SignalName.TextChanged);
        await Click(confirm);
        Require(EventDialogOpen && !Dirty && _eventNotice.Text.Contains($"events/{eventId}/{index}", StringComparison.Ordinal),
            $"The event editor did not identify the invalid dialogue. {_eventNotice.Text}");
        field.Text = text;
        field.EmitSignal(TextEdit.SignalName.TextChanged);
        await NextFrame();
        await Capture(Path.Combine(evidence, "trial-dialogue.png"));
        await Click((Vector2)_eventDialog.Position + _eventDialog.GetOkButton().GetGlobalRect().GetCenter());
        Require(!EventDialogOpen, $"The trial dialogue did not apply. {_eventNotice.Text}");
    }

    private async void StartProof(string projectPath, string[] args)
    {
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(projectPath, evidence);
            LoadNative(copy, Argument(args, "--map="));
            await NextFrame();
            NativeMap map = ActiveMap ?? throw new InvalidDataException("The proof project has no active map.");
            await VerifyMapCreation(map.Id);
            if (_source?.Project.CharacterSprites is { Length: > 1 } characters &&
                map.Actors.FirstOrDefault(actor => actor.Sprite is not null) is { } resident)
            {
                await SelectWorkspaceProof(Workspace.Actors);
                await Click(_inspect.GetGlobalRect().GetCenter());
                await Click(CanvasPoint(resident.At));
                await Click(_editActor.GetGlobalRect().GetCenter());
                Require(ActorDialogOpen && _editedActor?.Sprite == resident.Sprite,
                    "The project character did not reopen in the NPC editor.");
                string replacement = characters.First(character => character.Id != resident.Sprite).Id;
                _actorFilter.Text = replacement;
                _actorFilter.EmitSignal(LineEdit.SignalName.TextChanged, replacement);
                int index = Enumerable.Range(0, _actorArtList.ItemCount).Single(i =>
                    _actorArtList.GetItemMetadata(i).AsString() == "character:" + replacement);
                _actorArtList.Select(index);
                _actorArtList.EmitSignal(ItemList.SignalName.ItemSelected, index);
                Require(_actorSprite.Texture is not null, "The original project sprite did not preview.");
                await Capture(Path.Combine(evidence, "native-character-editor.png"));
                _actorDialog.GetOkButton().EmitSignal(Button.SignalName.Pressed);
                Require(!ActorDialogOpen && ActiveMap!.Actors.Single(actor => actor.Id == resident.Id).Sprite == replacement,
                    $"The project sprite edit did not apply. {_actorError.Text}");
                Undo();
                Require(ActiveMap!.Actors.Single(actor => actor.Id == resident.Id).Sprite == resident.Sprite && !Dirty,
                    "Undo did not restore the original NPC sprite.");
                await SelectWorkspaceProof(Workspace.Maps);
            }
            if (_source?.Project.Id == "legacy-route104" && map.Id == "MAP_ROUTE104")
            {
                await VerifyRoute104Forms(map, Argument(args, "--game="), evidence);
                await VerifyRoute104Movement(map, evidence);
                await VerifyRoute104BridgeDeck(map, evidence);
            }
            NativePoint point = ProofPoint(map, Argument(args, "--cell="));
            NativeTerrain original = map.Terrain[map.Index(point)];
            NativeTerrain painted = original == NativeTerrain.Blocked ? NativeTerrain.Walk : NativeTerrain.Blocked;
            Require(_canvas.HasMap, "The native map did not render in Studio.");

            await Click(_terrain.GetGlobalRect().GetCenter());
            Require(_target == PaintTarget.Terrain, "The Terrain brush did not receive its toolbar click.");
            _terrainPicker.Select(_terrainPicker.GetItemIndex((int)painted));
            await Click(_collision.GetGlobalRect().GetCenter());
            Require(_collision.ButtonPressed, "The Collision overlay did not toggle.");
            await Click(_canvas.GetGlobalRect().Position + _canvas.PointCenter(point));
            Require(ReadTerrain(point) == painted && Dirty, "The canvas click did not edit the intended cell.");

            await Click(_undoCommand.GetGlobalRect().GetCenter());
            Require(ReadTerrain(point) == original && !Dirty, "Undo failed to restore the original cell and clean state.");
            await Click(_redoCommand.GetGlobalRect().GetCenter());
            Require(ReadTerrain(point) == painted && Dirty, "Redo failed to restore the pending edit.");
            await Click(_save.GetGlobalRect().GetCenter());
            Require(!Dirty, "The Save toolbar click failed.");

            LoadNative(copy, map.Id);
            Require(ReadTerrain(point) == painted, "The reopened project did not contain the edit.");
            // Re-select the edited cell using the inspection tool for the evidence image.
            await Click(_inspect.GetGlobalRect().GetCenter());
            await Click(_canvas.GetGlobalRect().Position + _canvas.PointCenter(point));
            Require(_inspected == point && !Dirty, "Inspect did not select the cell without modifying the project.");
            await Capture(Path.Combine(evidence, "native-editor.png"));
            await Click(_validate.GetGlobalRect().GetCenter());
            Require(_diagnosticsPanel.Visible, "Validation did not expose its result.");
            string package = Path.Combine(evidence, "studio-package");
            Directory.CreateDirectory(package);
            await Click(_buildPackage.GetGlobalRect().GetCenter());
            Require(_packageChooser.Visible, "Build Package did not open a directory picker.");
            _packageChooser.EmitSignal(FileDialog.SignalName.DirSelected, package);
            _packageChooser.Hide();
            var built = NativePackage.Open(Path.Combine(package, NativeContentJson.PackageFileName));
            Require(ForgeWorkspace.Map(built.Project, map.Id).Terrain[map.Index(point)] == painted, "Studio built a package without the saved edit.");

            string? legacy = Argument(args, "--legacy=");
            if (legacy is not null)
                await VerifyLegacyAuthoring(legacy, evidence, Argument(args, "--legacy-map=") ?? "MAP_ROUTE101");

            File.WriteAllText(Path.Combine(evidence, "proof.json"), JsonSerializer.Serialize(new
            {
                project = copy, package, map = map.Id, x = point.X, y = point.Y,
                before = original.ToString(), after = painted.ToString(), legacyPreview = legacy is not null
            }, NativeContentJson.Options));
            GD.Print("Forge Studio proof passed: paint, undo, redo, save and reopen.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"Forge Studio proof failed: {error}");
            GetTree().Quit(1);
        }
    }

    private async Task VerifyRoute104Forms(NativeMap map, string? game, string evidence)
    {
        await SelectWorkspaceProof(Workspace.Battles);
        await Capture(Path.Combine(evidence, "workspace-battles.png"));
        await Click(_trainerSightOverlay.GetGlobalRect().GetCenter());
        Require(_trainerSightOverlay.ButtonPressed && map.Actors.Any(actor =>
            actor is { Id: "route104-cindy", TrainerSight.Range: 3 }), "The original Route 104 trainer sight overlay could not open.");
        await Capture(Path.Combine(evidence, "route104-studio-sight.png"));
        await Click(_trainerSightOverlay.GetGlobalRect().GetCenter());

        ShowMapEncounters();
        Require(_encounterDialog.Visible && _encounterSlotDraft.Count == 12, "Route 104 land table was not listed.");
        int water = _encounterMethod.GetItemIndex((int)NativeEncounterMethod.Water);
        _encounterMethod.Select(water);
        _encounterMethod.EmitSignal(OptionButton.SignalName.ItemSelected, water);
        Require(_encounterRate.Value == 4 && _encounterSlotDraft.Count == 5, "Route 104 water table was not listed independently.");
        await Capture(Path.Combine(evidence, "route104-studio-water.png"));
        _encounterDialog.Hide();
        await NextFrame();

        await SelectWorkspaceProof(Workspace.Maps);
        if (game is null) ShowMusic();
        else
        {
            _musicMapId = map.Id;
            OpenMusicAssignment(map, FindMusicRoot(), game);
            Require(_musicCatalog.Any(track => track.Id == "MUS_ROUTE104") &&
                    _musicCatalog.Any(track => track.Id == "MUS_PETALBURG_WOODS"),
                "The selected game did not provide both installed campaign tracks.");
        }
        Require(_musicDialog.Visible && _musicTracks.Selected >= 0 &&
            _musicTracks.GetItemMetadata(_musicTracks.Selected).AsString() == "MUS_ROUTE104",
            "The editor lost the historical Route 104 music assignment.");
        string preview = _musicCatalog.Any(track => track.Id == "MUS_ROUTE104") ? "MUS_ROUTE104" : "MUS_PETALBURG";
        int index = Enumerable.Range(0, _musicTracks.ItemCount)
            .Single(i => _musicTracks.GetItemMetadata(i).AsString() == preview);
        _musicTracks.Select(index);
        PreviewMusic();
        Require(_musicPreview.Playing && _musicPreview.Stream is AudioStreamWav { LoopMode: AudioStreamWav.LoopModeEnum.Forward },
            "The shared catalog did not provide a looping WAV for preview.");
        await Capture(Path.Combine(evidence, "route104-studio-music.png"));
        _musicDialog.Hide();
        await NextFrame();
        Require(!_musicPreview.Playing && ActiveMap?.CampaignMusic == "MUS_ROUTE104",
            "Closing preview did not restore the editor and preserve the track assignment.");
    }

    private async Task VerifyRoute104Movement(NativeMap map, string evidence)
    {
        await SelectWorkspaceProof(Workspace.Actors);
        NativeActor original = map.Actors.Single(actor => actor.Id == "route104-billy");
        await Click(_inspect.GetGlobalRect().GetCenter());
        await Click(CanvasPoint(original.At));
        await Click(_editActor.GetGlobalRect().GetCenter());
        Require(_actorDialog.Visible && _editedActor == original && ReadActorMovement() == original.Movement,
            "The NPC form could not reopen the original patrol.");

        var patrol = new NativeActorMovement(NativeActorMovementKind.WalkSequenceDownLeftUpRight, 2, 3);
        int option = _actorMovement.GetItemIndex((int)patrol.Kind + 1);
        _actorMovement.Select(option);
        _actorMovement.EmitSignal(OptionButton.SignalName.ItemSelected, option);
        _actorFacing.Select(_actorFacing.GetItemIndex((int)NativeFacing.Up));
        _actorRangeX.Value = patrol.RangeX;
        _actorRangeY.Value = 0;
        _actorDialog.GetOkButton().EmitSignal(Button.SignalName.Pressed);
        Require(_actorDialog.Visible && !Dirty && _actorError.Text.Contains("walking pattern", StringComparison.OrdinalIgnoreCase),
            "The movement form did not reject an incomplete patrol.");

        _actorRangeY.Value = patrol.RangeY;
        await Capture(Path.Combine(evidence, "route104-studio-movement-form.png"));
        _actorDialog.GetOkButton().EmitSignal(Button.SignalName.Pressed);
        NativeActor expected = original with { Movement = patrol, Facing = NativeFacing.Up };
        Require(!_actorDialog.Visible && Dirty && ActiveMap!.Actors.Single(actor => actor.Id == original.Id) == expected,
            $"The movement edit changed unrelated actor properties. {_actorError.Text}");
        await Click(_actorMovementOverlay.GetGlobalRect().GetCenter());
        Require(_actorMovementOverlay.ButtonPressed, "The patrol overlay could not be enabled.");
        await Capture(Path.Combine(evidence, "route104-studio-movement-overlay.png"));
        await Click(_actorMovementOverlay.GetGlobalRect().GetCenter());
        await Click(_undoCommand.GetGlobalRect().GetCenter());
        Require(!Dirty && ActiveMap!.Actors.Single(actor => actor.Id == original.Id) == original,
            "Undo did not restore the original patrol and actor.");
    }

    private async Task VerifyRoute104BridgeDeck(NativeMap map, string evidence)
    {
        await SelectWorkspaceProof(Workspace.Maps);
        var point = new NativePoint(24, 9);
        await Click(_terrain.GetGlobalRect().GetCenter());
        _terrainPicker.Select(_terrainPicker.GetItemIndex((int)NativeTerrain.BridgeDeck));
        await Click(CanvasPoint(point));
        Require(ReadTerrain(point) == NativeTerrain.BridgeDeck && ActiveMap!.ElevationAt(map.Index(point)) == 3 &&
            ReferenceEquals(ActiveMap.Layers, map.Layers), "Painting a bridge deck changed its elevation or visual layers.");
        await Click(_collision.GetGlobalRect().GetCenter());
        await Capture(Path.Combine(evidence, "route104-studio-deck.png"));
        await Click(_height.GetGlobalRect().GetCenter());
        _heightPicker.Value = 2;
        await Click(CanvasPoint(point));
        await Click(_validate.GetGlobalRect().GetCenter());
        Require(_diagnosticsPanel.Visible && _diagnostics.Text.Contains("bridge-deck-elevation", StringComparison.Ordinal),
            "The editor did not diagnose the invalid bridge deck elevation.");
        _heightPicker.Value = 3;
        await Click(_undoCommand.GetGlobalRect().GetCenter());
        await Click(_undoCommand.GetGlobalRect().GetCenter());
        await Click(_collision.GetGlobalRect().GetCenter());
        Require(!Dirty && ReadTerrain(point) == map.Terrain[map.Index(point)] && ActiveMap!.ElevationAt(map.Index(point)) == 3,
            "Undo did not restore the original bridge deck cell.");
    }

    private async void StartLegacyProof(string checkout, string[] args)
    {
        try
        {
            string evidence = PrivateEvidence(args);
            await VerifyLegacyAuthoring(checkout, evidence, Argument(args, "--legacy-map=") ?? "MAP_ROUTE101");
            GD.Print("Forge Studio proof passed: browse, reuse, paint, save and package the integrated atlas.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"Forge Studio proof failed: {error}");
            GetTree().Quit(1);
        }
    }

    private async Task VerifyLegacyAuthoring(string checkout, string evidence, string mapId)
    {
        LoadLegacy(checkout, mapId);
        await NextFrame();
        LegacyMapFile legacy = _legacyMap ?? throw new InvalidDataException("The legacy map did not open.");
        Require(_canvas.HasMap && !_canvas.CanPaint && _save.Disabled, "Legacy preview was not read only.");
        Require(_paletteTiles is not null && _tileButtons.Count > 1, "The integrated palette was empty.");
        if (_layers.GetChild(0) is not CheckBox firstLayer)
            throw new InvalidOperationException("The legacy layers were missing.");
        await Click(firstLayer.GetGlobalRect().GetCenter());
        Require(_hiddenLegacyBackgrounds.Contains(1) && _canvas.HasMap, "Legacy layer visibility did not change.");
        await Click(firstLayer.GetGlobalRect().GetCenter());

        var firstActor = legacy.Markers.FirstOrDefault(marker => marker.Kind == "Actor" &&
            marker.X >= 0 && marker.Y >= 0 && marker.X < legacy.Width && marker.Y < legacy.Height);
        NativePoint inspected = firstActor is null ? new NativePoint(legacy.Width / 2, legacy.Height / 2) : new NativePoint(firstActor.X, firstActor.Y);
        await Click(_canvas.GetGlobalRect().Position + _canvas.PointCenter(inspected));
        string? tile = LegacyWorkspace.NativeTileIdAt(legacy, inspected.X, inspected.Y);
        Require(_inspected == inspected && _inspector.Text.Contains("metatile", StringComparison.Ordinal)
            && tile is not null && _selectedTile == tile && _tileButtons.ContainsKey(tile), "Legacy cell inspection did not select its original tile.");
        await Capture(Path.Combine(evidence, "legacy-preview.png"));

        // Use another source tile so both the original-cell pickup and the palette filter are exercised.
        string? edgeTile = LegacyWorkspace.NativeTileIdAt(legacy, 0, 0);
        if (edgeTile is not null && edgeTile != tile)
        {
            _tileFilter.Text = edgeTile;
            _tileFilter.EmitSignal(LineEdit.SignalName.TextChanged, edgeTile);
            await NextFrame();
            Require(_tileButtons.Count == 1 && _tileButtons.ContainsKey(edgeTile), "Filtering by the integrated tile ID failed.");
            await Click(_tileButtons[edgeTile].GetGlobalRect().GetCenter());
            Require(_selectedTile == edgeTile, "The integrated palette did not receive its tile click.");
            tile = edgeTile;
        }

        string directory = Path.Combine(evidence, "legacy-native-project");
        Directory.CreateDirectory(directory);
        await Click(_initializeProject.GetGlobalRect().GetCenter());
        Require(_initializeChooser.Visible, "Creating a project did not open the directory picker.");
        _initializeChooser.EmitSignal(FileDialog.SignalName.DirSelected, directory);
        _initializeChooser.Hide();
        await NextFrame();
        NativeMap map = ActiveMap ?? throw new InvalidDataException(_status.Text);
        Require(_legacyMap is null && _source is not null && _selectedTile == tile && _canvas.CanPaint,
            "The new project did not open with the selected integrated tile ready to paint.");

        NativePoint point = ProofPoint(map, null);
        string? prior = map.Layers[0].Tiles[map.Index(point)];
        if (tile == prior)
        {
            KeyValuePair<string, Button> replacement = _tileButtons.First(candidate => candidate.Key != prior);
            _paletteScroll.EnsureControlVisible(replacement.Value);
            await NextFrame();
            await Click(replacement.Value.GetGlobalRect().GetCenter());
            tile = replacement.Key;
            Require(_selectedTile == tile, "The integrated tile did not receive its palette click.");
        }
        await Click(_canvas.GetGlobalRect().Position + _canvas.PointCenter(point));
        Require(ActiveMap?.Layers[0].Tiles[map.Index(point)] == tile && Dirty, "The integrated tile did not paint onto the native map.");
        await Click(_save.GetGlobalRect().GetCenter());
        Require(!Dirty, "Saving the new project failed.");
        string project = _source!.Path;
        LoadNative(project, map.Id, tile);
        Require(ActiveMap?.Layers[0].Tiles[map.Index(point)] == tile, "The reopened project did not contain the integrated tile edit.");
        await Capture(Path.Combine(evidence, "legacy-native-editor.png"));

        string package = Path.Combine(evidence, "legacy-native-package");
        Directory.CreateDirectory(package);
        await Click(_buildPackage.GetGlobalRect().GetCenter());
        Require(_packageChooser.Visible, "Build Package did not open from the new local project.");
        _packageChooser.EmitSignal(FileDialog.SignalName.DirSelected, package);
        _packageChooser.Hide();
        string manifest = Path.Combine(package, NativeContentJson.PackageFileName);
        var built = NativePackage.Open(manifest);
        Require(ForgeWorkspace.Map(built.Project, map.Id).Layers[0].Tiles[map.Index(point)] == tile, "The package lost the integrated tile edit.");
        File.WriteAllText(Path.Combine(evidence, "legacy-proof.json"), JsonSerializer.Serialize(new
        {
            project, manifest, map = map.Id, x = point.X, y = point.Y, tile, sourceMap = legacy.Id
        }, NativeContentJson.Options));
    }

    private static string PrivateEvidence(string[] args)
    {
        string? evidence = Argument(args, "--evidence-dir=");
        string? temp = System.Environment.GetEnvironmentVariable("TEMP");
        if (DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase) || evidence is null || temp is null)
            throw new InvalidOperationException("Run the Studio proof through tools/run_private_godot.py.");
        var session = new DirectoryInfo(Path.GetFullPath(temp)).Parent;
        string full = Path.GetFullPath(evidence);
        if (session is null || !session.Name.StartsWith("EmeraldTesting-", StringComparison.Ordinal) ||
            !full.StartsWith(session.FullName + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The Studio proof requires a private test evidence directory.");
        Directory.CreateDirectory(full);
        return full;
    }

    private static string CopyProofProject(string path, string evidence)
    {
        ForgeProjectFile original = ForgeWorkspace.Open(path);
        Require(ForgeWorkspace.Validate(original).Count == 0, "The source proof project must pass validation.");
        string output = Path.Combine(evidence, "edited-project");
        Directory.CreateDirectory(output);
        string sourceDirectory = Path.GetDirectoryName(original.Path)!;
        foreach (string image in original.Project.Tilesets.Select(tileset => tileset.Image)
                     .Concat((original.Project.CharacterSprites ?? []).Select(sprite => sprite.Image)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string source = Path.GetFullPath(image, sourceDirectory);
            string destination = Path.GetFullPath(image, output);
            Require(destination.StartsWith(output + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), "The asset path must stay inside the test project.");
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(source, destination);
        }
        string file = Path.Combine(output, "project.json");
        File.Copy(original.Path, file);
        return file;
    }

    private static NativePoint ProofPoint(NativeMap map, string? argument)
    {
        string[]? parts = argument?.Split(',');
        if (parts is { Length: 2 } && int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int y) &&
            map.Contains(new NativePoint(x, y)))
            return new NativePoint(x, y);
        if (argument is not null)
            throw new ArgumentException("The Studio proof cell must be a valid x,y coordinate.");
        for (int row = map.Height - 2; row > 0; row--)
        for (int column = 1; column < map.Width - 1; column++)
        {
            var point = new NativePoint(column, row);
            if (point != map.Spawn && !map.Warps.Any(warp => warp.At == point) && !map.Actors.Any(actor => actor.At == point) &&
                map.Terrain[map.Index(point)] is NativeTerrain.Walk or NativeTerrain.Blocked)
                return point;
        }
        throw new InvalidDataException("The map has no ordinary interior cell for the Studio proof.");
    }

    private async Task VerifyMapCreation(string originalMap)
    {
        string id = "MAP_STUDIO_PROOF_NEW";
        while (_source!.Project.Maps.Any(map => map.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
            id += "_";
        await Click(_newMap.GetGlobalRect().GetCenter());
        Require(_createMapDialog.Visible, "The New Map command did not open its form.");
        _createId.Text = id;
        _createName.Text = "Studio proof map";
        Vector2 confirm = (Vector2)_createMapDialog.Position + _createMapDialog.GetOkButton().GetGlobalRect().GetCenter();
        await Click(confirm);
        Require(ActiveMap?.Id == id && Dirty && !_createMapDialog.Visible, "The New Map form failed to create a native map.");
        await Click(_undoCommand.GetGlobalRect().GetCenter());
        Require(!Dirty, "Undo failed to remove the new draft map.");
        OpenMap(originalMap);
        await NextFrame();
    }

    private NativeTerrain ReadTerrain(NativePoint point)
    {
        NativeMap map = ActiveMap!;
        return map.Terrain[map.Index(point)];
    }

    private async Task Click(Vector2 position)
    {
        using (var motion = new InputEventMouseMotion { Position = position, GlobalPosition = position })
            Input.ParseInputEvent(motion);
        using (var pressed = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = position, GlobalPosition = position })
            Input.ParseInputEvent(pressed);
        Input.FlushBufferedEvents();
        await NextFrame();
        using (var released = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = position, GlobalPosition = position })
            Input.ParseInputEvent(released);
        Input.FlushBufferedEvents();
        await NextFrame();
    }

    private async Task SelectWorkspaceProof(Workspace mode)
    {
        await NextFrame();
        if (_workspace != mode) await Click(_workspaceButtons[mode].GetGlobalRect().GetCenter());
        Require(_workspace == mode, $"Could not open the {mode} workspace.");
        await NextFrame();
    }

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task Capture(string path)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using Image image = GetViewport().GetTexture().GetImage();
        Require(!image.IsEmpty() && image.SavePng(path) == Error.Ok, "The private viewport could not be captured.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}

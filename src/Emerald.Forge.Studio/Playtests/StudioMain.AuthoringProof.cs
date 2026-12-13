using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain : Control
{
    private async void StartAuthoringProof(string projectPath, string[] args)
    {
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(projectPath, evidence);
            if (Argument(args, "--legacy=") is { } checkout) await VerifyPrefabExtraction(checkout, evidence);
            LoadNative(copy, "MAP_FORGE_CREEK");
            await NextFrame();
            if (Argument(args, "--legacy=") is { } art && ActiveMap!.PrefabInstances.Any(p => p.Id == "forest-0-11"))
                VerifyTreeSource(art);
            await VerifyPrefabAuthoring();
            await VerifyTerrainAuthoring();
            if (_source!.Project.Id == "forge-creekside-composition") await VerifyPathAuthoring();
            await SelectWorkspaceProof(Workspace.Events);
            string eventId = await VerifyEventAuthoring();
            await SelectWorkspaceProof(Workspace.Maps);
            NativePoint actorLocation = await VerifyActorAuthoring(eventId);
            await SelectWorkspaceProof(Workspace.Events);
            await VerifyCampaignEventAuthoring(eventId);
            string triggerId = VerifyStepTriggerAuthoring(eventId);
            await SelectWorkspaceProof(Workspace.Maps);
            await VerifyWarpAuthoring();
            bool rangerTrial = _source!.Project.Id == "forge-creekside-ranger";
            if (rangerTrial) VerifyNativeFieldsSurviveForms();

            PickResource(ResourceKind.RawTiles);
            await Click(_terrain.GetGlobalRect().GetCenter());
            _terrainPicker.Select(_terrainPicker.GetItemIndex((int)NativeTerrain.Blocked));
            await Click(CanvasPoint(new(1, 8)));
            Require(_composedMap!.Terrain[_composedMap.Index(new(1, 8))] == NativeTerrain.Blocked,
                "Studio did not write the collision edit used by the game proof.");
            await Click(_save.GetGlobalRect().GetCenter());
            Require(!Dirty, $"Studio could not save the authoring proof. {_status.Text}");

            LoadNative(copy, "MAP_FORGE_CREEK");
            Require(_composedMap!.Actors.Any(actor => actor.Id == "studio-guide" && actor.Event == eventId && actor.At == actorLocation) &&
                ActiveMap!.Actors.Single(actor => actor.Id == "studio-guide").VisibleWhen == new NativeActorVisibility("studio-guide-visible", false) &&
                ActiveMap.StepTriggers?.Any(trigger => trigger.Id == triggerId && trigger.Event == eventId &&
                    trigger.Variable == "studio-step-stage" && trigger.Value == 2) == true &&
                ActiveMap.Events.Single(entry => entry.Id == eventId).Actions.Any(action => action is MoveActorAction { Actor: "PLAYER" }) &&
                ActiveMap.PrefabInstances.Any(instance => instance.Id == "hoenn-tree-1" && instance.At == new NativePoint(5, 8)),
                "The reopened draft did not preserve its campaign actors, step trigger, event actions or prefab instance.");
            if (rangerTrial) RequireNativeFieldsAfterLandRemoval();
            await Capture(Path.Combine(evidence, "semantic-editor.png"));

            string package = Path.Combine(evidence, "studio-package");
            Directory.CreateDirectory(package);
            await Click(_buildPackage.GetGlobalRect().GetCenter());
            Require(_packageChooser.Visible, "Studio did not offer a package folder.");
            _packageChooser.EmitSignal(FileDialog.SignalName.DirSelected, package);
            _packageChooser.Hide();
            var built = NativePackage.Open(Path.Combine(package, NativeContentJson.PackageFileName));
            Require(built.Project.Authoring is null && built.Project.Maps.All(map => map.Authoring is null),
                "The runtime received authoring data in place of ordinary native maps.");
            GD.Print($"FORGE_STUDIO_AUTHORING PASS {built.Fingerprint}");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"Forge semantic Studio proof failed: {error}");
            GetTree().Quit(1);
        }
    }

    private void VerifyNativeFieldsSurviveForms()
    {
        var map = ActiveMap!;
        var ranger = map.Actors.Single(actor => actor.Id == "ranger-vale");
        var sight = new NativeTrainerSight(ranger.Id, 3, "Well done, trainer.");
        var grass = new NativePoint(3, 8);
        var draft = ForgeWorkspace.Paint(_source!.Project, map.Id, new(grass, grass, Terrain: NativeTerrain.Grass));
        draft = ForgeWorkspace.PutActor(draft, map.Id, ranger with { TrainerSight = sight }, ranger.Id);
        Commit(draft with
        {
            Maps = draft.Maps.Select(item => item.Id == map.Id ? item with
            {
                CampaignMapType = NativeCampaignMapType.Route,
                Encounters =
                [
                    new(NativeEncounterMethod.Water, 30, [new((ushort)SpeciesId.Magikarp, 5, 6, 100)]),
                    new(NativeEncounterMethod.Land, 60, [new((ushort)SpeciesId.Zigzagoon, 4, 5, 100)])
                ]
            } : item).ToArray()
        });

        _inspected = ranger.At;
        ShowActor();
        _actorFacing.Select(_actorFacing.GetItemIndex((int)NativeFacing.Down));
        _actorDialog.GetOkButton().EmitSignal(Button.SignalName.Pressed);
        Require(!_actorDialog.Visible && ActiveMap!.Actors.Single(actor => actor.Id == ranger.Id) is
            { TrainerSight: var savedSight, Facing: NativeFacing.Down } && savedSight == sight,
            $"Editing the actor lost its trainer sight settings. {_actorError.Text}");

        ShowMapEncounters();
        Require(_encounterRate.Value == 60, "The land form opened the water table.");
        _encounterRate.Value = 70;
        _encounterDialog.EmitSignal(AcceptDialog.SignalName.Confirmed);
        Require(!_encounterDialog.Visible && ActiveMap!.Encounters is
            [{ Method: NativeEncounterMethod.Water, Rate: 30 }, { Method: NativeEncounterMethod.Land, Rate: 70 }],
            $"Saving a land edit changed the water table. {_encounterNotice.Text}");

        ShowMapEncounters();
        _encounterSlotDraft.Clear();
        _encounterDialog.EmitSignal(AcceptDialog.SignalName.Confirmed);
        Require(!_encounterDialog.Visible, $"Removing the land table failed. {_encounterNotice.Text}");
        RequireNativeFieldsAfterLandRemoval();
    }

    private void RequireNativeFieldsAfterLandRemoval()
    {
        Require(ActiveMap!.Encounters is
            [{ Method: NativeEncounterMethod.Water, Rate: 30,
                Slots: [{ Species: (ushort)SpeciesId.Magikarp, MinLevel: 5, MaxLevel: 6, Weight: 100 }] }] &&
            ActiveMap.Actors.Single(actor => actor.Id == "ranger-vale").TrainerSight ==
            new NativeTrainerSight("ranger-vale", 3, "Well done, trainer."),
            "Removing or reopening the land table lost the water table or trainer sight settings.");
    }

    private void VerifyTreeSource(string checkout)
    {
        var reference = LegacyWorkspace.Render(LegacyWorkspace.Open(checkout, "MAP_RUSTBORO_CITY"));
        var expected = ForgeWorkspace.Crop(reference, 26 * 16, 26 * 16, 32, 48);
        foreach (string id in new[] { "hoenn-tree", "route-tree" })
        {
            var prefab = ForgeWorkspace.Prefab(_source!.Project, id);
            var preview = ForgeWorkspace.RenderPrefab(_source, prefab);
            Require(preview.Width == 32 && preview.Height == 48 && preview.Rgba.AsSpan().SequenceEqual(expected.Rgba),
                $"The complete {id} preview differs from its Rustboro source pixels.");
            Require(prefab.Navigation is [NativeTerrain.Walk, NativeTerrain.Walk, NativeTerrain.Blocked,
                NativeTerrain.Blocked, NativeTerrain.Blocked, NativeTerrain.Blocked] &&
                prefab.Elevations is [3, 3, 0, 0, 0, 0],
                "The tree lost the original walkable foreground or trunk collision.");
        }
    }

    private async Task VerifyPrefabExtraction(string checkout, string evidence)
    {
        LoadLegacy(checkout, "MAP_PETALBURG_CITY");
        await NextFrame();
        Require(_save.Disabled && !_canvas.CanPaint, "Legacy extraction must start with a read-only map.");
        await Click(_extractPrefab.GetGlobalRect().GetCenter());
        await DragCells(new(9, 16), new(12, 19));
        Require(_prefabFile.Visible, "Selecting the legacy rectangle did not open prefab export.");
        string path = Path.Combine(evidence, "extracted-house.json");
        _prefabFile.EmitSignal(FileDialog.SignalName.FileSelected, path);
        _prefabFile.Hide();
        var prefab = NativeContentFiles.Parse<NativePrefab>(File.ReadAllBytes(path));
        Require(prefab is { Width: 4, Height: 4 } && prefab.Attachments is [{ At: { X: 1, Y: 3 }, Kind: NativeAttachmentKind.Door }] &&
            prefab.Layers.Any(layer => layer.Foreground), "The legacy extraction lost its full footprint, local door or foreground.");
    }

    private async Task VerifyPrefabAuthoring()
    {
        PickResource(ResourceKind.Prefabs, "hoenn-tree");
        await Click(CanvasPoint(new(6, 8)));
        Require(InstanceAt(new(6, 8))?.Id == "hoenn-tree-1", "The prefabricated tree did not stamp its footprint.");
        await Click(_undoCommand.GetGlobalRect().GetCenter());
        Require(InstanceAt(new(6, 8)) is null && !Dirty, "Undo did not restore all cells of the tree at once.");
        await Click(_redoCommand.GetGlobalRect().GetCenter());
        Require(InstanceAt(new(6, 8))?.Id == "hoenn-tree-1" && Dirty, "Redo did not restore the tree instance.");
        BeginMoveInstance();
        await Click(CanvasPoint(new(5, 8)));
        Require(InstanceAt(new(5, 8)) is { Id: "hoenn-tree-1", At: { X: 5, Y: 8 } } && InstanceAt(new(7, 8)) is null,
            "Moving the tree did not release its original footprint.");
        int canopyY = ForgeWorkspace.Prefab(_source!.Project, "hoenn-tree").Height == 3 ? 8 : 9;
        Require(_composedMap!.Layers.Any(layer => layer.Id == "canopy" && layer.Foreground &&
            layer.Tiles[_composedMap.Index(new(5, canopyY))] is not null), "The moved tree did not retain canopy depth.");
        await Click(CanvasPoint(new(6, 0)));
        Require(ActiveMap!.PrefabInstances.All(instance => instance.At != new NativePoint(6, 0)),
            "An overlapping stamp was accepted.");
    }

    private async Task VerifyTerrainAuthoring()
    {
        foreach (var (x, y, tile) in new[] { (10, 7, "0200"), (12, 7, "0201"), (15, 7, "0202"),
            (10, 8, "0208"), (12, 8, "0209"), (15, 8, "0210"), (10, 9, "0216"), (12, 9, "0217"), (15, 9, "0218") })
            VerifyTile(new(x, y), $"metatile-{tile}");
        PickResource(ResourceKind.TerrainBrushes, "pond-water");
        _eraseTerrain.SetPressedNoSignal(true);
        await DragCells(new(15, 7), new(15, 9));
        VerifyTile(new(14, 9), "metatile-0218");
        VerifyTile(new(15, 9), "metatile-0001");
        _eraseTerrain.SetPressedNoSignal(false);
        await DragCells(new(15, 7), new(16, 9));
        VerifyTile(new(14, 9), "metatile-0217");
        VerifyTile(new(16, 9), "metatile-0218");
        _eraseTerrain.SetPressedNoSignal(true);
        var before = _source!.Project;
        await Click(CanvasPoint(new(12, 8)));
        Require(ReferenceEquals(before, _source.Project) && _status.Text.Contains("mask", StringComparison.OrdinalIgnoreCase),
            "A missing concave bank was accepted or left a partial edit.");
        _eraseTerrain.SetPressedNoSignal(false);
    }

    private async Task<NativePoint> VerifyActorAuthoring(string eventId)
    {
        PickResource(ResourceKind.RawTiles);
        await SelectWorkspaceProof(Workspace.Actors);
        await Click(_inspect.GetGlobalRect().GetCenter());
        await Click(CanvasPoint(new(7, 7)));
        await Click(_editActor.GetGlobalRect().GetCenter());
        Require(_actorDialog.Visible, "The NPC cell command did not open its form.");
        _actorId.Text = "studio-guide";
        _actorFilter.Text = "BOY_1";
        _actorFilter.EmitSignal(LineEdit.SignalName.TextChanged, _actorFilter.Text);
        int spriteIndex = Enumerable.Range(0, _actorArtList.ItemCount).Single(i =>
            _actorArtList.GetItemMetadata(i).AsString() == "OBJ_EVENT_GFX_BOY_1");
        _actorArtList.Select(spriteIndex);
        _actorArtList.EmitSignal(ItemList.SignalName.ItemSelected, spriteIndex);
        Require(_actorSprite.Texture is not null, "The campaign sprite could not be previewed.");
        _actorEvent.Select(Array.IndexOf(_actorEventIds, eventId) + 1);
        _actorDialog.GetOkButton().EmitSignal(Button.SignalName.Pressed);
        Require(!_actorDialog.Visible && ActiveMap!.Actors.Any(actor => actor.Id == "studio-guide" && actor.At == new NativePoint(7, 7)),
            $"The NPC form did not place its actor. {_actorError.Text}");
        await NextFrame();
        _inspected = new NativePoint(7, 7);
        ShowActor();
        await NextFrame();
        Require(_actorDialog.Visible && _editedActor?.Id == "studio-guide",
            "Inspecting the new NPC did not reopen its form.");
        var map = _composedMap!;
        var target = new[] { new NativePoint(8, 7), new(7, 6), new(6, 7), new(7, 8) }.First(point =>
            NativeContentValidation.IsWalkable(map, point) && point != map.Spawn &&
            map.Actors.All(actor => actor.At != point) && (map.StepTriggers ?? []).All(trigger => trigger.At != point));
        _actorX.Value = target.X;
        _actorY.Value = target.Y;
        _actorFacing.Select(_actorFacing.GetItemIndex((int)NativeFacing.Up));
        _actorHasVisibility.ButtonPressed = true;
        _actorHasVisibility.EmitSignal(BaseButton.SignalName.Toggled, true);
        _actorVisibilityFlag.Text = "studio-guide-visible";
        _actorVisibilityValue.ButtonPressed = false;
        _actorDialog.GetOkButton().EmitSignal(Button.SignalName.Pressed);
        Require(!_actorDialog.Visible && ActiveMap!.Actors.Any(actor => actor.Id == "studio-guide" && actor.Facing == NativeFacing.Up &&
            actor.At == target && actor.VisibleWhen == new NativeActorVisibility("studio-guide-visible", false) &&
            PreviewActor(actor) is not null), $"The NPC edit at {target} was lost. {_actorError.Text}");
        return target;
    }

    private async Task VerifyCampaignEventAuthoring(string eventId)
    {
        ShowEvent(eventId);
        _eventActionType.Select((int)EventActionKind.MoveActor);
        _eventAddAction.EmitSignal(Button.SignalName.Pressed);
        var choices = EventProofControls<OptionButton>();
        Require(choices.Any(choice => choice.Name == "RouteActor") && EventProofControls<ItemList>().Single().ItemCount == 1,
            "The movement action did not expose its actor and ordered segments.");
        var direction = choices.Single(input => input.Name == "RouteDirection");
        direction.Select((int)NativeFacing.Right);
        direction.EmitSignal(OptionButton.SignalName.ItemSelected, (int)NativeFacing.Right);
        Require(CurrentEventActions().Last() is MoveActorAction { Actor: "PLAYER", Segments: [{ Direction: NativeFacing.Right, Tiles: 1 }] },
            "The movement editor did not change the selected direction.");

        _eventActionType.Select((int)EventActionKind.SetActorVisible);
        _eventAddAction.EmitSignal(Button.SignalName.Pressed);
        var actorChoice = EventProofControls<OptionButton>().Single();
        int actorIndex = Enumerable.Range(0, actorChoice.ItemCount).Single(index => actorChoice.GetItemText(index) == "studio-guide");
        actorChoice.Select(actorIndex);
        actorChoice.EmitSignal(OptionButton.SignalName.ItemSelected, actorIndex);
        Require(CurrentEventActions().Last() is SetActorVisibleAction { Actor: "studio-guide", Visible: true },
            "The actor visibility action did not retain its actor selection.");

        if (_source!.Project.Trainers is { Length: > 0 } trainers)
        {
            string trainer = trainers[0].Id;
            _eventActionType.Select((int)EventActionKind.TrainerBattle);
            _eventAddAction.EmitSignal(Button.SignalName.Pressed);
            var trainerChoice = EventProofControls<OptionButton>().Single();
            int trainerIndex = Enumerable.Range(0, trainerChoice.ItemCount).Single(index => trainerChoice.GetItemText(index) == trainer);
            trainerChoice.Select(trainerIndex);
            trainerChoice.EmitSignal(OptionButton.SignalName.ItemSelected, trainerIndex);
            var dialogue = EventProofControls<TextEdit>();
            dialogue[0].Text = "Meet me here.";
            dialogue[0].EmitSignal(TextEdit.SignalName.TextChanged);
            dialogue[1].Text = "You won.";
            dialogue[1].EmitSignal(TextEdit.SignalName.TextChanged);
            Require(CurrentEventActions().Last() is TrainerBattleAction { Trainer: var selectedTrainer, Intro: "Meet me here.", Defeat: "You won." } &&
                selectedTrainer == trainer, "The trainer battle form did not preserve its selected trainer and dialogue.");

            _eventActionType.Select((int)EventActionKind.CheckTrainerDefeated);
            _eventAddAction.EmitSignal(Button.SignalName.Pressed);
            trainerChoice = EventProofControls<OptionButton>().Single();
            trainerIndex = Enumerable.Range(0, trainerChoice.ItemCount).Single(index => trainerChoice.GetItemText(index) == trainer);
            trainerChoice.Select(trainerIndex);
            trainerChoice.EmitSignal(OptionButton.SignalName.ItemSelected, trainerIndex);
            var then = _eventProperties.GetChildren().OfType<HBoxContainer>().Last().GetChild<Button>(0);
            then.EmitSignal(Button.SignalName.Pressed);
            _eventActionType.Select((int)EventActionKind.Dialogue);
            _eventAddAction.EmitSignal(Button.SignalName.Pressed);
            var branchText = _eventProperties.GetChildren().OfType<TextEdit>().Single();
            branchText.Text = "The trainer is already defeated.";
            branchText.EmitSignal(TextEdit.SignalName.TextChanged);
            ExitEventBranch();
            int defeatedAction = CurrentEventActions().Length - 1;
            EnterEventBranch(defeatedAction, EventBranchKind.Otherwise);
            _eventActionType.Select((int)EventActionKind.Dialogue);
            _eventAddAction.EmitSignal(Button.SignalName.Pressed);
            branchText = _eventProperties.GetChildren().OfType<TextEdit>().Single();
            branchText.Text = "The trainer is still waiting.";
            branchText.EmitSignal(TextEdit.SignalName.TextChanged);
            ExitEventBranch();
            Require(CurrentEventActions().Last() is IfTrainerDefeatedAction
                {
                    Trainer: var defeatedTrainer,
                    Then: [SayAction { Text: "The trainer is already defeated." }],
                    Otherwise: [SayAction { Text: "The trainer is still waiting." }]
                } &&
                defeatedTrainer == trainer, "The trainer-defeat branch editor did not keep its nested dialogue.");
        }

        _eventDialog.GetOkButton().EmitSignal(Button.SignalName.Pressed);
        Require(!EventDialogOpen && ActiveMap!.Events.Single(entry => entry.Id == eventId).Actions
            .Any(action => action is MoveActorAction { Actor: "PLAYER" }), $"The campaign action editor failed to save. {_eventNotice.Text}");
        await NextFrame();
    }

    private T[] EventProofControls<T>() where T : Control =>
        _eventProperties.FindChildren("*", typeof(T).Name, recursive: true, owned: false).OfType<T>().ToArray();

    private string VerifyStepTriggerAuthoring(string eventId)
    {
        NativeMap map = ActiveMap!;
        var triggerCell = Enumerable.Range(0, map.Width * map.Height)
            .Select(index => new NativePoint(index % map.Width, index / map.Width))
            .First(point => NativeContentValidation.IsWalkable(map, point) && point != map.Spawn &&
                map.Actors.All(actor => actor.At != point) && (map.StepTriggers ?? []).All(trigger => trigger.At != point));
        ShowEvent(eventId);
        _eventStepTriggers.EmitSignal(Button.SignalName.Pressed);
        Require(_stepTriggerDialog.Visible, "Events did not open the coordinate trigger editor.");
        _stepTriggerNew.EmitSignal(Button.SignalName.Pressed);
        string triggerId = "studio-coordinate-trigger";
        for (int suffix = 2; ActiveMap!.StepTriggers?.Any(trigger => trigger.Id.Equals(triggerId, StringComparison.OrdinalIgnoreCase)) == true; suffix++)
            triggerId = $"studio-coordinate-trigger-{suffix}";
        _stepTriggerId.Text = triggerId;
        _stepTriggerX.Value = triggerCell.X;
        _stepTriggerY.Value = triggerCell.Y;
        int eventIndex = Array.IndexOf(_stepTriggerEventIds, eventId);
        _stepTriggerEvent.Select(eventIndex);
        _stepTriggerVariable.Text = "studio-step-stage";
        _stepTriggerValue.Value = 2;
        _stepTriggerSave.EmitSignal(Button.SignalName.Pressed);
        _stepTriggerDialog.GetOkButton().EmitSignal(Button.SignalName.Pressed);
        Require(!_stepTriggerDialog.Visible && ActiveMap!.StepTriggers?.Any(trigger =>
            trigger.Id == triggerId && trigger.At == triggerCell && trigger.Event == eventId &&
            trigger.Variable == "studio-step-stage" && trigger.Value == 2) == true,
            $"The coordinate trigger form did not apply its event and condition. {_stepTriggerNotice.Text}");
        Require(EventDialogOpen, "Closing the coordinate trigger editor did not return to Events.");
        _eventDialog.Hide();
        return triggerId;
    }

    private async Task VerifyPathAuthoring()
    {
        const string top = "metatile-0281", bottom = "metatile-0297";
        VerifyTile(new(17, 4), top);
        VerifyTile(new(17, 5), bottom);
        var orchard = ForgeWorkspace.MaterializeMap(_source!.Project, "MAP_FORGE_ORCHARD");
        Require(orchard.Layers[0].Tiles[orchard.Index(new(0, 4))] == top &&
            orchard.Layers[0].Tiles[orchard.Index(new(0, 5))] == bottom, "The path breaks across the map connection.");

        PickResource(ResourceKind.TerrainBrushes, "survey-path");
        await DragCells(new(1, 8), new(2, 8));
        VerifyTile(new(1, 8), "metatile-0296");
        VerifyTile(new(1, 7), "metatile-0288");
        await Click(_undoCommand.GetGlobalRect().GetCenter());
        VerifyTile(new(1, 7), "metatile-0296");
        VerifyTile(new(1, 8), "metatile-0001");
    }

    private async Task VerifyWarpAuthoring()
    {
        await Click(_inspect.GetGlobalRect().GetCenter());
        await Click(CanvasPoint(new(6, 3)));
        await Click(_editLinks.GetGlobalRect().GetCenter());
        Require(_linkDialog.Visible && LinkDoor && _fromX.Value == 6 && _fromY.Value == 3 && _toX.Value == 3 && _toY.Value == 5,
            "Links did not pick up the inspected prefab door and arrival cell.");
        _linkDialog.EmitSignal(ConfirmationDialog.SignalName.CustomAction, "remove");
        Require(ActiveMap!.Warps.Length == 0 && _composedMap!.Terrain[_composedMap.Index(new(6, 3))] == NativeTerrain.Walk,
            $"Unlinking did not release the prefab door. {_linkError.Text}");
        ShowLinks();
        _linkTarget.Select(Array.IndexOf(_linkTargets, "MAP_FORGE_WORKSHOP"));
        _fromWarp.Text = "workshop-door";
        _toWarp.Text = "creek-door";
        _toX.Value = 3;
        _toY.Value = 5;
        _linkDialog.GetOkButton().EmitSignal(Button.SignalName.Pressed);
        Require(!_linkDialog.Visible && ActiveMap.Warps.Single().At == new NativePoint(6, 3), $"The two doors could not be linked. {_linkError.Text}");
    }

    private void PickResource(ResourceKind kind, string? id = null)
    {
        _resourceKind.Select((int)kind);
        ChangeResourceMode();
        if (id is null) return;
        int item = Enumerable.Range(0, _resourceList.ItemCount).Single(i => _resourceList.GetItemMetadata(i).AsString() == id);
        _resourceList.Select(item);
        _resourceList.EmitSignal(ItemList.SignalName.ItemSelected, item);
    }

    private void VerifyTile(NativePoint cell, string tile) => Require(_composedMap!.Layers.First(layer => layer.Id == "ground")
        .Tiles[_composedMap.Index(cell)] == tile, $"Terrain at ({cell.X}, {cell.Y}) did not resolve to {tile}.");

    private Vector2 CanvasPoint(NativePoint cell) => _canvas.GetGlobalRect().Position + _canvas.PointCenter(cell);

    private async Task DragCells(NativePoint start, NativePoint end)
    {
        Vector2 origin = CanvasPoint(start), target = CanvasPoint(end);
        using (var down = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = origin, GlobalPosition = origin })
            Input.ParseInputEvent(down);
        Input.FlushBufferedEvents();
        await NextFrame();
        using (var move = new InputEventMouseMotion { ButtonMask = MouseButtonMask.Left, Position = target, GlobalPosition = target, Relative = target - origin })
            Input.ParseInputEvent(move);
        using (var up = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = target, GlobalPosition = target })
            Input.ParseInputEvent(up);
        Input.FlushBufferedEvents();
        await NextFrame();
    }
}

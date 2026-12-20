using Godot;
using Emerald.Application;
using Emerald.MapImport;
using Emerald.World;
using File = System.IO.File;

public partial class TraversalHost : Control
{
    public override void _Input(InputEvent input)
    {
        if (!_ready || _finishing)
            return;
        if (input is InputEventJoypadButton && _fieldOptions is not null)
        {
            GetViewport().SetInputAsHandled();
            if (_fieldCodeDialog is not { Visible: true } && OptionsController.Translate(input, _fieldBindings, _fieldCapture) is { } menuKey)
                HandleFieldOptions(menuKey, menuKey.PhysicalKeycode);
            return;
        }
        if (input is not InputEventKey key)
            return;
        if (_fieldCodeDialog is { Visible: true } dialog)
        {
            dialog.HandleEscape(key);
            return;
        }
        Key physical = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        if (_developerFieldMenu?.AcceptingText != true && ProductControls.HandleWindowShortcut(key))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleFieldOptions(key, physical))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        Key code = ProductControls.Normalize(_productBindings, physical, _productOptions);
        if (_developerFieldMenu is { Visible: true } developer)
        {
            if (physical == Key.F10 && !developer.AcceptingText)
            {
                if (key is { Pressed: true, Echo: false })
                    CloseDeveloperField();
                GetViewport().SetInputAsHandled();
            }
            else if (developer.HandleKey(key, physical, DeveloperMenuAction(physical, code)))
                GetViewport().SetInputAsHandled();
            return;
        }
        if (_evolutionPlayback.HandleInput(_session, _battleVisual.Busy, key, code))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleEasyChatInput(key, code))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleFieldRegionMap(code, key.Pressed))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandlePcPresentationInput(key, code))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleNicknameKey(key))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandlePokemonSelectionInput(key, code))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.Echo && (_session.Events?.Menus?.StorageGroupActive != true ||
            code is not (Key.Up or Key.Down or Key.Left or Key.Right)))
            return;
        if (_session.FishingOwnsInput)
        {
            _held.Clear();
            if (key.Pressed && code is Key.Z or Key.Space or Key.X or Key.Escape)
                _session.SubmitFishingCommand(code is Key.X or Key.Escape);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.Pressed && HandleBattleMoveMenuShortcut(physical, code))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleBattlePlaybackInput(key, code))
            return;
        if (_session.Events?.WallyTutorial is { Snapshot: not null })
            return;
        if (HandleSourceSave(code, key.Pressed))
            return;
        if (HandleDeveloperShortcut(key, physical))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (HandleProductPause(code, key.Pressed))
            return;
        if (key.Pressed)
            _held.Add(code);
        else
            _held.Remove(code);
        RecordFieldKey(key, code, physical);
        if (!key.Pressed)
            return;

        if (HandleGameSaveKey(code))
            return;
        if (HandleBattleInput(code))
            return;
        if (code is Key.Z or Key.Enter or Key.Space)
            EventProductCommands.Activate(_session);
        if (code is Key.X or Key.Escape)
            _session.Events?.CancelDialogue();
        if (_forgeLaunch is null && code == Key.F2)
            OpenDiagnostic("res://MapHost.tscn");
        if (_forgeLaunch is null && code == Key.F3)
            OpenDiagnostic("res://Main.tscn");
    }

    private Facing? HeldDirection()
    {
        if (_held.Contains(Key.Up) || _held.Contains(Key.W))
            return Facing.Up;
        if (_held.Contains(Key.Down) || _held.Contains(Key.S))
            return Facing.Down;
        if (_held.Contains(Key.Left) || _held.Contains(Key.A))
            return Facing.Left;
        if (_held.Contains(Key.Right) || _held.Contains(Key.D))
            return Facing.Right;
        return null;
    }

    private void Inspect(InputEvent input)
    {
        if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse)
            return;
        var pixel = _camera.GetScreenCenterPosition() - new Vector2(120, 80) + mouse.Position / 3;
        foreach (var pair in _placements)
        {
            var map = _session.Catalogue.Find(pair.Key)!;
            int x = (int)Math.Floor((pixel.X - pair.Value.X) / 16), y = (int)Math.Floor((pixel.Y - pair.Value.Y) / 16);
            if (map.Cell(x, y) is { } c)
            {
                _inspect.Text = $"{map.Name} ({x},{y}) · raw 0x{c.Raw:X4} · metatile {c.MetatileId} · colisión {c.Collision} · elevación {c.Elevation} · behavior {c.Behavior} · atributos 0x{c.RawAttributes:X4}";
                break;
            }
        }
    }
}

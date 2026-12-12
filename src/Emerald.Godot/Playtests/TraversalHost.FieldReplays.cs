using System.Text.Json;
using Emerald.Application;
using Godot;
using File = System.IO.File;

public partial class TraversalHost
{
    private readonly List<TraversalSnapshot> _frames = [];
    private readonly List<object> _visualChecks = [];
    private readonly List<object> _renderFrames = [];
    private string? _lastMap;
    private MovementReplayDefinition? _movementReplay;
    private readonly List<MovementReplayFrame> _movementFrames = [];
    private readonly List<object> _movementVisualFrames = [];
    private EventReplayDefinition? _interiorReplay;
    private readonly List<object> _interiorFrames = [];
    private TraversalReplay? _replay;
    private EventReplayDefinition? _eventReplay;
    private readonly List<EventReplayFrame> _eventFrames = [];
    private long _shownRevision = -1;
    private string? _shownExecution;

    private void ReadFieldReplayArguments(string[] args)
    {
        bool replay = args.Contains("--movement-replay") || args.Contains("--interiors-replay") ||
            args.Contains("--traversal-replay") || args.Contains("--events-replay");
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, replay);
        _evidence = args.FirstOrDefault(a => a.StartsWith("--evidence-dir=", StringComparison.Ordinal))?[15..];
        if (args.Contains("--traversal-replay"))
            _replay = JsonSerializer.Deserialize<TraversalReplay>(Godot.FileAccess.GetFileAsString("res://Fixtures/traversal-replay.json"))!;
        if (args.Contains("--events-replay"))
            _eventReplay = JsonSerializer.Deserialize<EventReplayDefinition>(Godot.FileAccess.GetFileAsString("res://Fixtures/events-052-replay.json"))!;
        if (args.Contains("--interiors-replay"))
            _interiorReplay = JsonSerializer.Deserialize<EventReplayDefinition>(Godot.FileAccess.GetFileAsString("res://Fixtures/interiors-054-replay.json"))!;
        if (args.Contains("--movement-replay"))
            _movementReplay = JsonSerializer.Deserialize<MovementReplayDefinition>(Godot.FileAccess.GetFileAsString("res://Fixtures/movement-057-replay.json"))!;
    }

    private void RecordFieldReplayTick(TraversalSnapshot snapshot)
    {
        if (_replay is null && _eventReplay is null && _movementReplay is null && _interiorReplay is null)
            return;

        if (_replay is not null)
            _frames.Add(snapshot);
        if (_eventReplay is not null)
        {
            _eventFrames.Add(new(snapshot, _session.Events!.Snapshot));
            var dialog = _session.Events.Snapshot.Dialogue;
            if (dialog is not null && (dialog.Revision != _shownRevision || dialog.ExecutionId != _shownExecution))
            {
                CaptureEvent($"dialogue-{dialog.ExecutionId}-page-{dialog.Page}");
                _shownRevision = dialog.Revision;
                _shownExecution = dialog.ExecutionId;
            }
            if (snapshot.Tick == _eventReplay.TotalTicks)
            {
                _finishing = true;
                FinishEventReplay();
            }
        }
        if (_replay is not null && (snapshot.Map != _lastMap || snapshot.Tick is 4 or 24 or 160 ||
            snapshot.Tick % 400 == 0 || snapshot.Tick == _replay.TotalTicks))
            Capture("tick-" + snapshot.Tick);
        if (_interiorReplay is not null)
        {
            UpdateVisual(0);
            _interiorFrames.Add(new
            {
                world = snapshot,
                warp = _session.WarpSnapshot,
                events = _session.Events!.Snapshot,
                actors = _session.Actors,
                camera = new[] { _camera.GetScreenCenterPosition().X, _camera.GetScreenCenterPosition().Y },
                avatar = new[] { _avatar.Position.X, _avatar.Position.Y }
            });
            if (snapshot.Map != _lastMap || snapshot.Tick % 200 == 0 || snapshot.Tick == _interiorReplay.TotalTicks)
                Capture("interior-tick-" + snapshot.Tick);
            if (snapshot.Tick >= _interiorReplay.TotalTicks)
            {
                _finishing = true;
                FinishInteriorReplay();
            }
        }
        if (_movementReplay is not null)
        {
            _movementFrames.Add(new(snapshot, _session.Events!.Snapshot, _session.Actors, _session.Events.MovementPoses, _session.Events.ProgramCounter));
            if (snapshot.Tick is 16 or 24 or 40 or 45 or 46 or 68 or 83 or 99 or 139 or 169 or 188 or 219 or 280)
                Capture("movement-tick-" + snapshot.Tick);
            if (snapshot.Tick >= _movementReplay.TotalTicks)
            {
                _finishing = true;
                FinishMovementReplay();
            }
        }
        _lastMap = snapshot.Map;
        if (_replay is not null && snapshot.Tick >= _replay.TotalTicks)
        {
            _finishing = true;
            FinishReplay();
        }
    }

    private void RecordFieldReplayFrame(float fraction)
    {
        if (_replay is not null)
            _renderFrames.Add(new
            {
                tick = _session.Snapshot.Tick,
                map = _session.Snapshot.Map,
                avatar = new[] { _avatar.Position.X, _avatar.Position.Y },
                camera = new[] { _camera.GetScreenCenterPosition().X, _camera.GetScreenCenterPosition().Y },
                frame = (int)(_avatar.RegionRect.Position.X / 16)
            });
        if (_movementReplay is not null)
            _movementVisualFrames.Add(new
            {
                tick = _session.Snapshot.Tick,
                fraction,
                avatar = new[] { _avatar.Position.X, _avatar.Position.Y },
                camera = new[] { _camera.GetScreenCenterPosition().X, _camera.GetScreenCenterPosition().Y },
                actors = _npcs.Where(pair => pair.Value.Visible).Select(pair => new
                {
                    id = pair.Key,
                    position = new[] { pair.Value.Position.X, pair.Value.Position.Y },
                    diagnostic_marker = pair.Value.Texture is null
                }).ToArray()
            });
    }

    private async void Capture(string label)
    {
        if (_evidence is null)
            return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Directory.CreateDirectory(_evidence);
        using var view = _viewport.GetTexture().GetImage();
        view.SavePng(Path.Combine(_evidence, label + "-view.png"));
        if (_trainerProofMode is not null || _gameSaveProof is not null)
        {
            using var window = GetViewport().GetTexture().GetImage();
            window.SavePng(Path.Combine(_evidence, label + "-window.png"));
        }
        _visualChecks.Add(new
        {
            tick = _session.Snapshot.Tick,
            map = _session.Snapshot.Map,
            avatar = new[] { _avatar.Position.X, _avatar.Position.Y },
            camera = new[] { _camera.GetScreenCenterPosition().X, _camera.GetScreenCenterPosition().Y },
            frame = (int)(_avatar.RegionRect.Position.X / 16),
            visible = _avatar.Visible
        });
    }

    private async void FinishReplay()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_evidence is null)
            throw new InvalidOperationException("Evidence directory required.");
        Directory.CreateDirectory(_evidence);
        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(Path.Combine(_evidence, "replay.json"), JsonSerializer.Serialize(new
        {
            method = "Godot Input.ParseInputEvent keyboard events → product _Input → Application.Tick → historical WorldState",
            frames = _frames,
            signals = _session.Signals,
            checkpoints = _session.Checkpoints,
            final = _session.Snapshot,
            input_events = _inputEvents,
            visual_checks = _visualChecks,
            render_frames = _renderFrames
        }, options));
        using var window = GetViewport().GetTexture().GetImage();
        window.SavePng(Path.Combine(_evidence, "final-window.png"));
        GD.Print($"TRAVERSAL_REPLAY_COMPLETE ticks={_frames.Count} steps={_session.Snapshot.CompletedSteps} transitions={_session.Snapshot.Transitions} input_events={_inputEvents.Count}");
        GetTree().Quit();
    }

    private async void FinishMovementReplay()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (_evidence is null)
            throw new InvalidOperationException("Evidence directory required.");
        Directory.CreateDirectory(_evidence);
        File.WriteAllText(Path.Combine(_evidence, "movement-replay.json"), JsonSerializer.Serialize(new
        {
            frames = _movementFrames,
            visual_frames = _movementVisualFrames,
            signals = _session.Events!.Signals,
            movement_signals = _session.Events.MovementSignals,
            input_events = _inputEvents,
            final = _movementFrames[^1],
            method = "Godot keyboard input → product _Input → existing Application clock → existing source executor/scheduler/World"
        }, new JsonSerializerOptions { WriteIndented = true }));
        using var window = GetViewport().GetTexture().GetImage();
        window.SavePng(Path.Combine(_evidence, "movement-final.png"));
        GD.Print($"MOVEMENT_REPLAY_COMPLETE ticks={_movementFrames.Count} locks={_session.Events.Snapshot.LockCount} releases={_session.Events.Snapshot.ReleaseCount}");
        GetTree().Quit();
    }

    private async void FinishInteriorReplay()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (_evidence is null)
            throw new InvalidOperationException("Evidence directory required.");
        Directory.CreateDirectory(_evidence);
        File.WriteAllText(Path.Combine(_evidence, "interior-replay.json"), JsonSerializer.Serialize(new
        {
            frames = _interiorFrames,
            signals = _session.Signals,
            event_signals = _session.Events!.Signals,
            input_events = _inputEvents,
            final = _session.Snapshot,
            warp = _session.WarpSnapshot,
            method = "Godot Input.ParseInputEvent → product _Input → Application.Tick → World; source-authentic door/arrow rules"
        }, new JsonSerializerOptions { WriteIndented = true }));
        using var window = GetViewport().GetTexture().GetImage();
        window.SavePng(Path.Combine(_evidence, "interior-final.png"));
        GD.Print($"INTERIOR_REPLAY_COMPLETE ticks={_interiorFrames.Count} steps={_session.Snapshot.CompletedSteps} transitions={_session.Snapshot.Transitions}");
        GetTree().Quit();
    }

    private async void CaptureEvent(string label)
    {
        if (_evidence is null)
            return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Directory.CreateDirectory(_evidence);
        using var window = GetViewport().GetTexture().GetImage();
        window.SavePng(Path.Combine(_evidence, label + ".png"));
    }

    private async void FinishEventReplay()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (_evidence is null)
            throw new InvalidOperationException("Evidence directory required.");
        Directory.CreateDirectory(_evidence);
        File.WriteAllText(Path.Combine(_evidence, "event-replay.json"), JsonSerializer.Serialize(new
        {
            frames = _eventFrames,
            signals = _session.Events!.Signals,
            input_events = _inputEvents,
            final = _eventFrames[^1],
            method = "Godot input events → unchanged product controls → Application → historical executor"
        }, new JsonSerializerOptions { WriteIndented = true }));
        using var window = GetViewport().GetTexture().GetImage();
        window.SavePng(Path.Combine(_evidence, "event-final.png"));
        GD.Print($"EVENT_REPLAY_COMPLETE ticks={_eventFrames.Count} locks={_session.Events.Snapshot.LockCount} releases={_session.Events.Snapshot.ReleaseCount}");
        GetTree().Quit();
    }
}

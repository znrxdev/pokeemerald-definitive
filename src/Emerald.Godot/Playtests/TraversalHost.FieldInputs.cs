using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private readonly List<object> _inputEvents = [];
    private string? _replayDirection;

    private void RecordFieldKey(InputEventKey input, Key code, Key physical)
    {
        bool replay = _replay is not null || _eventReplay is not null ||
            _interiorReplay is not null || _movementReplay is not null;
        if (_evidence is null && !replay)
            return;

        _inputEvents.Add(new
        {
            tick = _session.Snapshot.Tick + 1,
            key = code.ToString(),
            physical = physical.ToString(),
            pressed = input.Pressed,
            origin = replay ? "Godot Input.ParseInputEvent → _Input" : "product keyboard"
        });
    }

    private void RecordNicknameKey(InputEventKey input, Key code, Key physical)
    {
        if (_evidence is null)
            return;

        _inputEvents.Add(new
        {
            tick = _session.Snapshot.Tick + 1,
            key = code.ToString(),
            physical = physical.ToString(),
            input.Unicode,
            input.CtrlPressed,
            origin = "normal nickname keyboard → Application editor"
        });
    }

    private void DriveFieldPlaytests(long nextTick)
    {
        DriveWorldFixes001(nextTick);
        if (_finishing)
            return;
        DriveWildCampaignValidation(nextTick);
        DriveNewGameValidation(nextTick);
        if (_finishing)
            return;
        DriveBreakthroughProof(nextTick);
        DriveGameSaveReadProof(nextTick);
        DriveTrainerIntegrationProof(nextTick);
        if (_finishing)
            return;

        if (_replay is not null)
        {
            foreach (var input in _replay.Inputs.Where(input => input.Tick == nextTick))
                Inject(input.Direction);
        }
        ReplayKeys(_movementReplay?.Inputs, nextTick);
        ReplayKeys(_eventReplay?.Inputs, nextTick);
        ReplayKeys(_interiorReplay?.Inputs, nextTick);
    }

    private static void ReplayKeys(EventReplayInput[]? inputs, long nextTick)
    {
        if (inputs is null)
            return;

        foreach (var input in inputs.Where(input => input.Tick == nextTick))
        {
            var code = Enum.Parse<Key>(input.Key);
            using var key = new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = input.Pressed };
            Input.ParseInputEvent(key);
            Input.FlushBufferedEvents();
        }
    }

    private static Key KeyFor(string direction) => direction switch
    {
        "Up" => Key.Up,
        "Down" => Key.Down,
        "Left" => Key.Left,
        _ => Key.Right
    };

    private void Inject(string? directionToHold)
    {
        InputEventKey Create(string direction, bool pressed)
        {
            var code = ProductControls001.Physical(_productBindings, KeyFor(direction));
            return new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = pressed };
        }
        using var released = _replayDirection is { } previous ? Create(previous, false) : null;
        using var held = directionToHold is not null ? Create(directionToHold, true) : null;
        if (released is not null)
            Input.ParseInputEvent(released);
        if (held is not null)
            Input.ParseInputEvent(held);
        Input.FlushBufferedEvents();
        _replayDirection = directionToHold;
    }
}

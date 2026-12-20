using Emerald.World;

namespace Emerald.Application;

public enum PokemonCenterHealPhase
{
    PlacingBalls, WaitingBeforeFanfare, FlashingWaves, FlashingTogether,
    WaitingAfterFlash, RemovingBalls, WaitingForFanfare, AwaitingTaskCleanup, Complete, Cancelled
}

public sealed record PokemonCenterHealBall(int Slot, int CenterX, int CenterY, int PlacedAtTick);
public sealed record PokemonCenterHealCue(long Sequence, string ExecutionId, long SourceTick,
    int ElapsedTick, string Identity, bool Fanfare);
public sealed record PokemonCenterHealSnapshot(string ExecutionId, string Map, int ElapsedTick,
    PokemonCenterHealPhase Phase, bool Active, bool Complete,
    IReadOnlyList<PokemonCenterHealBall> Balls, int PaletteMode, int PaletteCounter,
    bool MonitorVisible, int MonitorFrame, int MonitorCenterX, int MonitorCenterY)
{
    public int SourceObjectPriority => 2;
    public MapPosition? Counter { get; init; }
}

/// <summary>
/// Source field-effect 25 presentation clock (field_effect.c:1140-1431).
/// Application retains party, healing, script and audio ownership elsewhere.
/// Each Advance is one source 60 Hz update: task first, then sprite callbacks.
/// Sound completion is supplied by SourceFanfareService067, never by render FPS
/// or an AudioStreamPlayer.finished signal. Inputs are verified non-egg count.
/// </summary>
public sealed class PokemonCenterHealEffect
{
    public const int NurseBowHeldDuration = 50;
    private static readonly (int X, int Y)[] BallOffsets = [(0,0),(6,0),(0,4),(6,4),(0,8),(6,8)];
    private static readonly int[] Brightness = [16,12,8,0];
    private readonly List<PokemonCenterHealBall> _balls = [];
    private readonly List<PokemonCenterHealCue> _cues = [];
    private int _remaining, _state, _taskState, _timer, _counter, _rounds;
    private int _paletteMode, _paletteCounter, _monitorStart = -1, _elapsed;
    private long? _lastTick;
    private bool _complete, _cancelled;
    public string ExecutionId { get; }
    public string Map { get; }
    public bool Complete => _complete;
    public bool Active => !_complete && !_cancelled;
    public IReadOnlyList<PokemonCenterHealCue> Cues => _cues.AsReadOnly();

    private readonly MapPosition? _counterAnchor;

    public PokemonCenterHealEffect(string executionId, string map, int nonEggPartyCount, MapPosition? counter = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(map);
        // Effective OW_IGNORE_EGGS_ON_HEAL=GEN9: count must come from the caller's
        // represented non-egg party. The zero/egg-only native path is not inferred.
        if (nonEggPartyCount is <1 or >6) throw new ArgumentOutOfRangeException(nameof(nonEggPartyCount));
        ExecutionId = executionId; Map = map; _remaining = nonEggPartyCount;
        _counterAnchor = counter;
    }

    public PokemonCenterHealSnapshot Snapshot
    {
        get
        {
            int age = _monitorStart < 0 ? -1 : _elapsed - _monitorStart;
            bool monitor = Active && age is >=0 and <=128;
            // Sprite callback observes animEnded one update after ANIMCMD_END;
            // the final source image remains visible for that intervening update.
            int frame = age < 0 ? 0 : Math.Min(age,127) / 16 % 2;
            return new(ExecutionId,Map,_elapsed,Phase,Active,_complete,
                Active && _state <= 4 ? _balls.ToArray() : [],_paletteMode,_paletteCounter,
                monitor,frame,124,24) { Counter = _counterAnchor };
        }
    }

    private PokemonCenterHealPhase Phase => _cancelled ? PokemonCenterHealPhase.Cancelled
        : _complete ? PokemonCenterHealPhase.Complete
        : (PokemonCenterHealPhase)_state;

    public void Advance(long sourceTick, bool healFanfareInactive)
    {
        if (sourceTick < 0) throw new ArgumentOutOfRangeException(nameof(sourceTick));
        if (_lastTick == sourceTick) return;
        if (_lastTick is {} previous && sourceTick != previous + 1)
            throw new InvalidOperationException("Healing must receive consecutive source ticks; duplicate renders do not advance it.");
        _lastTick = sourceTick;
        if (!Active) return;
        _elapsed++;

        // Task_PokecenterHeal runs before AnimateSprites. Its tests intentionally
        // observe the controller state from the preceding source update.
        if (_taskState == 0) _taskState = 1;
        else if (_taskState == 1 && _state > 1) { _taskState = 2; _monitorStart = _elapsed; }
        else if (_taskState == 2 && _state > 4) _taskState = 3;
        else if (_taskState == 3 && _state > 6) { _complete = true; return; }

        switch (_state)
        {
            case 0:
                if (_timer == 0 || --_timer == 0)
                {
                    _timer = 25;
                    int index = _balls.Count;
                    var offset = BallOffsets[index];
                    _balls.Add(new(index,93+offset.X,36+offset.Y,_elapsed));
                    Emit(sourceTick,"SE_BALL",false);
                    _remaining--;
                }
                if (_remaining == 0) { _timer = 32; _state = 1; }
                break;
            case 1:
                if (--_timer == 0)
                {
                    _state = 2; _timer = 8; _counter = _rounds = 0;
                    Emit(sourceTick,"MUS_HEAL",true);
                }
                break;
            case 2:
                if (--_timer == 0)
                {
                    _timer = 8; _counter = (_counter + 1) & 3;
                    if (_counter == 0) _rounds++;
                }
                _paletteMode = 1; _paletteCounter = _counter;
                if (_rounds > 2) { _state = 3; _timer = 8; _counter = 0; }
                break;
            case 3:
                if (--_timer == 0)
                {
                    _timer = 8; _counter = (_counter + 1) & 3;
                    if (_counter == 3) { _state = 4; _timer = 30; }
                }
                _paletteMode = 2; _paletteCounter = _counter;
                break;
            case 4:
                if (--_timer == 0) _state = 5;
                break;
            case 5: _state = 6; break;
            case 6:
                if (healFanfareInactive) _state = 7;
                break;
            case 7: break;
        }
    }

    private void Emit(long tick, string identity, bool fanfare)
        => _cues.Add(new(_cues.Count+1,ExecutionId,tick,_elapsed,identity,fanfare));

    public void Cancel(string executionId)
    {
        if (executionId != ExecutionId) throw new InvalidOperationException("Another event owns this healing effect.");
        if (!_complete) _cancelled = true;
    }

    // Only the five source palette entries change. mode1 is the staggered
    // wave; mode2 brightens them together. RGB5 red/green use these coefficients; blue stays unchanged.
    public static int BallPaletteIntensity(int paletteIndex, int mode, int counter)
    {
        if (paletteIndex is <0 or >15 || mode is <0 or >2 || counter is <0 or >3)
            throw new ArgumentOutOfRangeException(nameof(paletteIndex));
        if (mode == 0 || paletteIndex is not(2 or 3 or 5 or 6 or 8)) return 0;
        int phase = mode == 2 ? counter : paletteIndex switch
        { 8 => (counter+3)&3, 6 => (counter+2)&3, 2 => (counter+1)&3, _ => counter };
        return Brightness[phase];
    }

    /// <summary>Source picture-table frame; frame9 aliases raw nurse picture3.</summary>
    public static int NurseBowSourceFrame(int elapsedTick)
    {
        if (elapsedTick < 0) throw new ArgumentOutOfRangeException(nameof(elapsedTick));
        return elapsedTick is >=8 and <40 ? 9 : 0;
    }
}

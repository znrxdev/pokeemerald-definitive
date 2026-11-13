using Emerald.Application;
using Godot;

public partial class OriginalCampaignSound005
{
    private string? _shinyBus002;
    private AudioEffectPanner? _shinyPanner002;
    private long _shinySoundEvent002 = -1;
    internal Action<object>? ShinyCueObserved002 { get; set; }

    private void PlayShiny002(BattleVisualEvent003 clip, int tick, bool mono)
    {
        if (_shinySoundEvent002 == clip.Id) return;
        _shinySoundEvent002 = clip.Id;
        if (_shinyBus002 is null)
        {
            _shinyBus002 = "OriginalShiny002_" + GetInstanceId();
            AudioServer.AddBus();
            int index = AudioServer.BusCount - 1;
            AudioServer.SetBusName(index, _shinyBus002);
            AudioServer.SetBusSend(index, _cueBus!);
            _shinyPanner002 = new();
            AudioServer.AddBusEffect(index, _shinyPanner002);
        }
        int sourcePan = clip.Actor == 0 ? -64 : 63;
        _shinyPanner002!.Pan = mono ? 0 : sourcePan / 64f;
        // PlaySE12WithPanning affects both SE players; the shared SE1 still
        // owns this cue and the next source song restores its ordinary bus.
        _se2.Bus = _shinyBus002;
        Play(SourceShinyPresentation002.Sound, _shinyBus002);
        ShinyCueObserved002?.Invoke(new
        {
            clip.Id, clip.Actor, Tick = tick, SourcePan = sourcePan, Mono = mono,
            HostPan = _shinyPanner002.Pan, Identity = SourceShinyPresentation002.Sound, Playing = _se1.Playing
        });
    }

    private void RetireShinyBus002()
    {
        if (_shinyBus002 is null) return;
        int index = AudioServer.GetBusIndex(_shinyBus002);
        if (index >= 0) AudioServer.RemoveBus(index);
        _shinyPanner002?.Dispose();
        _shinyPanner002 = null;
        _shinyBus002 = null;
    }
}

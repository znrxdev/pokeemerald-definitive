using Emerald.Application;
using Godot;

public partial class OriginalCampaignSound
{
    private string? _pannedBattleBus;
    private AudioEffectPanner? _battleCuePanner;
    private long _shinySoundEvent = -1;
    internal Action<object>? ShinyCueObserved { get; set; }

    private void PlayShiny(BattleVisualEvent clip, int tick, bool mono)
    {
        if (_shinySoundEvent == clip.Id) return;
        _shinySoundEvent = clip.Id;
        var (sourcePan, hostPan) = PlayPannedBattleCue(SourceShinyPresentation.Sound,clip.Actor,mono);
        ShinyCueObserved?.Invoke(new
        {
            clip.Id, clip.Actor, Tick = tick, SourcePan = sourcePan, Mono = mono,
            HostPan = hostPan, Identity = SourceShinyPresentation.Sound, Playing = _se1.Playing
        });
    }

    private (int SourcePan, float HostPan) PlayPannedBattleCue(string identity, int actor, bool mono, int? sourcePanOverride = null)
    {
        if (_pannedBattleBus is null)
        {
            _pannedBattleBus = "OriginalBattlePan002_" + GetInstanceId();
            AudioServer.AddBus();
            int index = AudioServer.BusCount - 1;
            AudioServer.SetBusName(index, _pannedBattleBus);
            AudioServer.SetBusSend(index, _cueBus!);
            _battleCuePanner = new();
            AudioServer.AddBusEffect(index, _battleCuePanner);
        }
        int sourcePan = sourcePanOverride ?? (actor == 0 ? -64 : 63);
        _battleCuePanner!.Pan = mono ? 0 : sourcePan / 64f;
        // PlaySE12WithPanning affects both SE players; the shared SE1 still
        // owns this cue and the next source song restores its ordinary bus.
        _se2.Bus = _pannedBattleBus;
        Play(identity, _pannedBattleBus);
        return (sourcePan, _battleCuePanner.Pan);
    }

    private void RetirePannedBattleBus()
    {
        if (_pannedBattleBus is null) return;
        int index = AudioServer.GetBusIndex(_pannedBattleBus);
        if (index >= 0) AudioServer.RemoveBus(index);
        _battleCuePanner?.Dispose();
        _battleCuePanner = null;
        _pannedBattleBus = null;
    }
}

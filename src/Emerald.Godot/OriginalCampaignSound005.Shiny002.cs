using Emerald.Application;
using Godot;

public partial class OriginalCampaignSound005
{
    private string? _pannedBattleBus002;
    private AudioEffectPanner? _battleCuePanner002;
    private long _shinySoundEvent002 = -1;
    internal Action<object>? ShinyCueObserved002 { get; set; }

    private void PlayShiny002(BattleVisualEvent003 clip, int tick, bool mono)
    {
        if (_shinySoundEvent002 == clip.Id) return;
        _shinySoundEvent002 = clip.Id;
        var (sourcePan, hostPan) = PlayPannedBattleCue002(SourceShinyPresentation002.Sound,clip.Actor,mono);
        ShinyCueObserved002?.Invoke(new
        {
            clip.Id, clip.Actor, Tick = tick, SourcePan = sourcePan, Mono = mono,
            HostPan = hostPan, Identity = SourceShinyPresentation002.Sound, Playing = _se1.Playing
        });
    }

    private (int SourcePan, float HostPan) PlayPannedBattleCue002(string identity, int actor, bool mono, int? sourcePanOverride = null)
    {
        if (_pannedBattleBus002 is null)
        {
            _pannedBattleBus002 = "OriginalBattlePan002_" + GetInstanceId();
            AudioServer.AddBus();
            int index = AudioServer.BusCount - 1;
            AudioServer.SetBusName(index, _pannedBattleBus002);
            AudioServer.SetBusSend(index, _cueBus!);
            _battleCuePanner002 = new();
            AudioServer.AddBusEffect(index, _battleCuePanner002);
        }
        int sourcePan = sourcePanOverride ?? (actor == 0 ? -64 : 63);
        _battleCuePanner002!.Pan = mono ? 0 : sourcePan / 64f;
        // PlaySE12WithPanning affects both SE players; the shared SE1 still
        // owns this cue and the next source song restores its ordinary bus.
        _se2.Bus = _pannedBattleBus002;
        Play(identity, _pannedBattleBus002);
        return (sourcePan, _battleCuePanner002.Pan);
    }

    private void RetirePannedBattleBus002()
    {
        if (_pannedBattleBus002 is null) return;
        int index = AudioServer.GetBusIndex(_pannedBattleBus002);
        if (index >= 0) AudioServer.RemoveBus(index);
        _battleCuePanner002?.Dispose();
        _battleCuePanner002 = null;
        _pannedBattleBus002 = null;
    }
}

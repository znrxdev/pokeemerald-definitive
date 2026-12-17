using Emerald.Application;
using Godot;

public partial class OriginalCampaignSound
{
    private string? _summarySoundOwner;
    private readonly int[] _summarySoundTicks = [-1,-1];
    private readonly bool[] _summaryEntered = [false,false];
    internal Action<object>? SummaryCueObserved { get; set; }
    private readonly Dictionary<ulong,(string Bus,AudioEffectPanner Pan)> _summaryChannelPan=[];

    private float PlaySummaryBall(string identity,int sourcePan,bool mono)
    {
        var voice=_cues[identity].Player;
        ulong id=voice.GetInstanceId();
        if(!_summaryChannelPan.TryGetValue(id,out var route))
        {
            string bus="OriginalSummaryPan002_"+id;
            AudioServer.AddBus();
            int index=AudioServer.BusCount-1;
            AudioServer.SetBusName(index,bus);
            AudioServer.SetBusSend(index,_cueBus!);
            var pan=new AudioEffectPanner();
            AudioServer.AddBusEffect(index,pan);
            _summaryChannelPan.Add(id,route=(bus,pan));
        }
        route.Pan.Pan=mono?0:sourcePan/64f;
        Play(identity,route.Bus);
        return route.Pan.Pan;
    }

    private float SummaryPan(AudioStreamPlayer voice) =>
        _summaryChannelPan.TryGetValue(voice.GetInstanceId(),out var route)&&voice.Bus==route.Bus?route.Pan.Pan:0;

    private void RetireSummaryChannels()
    {
        foreach(var route in _summaryChannelPan.Values)
        {
            int index=AudioServer.GetBusIndex(route.Bus);
            if(index>=0)AudioServer.RemoveBus(index);
            route.Pan.Dispose();
        }
        _summaryChannelPan.Clear();
    }

    internal void ObservePartySummaryAudio(BattleVisualSample sample, bool mono)
    {
        if (_summarySoundOwner != sample.Snapshot?.ExecutionId)
        {
            _summarySoundOwner = sample.Snapshot?.ExecutionId;
            Array.Fill(_summarySoundTicks,-1);
            Array.Fill(_summaryEntered,false);
        }
        if (sample.PartySummary is not { } views) return;
        foreach (var view in views)
        {
            int side = view.Player ? 0 : 1;
            if (!_summaryEntered[side] && view.Tick >= (view.Player ? 0 : 2))
            {
                _summaryEntered[side] = true;
                // PlaySE12WithPanning resets both source SE players to center.
                foreach(var route in _summaryChannelPan.Values)route.Pan.Pan=0;
                if(_battleCuePanner is not null)_battleCuePanner.Pan=0;
                Play("SE_BALL_TRAY_ENTER");
                SummaryCueObserved?.Invoke(new { Player=view.Player,Tick=view.Player?0:2,
                    Identity="SE_BALL_TRAY_ENTER",SourcePan=0,Playing=_se1.Playing,Mono=mono });
            }
            if (view.ExitTick is not null) continue;
            int last = Math.Min(view.Tick,90);
            for (int tick=_summarySoundTicks[side]+1;tick<=last;tick++)
                foreach (var ball in SourcePartySummary.At(view with { Tick=tick }).Balls)
                    if (ball.Sound is { } sound)
                    {
                        int sourcePan=view.Player?-64:63;
                        float hostPan=PlaySummaryBall(sound,sourcePan,mono);
                        SummaryCueObserved?.Invoke(new { Player=view.Player,Tick=tick,Identity=sound,SourcePan=sourcePan,
                            HostPan=hostPan,Playing=_cues[sound].Player.Playing,Mono=mono,
                            Voice=sound=="SE_BALL_TRAY_EXIT"?"SE2":"SE1",
                            SE1Pan=SummaryPan(_se1),SE2Pan=SummaryPan(_se2) });
                    }
            _summarySoundTicks[side]=last;
        }
    }
}

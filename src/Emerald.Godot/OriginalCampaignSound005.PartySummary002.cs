using Emerald.Application;
using Godot;

public partial class OriginalCampaignSound005
{
    private string? _summarySoundOwner002;
    private readonly int[] _summarySoundTicks002 = [-1,-1];
    private readonly bool[] _summaryEntered002 = [false,false];
    internal Action<object>? SummaryCueObserved002 { get; set; }
    private readonly Dictionary<ulong,(string Bus,AudioEffectPanner Pan)> _summaryChannelPan002=[];

    private float PlaySummaryBall002(string identity,int sourcePan,bool mono)
    {
        var voice=_cues[identity].Player;
        ulong id=voice.GetInstanceId();
        if(!_summaryChannelPan002.TryGetValue(id,out var route))
        {
            string bus="OriginalSummaryPan002_"+id;
            AudioServer.AddBus();
            int index=AudioServer.BusCount-1;
            AudioServer.SetBusName(index,bus);
            AudioServer.SetBusSend(index,_cueBus!);
            var pan=new AudioEffectPanner();
            AudioServer.AddBusEffect(index,pan);
            _summaryChannelPan002.Add(id,route=(bus,pan));
        }
        route.Pan.Pan=mono?0:sourcePan/64f;
        Play(identity,route.Bus);
        return route.Pan.Pan;
    }

    private float SummaryPan002(AudioStreamPlayer voice) =>
        _summaryChannelPan002.TryGetValue(voice.GetInstanceId(),out var route)&&voice.Bus==route.Bus?route.Pan.Pan:0;

    private void RetireSummaryChannels002()
    {
        foreach(var route in _summaryChannelPan002.Values)
        {
            int index=AudioServer.GetBusIndex(route.Bus);
            if(index>=0)AudioServer.RemoveBus(index);
            route.Pan.Dispose();
        }
        _summaryChannelPan002.Clear();
    }

    internal void ObservePartySummaryAudio002(BattleVisualSample003 sample, bool mono)
    {
        if (_summarySoundOwner002 != sample.Snapshot?.ExecutionId)
        {
            _summarySoundOwner002 = sample.Snapshot?.ExecutionId;
            Array.Fill(_summarySoundTicks002,-1);
            Array.Fill(_summaryEntered002,false);
        }
        if (sample.PartySummary002 is not { } views) return;
        foreach (var view in views)
        {
            int side = view.Player ? 0 : 1;
            if (!_summaryEntered002[side] && view.Tick >= (view.Player ? 0 : 2))
            {
                _summaryEntered002[side] = true;
                // PlaySE12WithPanning resets both source SE players to center.
                foreach(var route in _summaryChannelPan002.Values)route.Pan.Pan=0;
                if(_battleCuePanner002 is not null)_battleCuePanner002.Pan=0;
                Play("SE_BALL_TRAY_ENTER");
                SummaryCueObserved002?.Invoke(new { Player=view.Player,Tick=view.Player?0:2,
                    Identity="SE_BALL_TRAY_ENTER",SourcePan=0,Playing=_se1.Playing,Mono=mono });
            }
            if (view.ExitTick is not null) continue;
            int last = Math.Min(view.Tick,90);
            for (int tick=_summarySoundTicks002[side]+1;tick<=last;tick++)
                foreach (var ball in SourcePartySummary002.At(view with { Tick=tick }).Balls)
                    if (ball.Sound is { } sound)
                    {
                        int sourcePan=view.Player?-64:63;
                        float hostPan=PlaySummaryBall002(sound,sourcePan,mono);
                        SummaryCueObserved002?.Invoke(new { Player=view.Player,Tick=tick,Identity=sound,SourcePan=sourcePan,
                            HostPan=hostPan,Playing=_cues[sound].Player.Playing,Mono=mono,
                            Voice=sound=="SE_BALL_TRAY_EXIT"?"SE2":"SE1",
                            SE1Pan=SummaryPan002(_se1),SE2Pan=SummaryPan002(_se2) });
                    }
            _summarySoundTicks002[side]=last;
        }
    }
}

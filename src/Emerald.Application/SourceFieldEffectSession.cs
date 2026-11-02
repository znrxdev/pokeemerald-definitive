using Emerald.World;
namespace Emerald.Application;
public sealed record SourceEmotePose(string ExecutionId,string Map,string ObjectId,long StartTick,int Age,int OffsetY);
internal sealed class SourceFieldEffectSession
{
    private readonly List<SourceEmotePose> _poses=[];
    private int _signals;
    public IReadOnlyList<SourceEmotePose> Poses=>_poses.AsReadOnly();
    public void Tick(long tick,string map,NativeObjectRegistry objects,IReadOnlyList<ScheduledMovementSignal> signals)
    {
        foreach(var signal in signals.Skip(_signals).Where(s=>s.Kind=="StepStarted"&&s.Command=="emote_exclamation_mark"))_poses.Add(new(signal.ExecutionId,signal.Position.Map,signal.ObjectId,tick,0,0));
        _signals=signals.Count;
        for(int i=_poses.Count-1;i>=0;i--)
        {
            var p=_poses[i];int age=checked((int)(tick-p.StartTick));
            if(p.Map!=map||p.ObjectId!="PLAYER"&&objects.Find(p.ObjectId) is null||age>=SourceSceneRules066.ExclamationTicks){_poses.RemoveAt(i);continue;}
            int offset=0,velocity=SourceSceneRules066.InitialVelocity;
            for(int n=0;n<=age;n++){offset+=velocity;velocity=offset==0?0:velocity+1;}
            _poses[i]=p with{Age=age,OffsetY=offset};
        }
    }
    public void Cancel(string execution)=>_poses.RemoveAll(p=>p.ExecutionId==execution);
}

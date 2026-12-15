using Emerald.World;

namespace Emerald.Application;

/// <summary>Presentation time at logical ticks. A continuous held walk spans
/// cell boundaries; rendering the same tick cannot advance the source frames.</summary>
public sealed class SourceActorAnimationClock
{
    private long _lastTick=-1;
    private Facing _facing;
    private int _elapsed;
    private bool _active;
    private bool _running;

    public int Sample(long tick,Facing facing,bool walking,bool continuingStep=false,bool running=false)
    {
        if(tick<0)throw new ArgumentOutOfRangeException(nameof(tick));
        if(tick<_lastTick){_active=false;_elapsed=0;}
        if(!walking&&!continuingStep){_active=false;_elapsed=0;}
        else if(!_active||facing!=_facing||running!=_running){_active=true;_elapsed=0;}
        else _elapsed=checked(_elapsed+(int)(tick-_lastTick));
        _lastTick=tick;_facing=facing;_running=running;
        return _elapsed;
    }
}

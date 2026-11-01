using Emerald.Application;
using Emerald.World;

internal sealed class ReplayDriver(TraversalSession session)
{
    public TraversalSession Session { get; }=session;
    public List<EventReplayInput> Inputs { get; }=[];
    public List<object> Frames { get; }=[];
    private void Tick(Facing? held)
    {
        Session.Tick(held);
        Frames.Add(new{world=Session.Snapshot,warp=Session.WarpSnapshot,events=Session.Events!.Snapshot,actors=Session.Actors});
    }
    public void Wait(int ticks) { for(int i=0;i<ticks;i++)Tick(null); }
    public void Step(Facing facing)
    {
        Inputs.Add(new((int)Session.Snapshot.Tick+1,facing.ToString(),true));
        int ticks=Session.Snapshot.Facing==facing?16:20;
        for(int i=0;i<ticks;i++)Tick(facing);
        Inputs.Add(new((int)Session.Snapshot.Tick+1,facing.ToString(),false));Tick(null);
        if(Session.WarpSnapshot.InputLocked)Wait(14);
    }
    public void Activate()
    {
        Inputs.Add(new((int)Session.Snapshot.Tick+1,"Z",true));EventProductCommands.Activate(Session);Tick(null);
        Inputs.Add(new((int)Session.Snapshot.Tick+1,"Z",false));Tick(null);
    }
    public void Navigate(int x,int y)
    {
        var s=Session.Snapshot;var map=Session.Catalogue.Find(s.Map)!;
        var start=(X:s.X,Y:s.Y);var target=(X:x,Y:y);
        var queue=new Queue<(int X,int Y)>();queue.Enqueue(start);
        var previous=new Dictionary<(int X,int Y),((int X,int Y) From,Facing Direction)>();
        previous[start]=(start,Facing.Down);
        while(queue.TryDequeue(out var position) && position!=target)
        {
            foreach(Facing direction in Enum.GetValues<Facing>())
            {
                var next=(X:position.X+(direction==Facing.Left?-1:direction==Facing.Right?1:0),Y:position.Y+(direction==Facing.Up?-1:direction==Facing.Down?1:0));
                if(previous.ContainsKey(next) || map.Cell(next.X,next.Y) is not {} cell || cell.Collision!=0)continue;
                if(!TerrainRules.SupportedWalkBehavior(cell.Behavior) && cell.Behavior is not (0x61 or >=0x62 and <=0x65))continue;
                if(map.Warps.Any(w=>w.X==next.X&&w.Y==next.Y)&&next!=target)continue;
                if(Session.Occupants.Any(o=>o.Visible&&o.Map==map.Id&&o.X==next.X&&o.Y==next.Y))continue;
                previous[next]=(position,direction);queue.Enqueue(next);
            }
        }
        if(!previous.ContainsKey(target))throw new InvalidOperationException($"No independent raw-cell path {map.Name} {start}→{target}");
        var steps=new List<Facing>();var cursor=target;
        while(cursor!=start){var last=previous[cursor];steps.Add(last.Direction);cursor=last.From;}
        steps.Reverse();foreach(var direction in steps)Step(direction);
        if(Session.Snapshot.Map!=s.Map||Session.Snapshot.X!=x||Session.Snapshot.Y!=y)throw new InvalidOperationException($"Path divergence to {x},{y}: {Session.Snapshot}");
    }
}

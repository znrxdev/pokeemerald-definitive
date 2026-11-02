namespace Emerald.World;

public sealed partial class NativeMovementScheduler
{
    public SourceDoorService? Doors {get;set;}
    private bool AtOpenDoor(MapPosition p)=>Doors?.AllowsPassage(p)==true;
    private bool HeldWarpCell(MapPosition p)=>Doors is not null&&_world.EffectiveCell(p.Map,p.X,p.Y) is{Collision:0,Behavior:>=0x60 and <=0x65} c&&WorldWarpResolver.Find(_world.Maps.Find(p.Map)!,p.X,p.Y,c.Elevation)>=0;
    private bool Vacating(string objectId,MapPosition position)
        =>Doors is not null&&_active.Values.Any(r=>r.ObjectId==objectId&&_programs.TryGetValue(r.Token,out var s)&&s.Map==position.Map&&s.Program.Instructions[s.Index].Kind==SourceMovementKind.Directional);
    private bool DestinationVacating(MapPosition position,string except)
        =>_registry?.ActiveObjects.Any(a=>a.Definition.LocalId!=except&&a.X==position.X&&a.Y==position.Y&&Vacating(a.Definition.LocalId,position))==true||except!="PLAYER"&&_world.Position==position&&Vacating("PLAYER",position);
    private bool BecomingInvisible(string objectId)=>_active.Values.Any(r=>r.ObjectId==objectId&&_programs.TryGetValue(r.Token,out var s)&&s.Program.Instructions[s.Index].Command=="set_invisible");
    private sealed class ProgramState(TimedMovementProgram program,string map)
    {
        public TimedMovementProgram Program { get; }=program;
        public string Map { get; }=map;
        public int Index,Elapsed;
        public MapPosition From,To;
    }
    private readonly Dictionary<(string Execution,string Map,string Object),bool> _visibilityBefore=[];
    private readonly Dictionary<string,string> _invalidated=new(StringComparer.Ordinal);
    private readonly Dictionary<string,ProgramState> _programs=new(StringComparer.Ordinal);
    private readonly Dictionary<string,TimedMovementPose> _poses=new(StringComparer.Ordinal);
    private readonly Dictionary<string,(string Execution,Facing Facing)> _facingLocks=new(StringComparer.Ordinal);
    private readonly List<ScheduledMovementSignal> _signals=[];
    private long _clockTick,_lastAdvanceTick=-1;
    public IReadOnlyList<TimedMovementPose> Poses=>_poses.Values.OrderBy(p=>p.ObjectId,StringComparer.Ordinal).ToArray();
    public IReadOnlyList<ScheduledMovementSignal> Signals=>_signals.AsReadOnly();
    public bool HasActive(string executionId)=>_active.Values.Any(r=>r.ExecutionId==executionId)||_invalidated.Keys.Any(t=>t.StartsWith(executionId+"|",StringComparison.Ordinal));
    public void ObserveTick(long tick)
    {
        if(tick<_clockTick)throw new InvalidOperationException("Movement clock cannot rewind.");
        _clockTick=tick;
    }
    public NativeMovementRequest ApplyProgram(string executionId,string objectId,TimedMovementProgram program)
    {
        _=TimedMovementProgramCodec.Read(System.Text.Json.JsonSerializer.Serialize(program));
        var request=ApplyCore(executionId,objectId,Facing.Down,program.Instructions.Length,false);
        _programs.Add(request.Token,new(program,_world.CurrentMap));
        AddSignal(request,"ProgramRegistered",program.Label,PositionFor(objectId));
        return request;
    }
    private MapPosition PositionFor(string objectId)
    {
        if(objectId=="PLAYER")return _world.Position;
        if(_registry?.CurrentMap!=_world.CurrentMap || _registry.Find(objectId) is not {} actor)throw new InvalidOperationException("Movement actor missing: "+objectId);
        return actor.Position;
    }
    private Facing FacingFor(string objectId)=>objectId=="PLAYER"?_world.Facing:_registry!.Find(objectId)!.Facing;
    private void AddSignal(NativeMovementRequest request,string kind,string command,MapPosition position)
        =>_signals.Add(new(_clockTick,request.ExecutionId,request.Token,request.ObjectId,kind,command,position));
    public void AdvanceClock(string executionId,long tick)
    {
        if(_active.Values.Any(r=>r.ExecutionId!=executionId))throw new InvalidOperationException("Another execution owns movement.");
        if(_invalidated.FirstOrDefault(p=>p.Key.StartsWith(executionId+"|",StringComparison.Ordinal)) is {Key:not null} invalid)
            throw new InvalidOperationException(invalid.Value);
        ObserveTick(tick);
        // Ni una segunda espera ni otro render pueden avanzar de nuevo este tick.
        if(tick==_lastAdvanceTick)return;
        _lastAdvanceTick=tick;_poses.Clear();
        foreach(string token in _active.Values.Where(r=>r.ExecutionId==executionId).Select(r=>r.Token).ToArray())
        {
            if(!_active.TryGetValue(token,out var request))continue;
            if(_programs.TryGetValue(token,out var state))AdvanceProgram(request,state);
            else Tick(executionId,token);
        }
    }
    private void ValidateStep(string objectId,MapPosition from,MapPosition to,Facing direction)
    {
        var map=_world.Maps.Find(from.Map)!;
        if(to.Map!=from.Map || _world.EffectiveCell(to.Map,to.X,to.Y) is not {} target)throw new InvalidOperationException("Scripted cross-map movement unsupported.");
        bool door=AtOpenDoor(to),fromDoor=AtOpenDoor(from);
        if(map.Warps.Any(w=>w.X==to.X&&w.Y==to.Y)&&!door&&!HeldWarpCell(to))throw new NotSupportedException("Scripted warp entry requires Application ownership.");
        var source=map.Cell(from.X,from.Y)!;
        if(WorldWarpResolver.IsSupported(source.Behavior)&&WorldWarpResolver.Find(map,from.X,from.Y,source.Elevation)>=0)source=source with{Behavior=0};
        if(door||HeldWarpCell(to))target=target with{Collision=0,Behavior=0};
        if(fromDoor)source=source with{Collision=0,Behavior=0};
        var reason=TerrainRules.Check(source,target,direction,objectId=="PLAYER"?_world.Elevation:source.Elevation);
        if(reason!=WorldMovementBlockReason.None)throw new InvalidOperationException("Scripted terrain blocked: "+reason);
        if(_registry?.ActiveObjects.Any(a=>a.Definition.LocalId!=objectId&&a.X==to.X&&a.Y==to.Y&&!(door&&(a.IsInvisible||BecomingInvisible(a.Definition.LocalId)))&&!Vacating(a.Definition.LocalId,to))==true || objectId!="PLAYER"&&_world.Position==to&&!Vacating("PLAYER",to))
            throw new InvalidOperationException("Scripted destination occupied.");
    }
    private void AdvanceProgram(NativeMovementRequest request,ProgramState state)
    {
        if(_world.CurrentMap!=state.Map)throw new InvalidOperationException("Movement map context invalidated.");
        var current=PositionFor(request.ObjectId);
        var instruction=state.Program.Instructions[state.Index];
        if(state.Elapsed==0)
        {
            state.From=state.To=current;
            if(instruction.Kind is SourceMovementKind.Directional or SourceMovementKind.Jump or SourceMovementKind.JumpFar)
            {
                var direction=instruction.Direction!.Value;
                int distance=instruction.Kind==SourceMovementKind.JumpFar?2:1;
                int x=current.X+(direction==Facing.Left?-distance:direction==Facing.Right?distance:0),y=current.Y+(direction==Facing.Up?-distance:direction==Facing.Down?distance:0);
                if(x<0||y<0||x>ushort.MaxValue||y>ushort.MaxValue)throw new InvalidOperationException("Scripted map boundary.");
                state.To=new(current.Map,(ushort)x,(ushort)y);ValidateStep(request.ObjectId,current,state.To,direction);
            }
            if(instruction.Kind==SourceMovementKind.Visibility)
            {
                var key=(request.ExecutionId,_world.CurrentMap,request.ObjectId);
                bool previous=request.ObjectId=="PLAYER"?_world.IsPlayerHidden:_registry!.Find(request.ObjectId)!.IsInvisible;
                _visibilityBefore.TryAdd(key,previous);
                SetInvisible(request.ObjectId,instruction.Command=="set_invisible");
            }
            if(instruction.Direction is {} facing && !_facingLocks.ContainsKey(request.ObjectId))Face(request.ExecutionId,request.ObjectId,facing);
            if(instruction.Kind==SourceMovementKind.OriginalDirection)
                Face(request.ExecutionId,request.ObjectId,request.ObjectId=="PLAYER"?_world.Facing:_registry!.Find(request.ObjectId)!.Definition.Facing);
            if(instruction.Kind==SourceMovementKind.FacePlayer)
            {
                if(request.ObjectId=="PLAYER")throw new NotSupportedException("Player cannot face itself.");
                int dx=_world.Position.X-current.X,dy=_world.Position.Y-current.Y;
                Face(request.ExecutionId,request.ObjectId,Math.Abs(dx)>=Math.Abs(dy)?dx<0?Facing.Left:Facing.Right:dy<0?Facing.Up:Facing.Down);
            }
            if(instruction.Kind==SourceMovementKind.FacingLock)
            {
                if(instruction.Command=="lock_facing_direction")_facingLocks[request.ObjectId]=(request.ExecutionId,FacingFor(request.ObjectId));
                else _facingLocks.Remove(request.ObjectId);
            }
            AddSignal(request,"StepStarted",instruction.Command,current);
        }
        if(current!=state.From)throw new InvalidOperationException("Actor moved outside its owned action.");
        state.Elapsed++;
        if(state.Elapsed==instruction.DurationTicks)
        {
            if(instruction.Kind is SourceMovementKind.Directional or SourceMovementKind.Jump or SourceMovementKind.JumpFar)
            {
                ValidateStep(request.ObjectId,current,state.To,instruction.Direction!.Value);
                var result=instruction.Kind==SourceMovementKind.JumpFar||AtOpenDoor(state.From)||AtOpenDoor(state.To)||HeldWarpCell(state.To)||DestinationVacating(state.To,request.ObjectId)?CommitDoorStep(request.ObjectId,state.To):request.ObjectId=="PLAYER"?_world.Move(instruction.Direction.Value):MoveRegisteredObject(request.ObjectId,instruction.Direction.Value);
                if(result!=WorldMovementResult.Moved)throw new InvalidOperationException("Scripted step failed; warp not committed.");
                if(_facingLocks.TryGetValue(request.ObjectId,out var locked))Face(request.ExecutionId,request.ObjectId,locked.Facing);
            }
            AddSignal(request,"StepCompleted",instruction.Command,PositionFor(request.ObjectId));
        }
        _poses[request.ObjectId]=new(request.ExecutionId,request.Token,request.ObjectId,state.From,state.To,FacingFor(request.ObjectId),instruction.Command,state.Elapsed,instruction.DurationTicks,instruction.Kind==SourceMovementKind.Jump?SourceMovementRules.NormalJumpOffsetY(state.Elapsed):instruction.Kind==SourceMovementKind.JumpFar?SourceMovementRules.FarJumpOffsetY(state.Elapsed):0);
        if(state.Elapsed<instruction.DurationTicks)return;
        state.Index++;state.Elapsed=0;
        if(state.Index==state.Program.Instructions.Length)
        {
            _active.Remove(request.Token);_programs.Remove(request.Token);_completed.Add(request.Token);
            AddSignal(request,"ProgramCompleted",state.Program.Label,PositionFor(request.ObjectId));
        }
        else _active[request.Token]=request with{CompletedSteps=state.Index};
    }
    private void SetInvisible(string objectId,bool invisible)
    {
        if(objectId=="PLAYER")_world.SetPlayerHidden(invisible);
        else if(_registry?.Find(objectId) is {} actor)actor.SetInvisible(invisible);
        else throw new InvalidOperationException("Visibility actor missing: "+objectId);
    }
    private WorldMovementResult CommitDoorStep(string objectId,MapPosition to)
    {
        // ValidateStep already checked terrain/occupants twice. Never auto-warp a held source action.
        if(objectId=="PLAYER")_world.SetPosition(to.Map,to.X,to.Y);
        else{var actor=_registry!.Find(objectId)!;actor.SetPosition(to.X,to.Y);_world.SetDynamicObjectPosition($"{to.Map}:{objectId}",to.Map,to.X,to.Y);}
        return WorldMovementResult.Moved;
    }
    public void CancelExecution(string executionId)=>EndExecution(executionId,true);
    public void FinishExecution(string executionId)=>EndExecution(executionId,false);
    private void EndExecution(string executionId,bool restoreVisibility)
    {
        foreach(var pair in _visibilityBefore.Where(p=>p.Key.Execution==executionId).ToArray())
        {
            if(restoreVisibility&&pair.Key.Map==_world.CurrentMap&&(pair.Key.Object=="PLAYER"||_registry?.Find(pair.Key.Object) is not null))SetInvisible(pair.Key.Object,pair.Value);
            _visibilityBefore.Remove(pair.Key);
        }
        foreach(var request in _active.Values.Where(r=>r.ExecutionId==executionId).ToArray())
        {
            AddSignal(request,"RequestCancelled","cleanup",_world.Position);
            _active.Remove(request.Token);_programs.Remove(request.Token);
        }
        foreach(string key in _poses.Where(p=>p.Value.ExecutionId==executionId).Select(p=>p.Key).ToArray())_poses.Remove(key);
        foreach(string key in _facingLocks.Where(p=>p.Value.Execution==executionId).Select(p=>p.Key).ToArray())_facingLocks.Remove(key);
        foreach(string token in _invalidated.Keys.Where(t=>t.StartsWith(executionId+"|",StringComparison.Ordinal)).ToArray())_invalidated.Remove(token);
        _completed.RemoveWhere(t=>t.StartsWith(executionId+"|",StringComparison.Ordinal));
    }
}

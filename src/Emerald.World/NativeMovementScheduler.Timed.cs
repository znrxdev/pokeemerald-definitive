namespace Emerald.World;

public sealed partial class NativeMovementScheduler
{
    public SourceDoorService? Doors {get;set;}
    public IEventWarpService? ConnectedMapOwner002 {get;set;}
    public Func<bool>? SourceExitInputLocked002 {get;set;}
    private bool AtOpenDoor(MapFramePoint p)=>p.FitsPersistentCoordinates&&Doors?.AllowsPassage(p.ToPersistentCoordinates())==true;
    private bool HeldWarpCell(MapFramePoint p)=>Doors is not null&&_world.EffectiveCell(p.Map,p.X,p.Y) is{Collision:0,Behavior:>=0x60 and <=0x65} c&&WorldWarpResolver.Find(_world.Maps.Find(p.Map)!,p.X,p.Y,c.Elevation)>=0;
    private bool Vacating(string objectId, MapFramePoint position)
    {
        if (_departures.TryGetValue(objectId, out var leaving))
            return leaving.From == position && !leaving.KeepsHomeTile;
        return Doors is not null && _active.Values.Any(r => r.ObjectId == objectId &&
            !_authoredStarts.ContainsKey((r.ExecutionId, objectId)) &&
            _programs.TryGetValue(r.Token, out var s) && s.Map == position.Map &&
            s.Program.Instructions[s.Index].Kind == SourceMovementKind.Directional);
    }
    private bool DestinationVacating(MapFramePoint position,string except)
        =>_registry?.ActiveObjects.Any(a=>a.Definition.LocalId!=except&&a.X==position.X&&a.Y==position.Y&&Vacating(a.Definition.LocalId,position))==true||except!="PLAYER"&&_world.Position==position&&Vacating("PLAYER",position);
    private bool BecomingInvisible(string objectId)=>_active.Values.Any(r=>r.ObjectId==objectId&&_programs.TryGetValue(r.Token,out var s)&&s.Program.Instructions[s.Index].Command=="set_invisible");
    private sealed class ProgramState(TimedMovementProgram program,string map)
    {
        public TimedMovementProgram Program { get; }=program;
        public string Map { get; }=map;
        public int DoorStep { get; } = program.EnterDoor
            ? Array.FindLastIndex(program.Instructions, instruction => instruction.Kind == SourceMovementKind.Directional)
            : -1;
        public int Index,Elapsed;
        public MapFramePoint From,To;
    }
    private readonly Dictionary<(string Execution,string Map,string Object),bool> _visibilityBefore=[];
    private readonly Dictionary<(string Execution, string Object), (MapPosition At, Facing Facing)> _authoredStarts = [];
    private readonly Dictionary<string,string> _invalidated=new(StringComparer.Ordinal);
    private readonly Dictionary<string,ProgramState> _programs=new(StringComparer.Ordinal);
    private readonly Dictionary<string,TimedMovementPose> _poses=new(StringComparer.Ordinal);
    private readonly Dictionary<string,(string Execution,Facing Facing)> _facingLocks=new(StringComparer.Ordinal);
    // En una salida nativa, la última casilla del mapa propio queda reservada para el regreso.
    // Solo la escena conoce la proyección temporal, incluso si cabe en un ushort.
    private readonly Dictionary<string,(string Execution,MapFramePoint Point)> _signedNpcFrames002=new(StringComparer.Ordinal);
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
        =>RegisterProgram(executionId,objectId,program,false);
    public NativeMovementRequest ApplyScriptedProgram(string executionId,string objectId,TimedMovementProgram program)
        =>RegisterProgram(executionId,objectId,program,true);
    internal NativeMovementRequest ApplyAuthoredProgram(string executionId, string objectId, TimedMovementProgram program)
    {
        RecordAuthoredStart(executionId, objectId);
        return ApplyProgram(executionId, objectId, program);
    }

    private void RecordAuthoredStart(string execution, string actor)
    {
        var key = (execution, actor);
        if (!_authoredStarts.TryGetValue(key, out var before) || before.At.Map != _world.CurrentMap)
            _authoredStarts[key] = (PositionFor(actor).ToPersistentCoordinates(), FacingFor(actor));
    }
    private NativeMovementRequest RegisterProgram(string executionId,string objectId,TimedMovementProgram program,bool allowScriptedOverlap)
    {
        // También acepta programas construidos en C#. Validarlos no requiere una vuelta por JSON.
        TimedMovementProgramCodec.Validate(program);
        if (program.EnterDoor && (allowScriptedOverlap || program.ConnectedMap is not null ||
            !program.Instructions.Any(step => step.Kind == SourceMovementKind.Directional)))
            throw new InvalidDataException("Door entry requires a local authored walk.");
        if (program.ConnectedMap is { } neighbor &&
            (allowScriptedOverlap || objectId == "PLAYER" || neighbor == _world.CurrentMap ||
             _world.Maps.Find(neighbor) is null ||
             !_world.Maps.Find(_world.CurrentMap)!.Connections.Any(c => c.DestinationMap == neighbor)))
            throw new InvalidOperationException($"{program.SourcePath}: invalid NPC connection to '{neighbor}' for {objectId}.");
        if(_signedNpcFrames002.TryGetValue(objectId,out var signed)&&signed.Execution!=executionId)
            throw new InvalidOperationException("Another source scene owns the signed actor frame.");
        if(allowScriptedOverlap && _active.Values.FirstOrDefault(r=>r.ObjectId==objectId) is {Token:not null} existing)
        {
            if(existing.ExecutionId!=executionId)throw new InvalidOperationException("Another execution owns this actor's source movement.");
            // script_movement.c TryAddNewMovement rejects a second script while
            // this object's prior script is unfinished; ScrCmd_applymovement
            // ignores that return and waitmovement keeps following the actor.
            AddSignal(existing,"ProgramAlreadyActive",program.Label,PositionFor(objectId));
            return existing;
        }
        var request=ApplyCore(executionId,objectId,Facing.Down,program.Instructions.Length,allowScriptedOverlap);
        _programs.Add(request.Token,new(program,PositionFor(objectId).Map));
        AddSignal(request,"ProgramRegistered",program.Label,PositionFor(objectId));
        return request;
    }
    private MapFramePoint PositionFor(string objectId,string? frame=null)
    {
        if(objectId=="PLAYER")
        {
            if(frame is null||frame==_world.CurrentMap)return _world.Position;
            var point=WorldConnectionCoordinates.InFrame(_world.Maps,_world.Position,frame);
            return point;
        }
        if(_registry?.CurrentMap!=_world.CurrentMap || _registry.Find(objectId) is not {} actor)throw new InvalidOperationException("Movement actor missing: "+objectId);
        return _signedNpcFrames002.TryGetValue(objectId,out var source)?source.Point:actor.Position;
    }
    private Facing FacingFor(string objectId)=>objectId=="PLAYER"?_world.Facing:_registry!.Find(objectId)!.Facing;
    private void AddSignal(NativeMovementRequest request,string kind,string command,MapFramePoint position)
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
        PrepareDepartures(executionId);
        foreach(var pair in _signedNpcFrames002.Where(p=>p.Value.Execution==executionId && _registry?.Find(p.Key) is not null))
            _poses[pair.Key]=new(executionId,"signed-source-hold",pair.Key,pair.Value.Point,pair.Value.Point,FacingFor(pair.Key),"delay_1",1,1);
        foreach(string token in _active.Values.Where(r=>r.ExecutionId==executionId).Select(r=>r.Token).ToArray())
        {
            if(!_active.TryGetValue(token,out var request))continue;
            if (!_programs.TryGetValue(token, out var state))
            {
                Tick(executionId, token);
                continue;
            }
            try
            {
                AdvanceProgram(request, state);
            }
            catch (Exception error) when (error is InvalidOperationException or NotSupportedException &&
                state.Program.SourcePath.StartsWith("forge://", StringComparison.Ordinal))
            {
                throw WalkFailure(request, state, error.Message, error);
            }
        }
    }
    internal void PlaceActor(string execution, string actor, ushort x, ushort y, Facing? facing, bool atDoor)
    {
        var map = _world.Maps.Find(_world.CurrentMap)!;
        var at = new MapPosition(map.Id, x, y);
        bool validTerrain = atDoor
            ? Doors?.AllowsPassage(at, execution) == true
            : _world.EffectiveCell(map.Id, x, y) is { Collision: 0 } cell &&
                TerrainRules.SupportsWalking(cell) && !map.Warps.Any(warp => warp.X == x && warp.Y == y);
        if (HasActive(execution) || !validTerrain ||
            actor != "PLAYER" && !_world.IsPlayerHidden && _world.Position == at ||
            _registry?.ActiveObjects.Any(other => other.Definition.LocalId != actor && other.X == x && other.Y == y &&
                !other.IsInvisible) == true ||
            _registry?.BlocksSceneDestination(_world, actor, new(map.Id, x, y)) == true)
            throw new InvalidOperationException($"Unsafe placement of {actor} at {at}.");
        RecordAuthoredStart(execution, actor);
        if (actor == "PLAYER")
            _world.SetPosition(map.Id, x, y);
        else if (_registry?.SetObjectPosition(_world, actor, x, y) != true)
            throw new InvalidOperationException($"Positioning requires an active actor '{actor}'.");
        if (facing is { } direction) Face(execution, actor, direction);
    }

    private void ValidateStep(string objectId,MapFramePoint from,MapFramePoint to,Facing direction,bool allowScriptedOverlap,
        string? connectedMap, string? enterDoorOwner = null)
    {
        var map=_world.Maps.Find(from.Map)!;
        if (connectedMap is not null && (map.Cell(from.X, from.Y) is null || map.Cell(to.X, to.Y) is null))
        {
            ValidateConnectedStep(objectId, from, to, direction, connectedMap);
            return;
        }
        bool representedExit=ScriptCell006(from,allowScriptedOverlap) is not null && ScriptCell006(to,allowScriptedOverlap) is not null;
        if(objectId!="PLAYER" && allowScriptedOverlap && SourceExitInputLocked002?.Invoke()==true &&
            !representedExit && (map.Cell(from.X,from.Y) is null || map.Cell(to.X,to.Y) is null))
        {
            // Native held InitMovementNormal bypasses the ordinary walk
            // collision query. MAP_OFFSET is seven tiles. Keep this bounded
            // to one padded edge; no player, diagonal or arbitrary teleport.
            // Existing imported-neighbor strips retain their prior contract,
            // including the longer accepted Oldale rival departure.
            if(from.Map!=to.Map || !WithinSourcePadding002(map,from) || !WithinSourcePadding002(map,to) ||
                Math.Abs(from.X-to.X)+Math.Abs(from.Y-to.Y)!=1)
                throw new NotSupportedException("Held NPC exit exceeds the reviewed source padding.");
            return;
        }
        bool connectedNpc = objectId != "PLAYER" && allowScriptedOverlap;
        bool connectedSource=allowScriptedOverlap && (connectedNpc||ConnectedMapOwner002 is not null);
        if(to.Map!=from.Map || ScriptCell006(to, connectedSource) is not {} target)throw new InvalidOperationException("Scripted cross-map movement unsupported.");
        bool door=AtOpenDoor(to),fromDoor=AtOpenDoor(from);
        if (enterDoorOwner is not null && (!to.FitsPersistentCoordinates ||
            Doors?.AllowsPassage(to.ToPersistentCoordinates(), enterDoorOwner) != true))
            throw new InvalidOperationException("The final step requires this event's open doorway.");
        if(map.Warps.Any(w=>w.X==to.X&&w.Y==to.Y)&&!door&&!HeldWarpCell(to))throw new NotSupportedException("Scripted warp entry requires Application ownership.");
        var source=ScriptCell006(from, connectedSource) ?? throw new InvalidOperationException("Scripted source cell unavailable.");
        if(WorldWarpResolver.IsSupported(source.Behavior)&&WorldWarpResolver.Find(map,from.X,from.Y,source.Elevation)>=0)source=source with{Behavior=0};
        if(door||HeldWarpCell(to))target=target with{Collision=0,Behavior=0};
        if(fromDoor)source=source with{Collision=0,Behavior=0};
        var reason=TerrainRules.Check(source,target,direction,objectId=="PLAYER"?_world.Elevation:source.Elevation);
        // Held source NPC actions use InitMovementNormal without the ordinary
        // autonomous collision check. Permit their finite connected exit strip;
        // keep the stricter reviewed policy for all ordinary and player movement.
        bool connectedExit = connectedNpc && (map.Cell(from.X,from.Y) is null || map.Cell(to.X,to.Y) is null);
        if(reason!=WorldMovementBlockReason.None && !connectedExit)throw new InvalidOperationException("Scripted terrain blocked: "+reason+" "+objectId+" "+from+" -> "+to);
        if(!allowScriptedOverlap&&(_registry?.ActiveObjects.Any(a=>a.Definition.LocalId!=objectId&&a.X==to.X&&a.Y==to.Y&&!(door&&(a.IsInvisible||BecomingInvisible(a.Definition.LocalId)))&&!Vacating(a.Definition.LocalId,to))==true || objectId!="PLAYER"&&_world.Position==to&&!(enterDoorOwner is not null && _world.IsPlayerHidden)&&!Vacating("PLAYER",to)))
            throw new InvalidOperationException("Scripted destination occupied.");
        if (!allowScriptedOverlap && _registry?.BlocksSceneDestination(_world, objectId, to) == true)
            throw new InvalidOperationException("Scripted destination is reserved for a returning actor.");
    }
    private static bool WithinSourcePadding002(WorldMap map,MapFramePoint p)
        =>p.X>=-7 && p.Y>=-7 && p.X<map.Width+7 && p.Y<map.Height+7 &&
            !((p.X<0||p.X>=map.Width)&&(p.Y<0||p.Y>=map.Height));
    private WorldCell? ScriptCell006(MapFramePoint position, bool allowConnectedNpc)
    {
        if (_world.EffectiveCell(position.Map, position.X, position.Y) is { } local) return local;
        if (!allowConnectedNpc) return null;
        // Native held NPC exits keep home-map coordinates. A script may repeat
        // the exit after the sprite is offscreen; neither player nor actor owner
        // changes maps. Bound this host to one actually imported neighbor.
        var map = _world.Maps.Find(position.Map)!;
        bool south = position.Y >= map.Height && position.X < map.Width;
        bool east = position.X >= map.Width && position.Y < map.Height;
        if (!south && !east) return null;
        var connection = map.Connections.SingleOrDefault(c => c.Direction == (south ? Facing.Down : Facing.Right));
        if (connection is null || _world.Maps.Find(connection.DestinationMap) is not { } neighbor) return null;
        int x = south ? position.X - connection.Offset : position.X - map.Width;
        int y = south ? position.Y - map.Height : position.Y - connection.Offset;
        if (_world.EffectiveCell(neighbor.Id, x, y) is not { } cell) return null;
        if (neighbor.Warps.Any(w => w.X == x && w.Y == y))
            throw new NotSupportedException("Held NPC movement cannot enter an unowned neighboring warp.");
        return cell with { X = position.X, Y = position.Y };
    }
    private void AdvanceProgram(NativeMovementRequest request,ProgramState state)
    {
        if(_world.CurrentMap!=state.Map &&
            (ConnectedMapOwner002 is null || _world.Maps.Find(state.Map)?.Connections.Any(c=>c.DestinationMap==_world.CurrentMap)!=true))
            throw new InvalidOperationException("Movement map context invalidated.");
        var current=PositionFor(request.ObjectId,state.Map);
        var instruction=state.Program.Instructions[state.Index];
        string? doorway = state.Index == state.DoorStep ? request.ExecutionId : null;
        if(state.Elapsed==0)
        {
            state.From=state.To=current;
            if(instruction.Kind is SourceMovementKind.Directional or SourceMovementKind.Jump or SourceMovementKind.JumpFar)
            {
                var direction=instruction.Direction!.Value;
                int distance=instruction.Kind==SourceMovementKind.JumpFar?2:1;
                if (distance == 2 && _authoredStarts.ContainsKey((request.ExecutionId, request.ObjectId)))
                {
                    var edge = Destination(current, direction, 1);
                    if (_world.EffectiveCell(edge.Map, edge.X, edge.Y) is not { } cell ||
                        !TerrainRules.IsLedge(cell.Behavior, direction))
                        throw new InvalidOperationException($"Expected a {direction} ledge at {edge}.");
                }
                var (_, x, y) = Destination(current, direction, distance);
                if((request.ObjectId=="PLAYER"&&(x<0||y<0))||x>ushort.MaxValue||y>ushort.MaxValue)
                    throw new InvalidOperationException("Scripted player/map boundary.");
                state.To=new(current.Map,x,y);
                ValidateStep(request.ObjectId, current, state.To, direction, request.AllowScriptedOverlap, state.Program.ConnectedMap, doorway);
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
                Face(request.ExecutionId,request.ObjectId,request.ObjectId=="PLAYER"?_world.Facing:_registry!.Find(request.ObjectId)!.OriginalFacing);
            if(instruction.Kind==SourceMovementKind.FacePlayer)
            {
                if(request.ObjectId=="PLAYER")throw new NotSupportedException("Player cannot face itself.");
                var player=WorldConnectionCoordinates.InFrame(_world.Maps,_world.Position,current.Map);
                int dx=player.X-current.X,dy=player.Y-current.Y;
                Face(request.ExecutionId,request.ObjectId,Math.Abs(dx)>=Math.Abs(dy)?dx<0?Facing.Left:Facing.Right:dy<0?Facing.Up:Facing.Down);
            }
            if(instruction.Kind==SourceMovementKind.FacingLock)
            {
                if(instruction.Command=="lock_facing_direction")_facingLocks[request.ObjectId]=(request.ExecutionId,FacingFor(request.ObjectId));
                else _facingLocks.Remove(request.ObjectId);
            }
            if(instruction.Kind==SourceMovementKind.LandingEffect)
            {
                bool disabled=instruction.Command=="disable_jump_landing_ground_effect";
                if(request.ObjectId=="PLAYER")_world.PlayerLandingEffectDisabled008=disabled;
                else _registry!.Find(request.ObjectId)!.LandingEffectDisabled008=disabled;
            }
            AddSignal(request,"StepStarted",instruction.Command,current);
        }
        if(current!=state.From)throw new InvalidOperationException("Actor moved outside its owned action.");
        state.Elapsed++;
        if(state.Elapsed==instruction.DurationTicks)
        {
            if(instruction.Kind is SourceMovementKind.Directional or SourceMovementKind.Jump or SourceMovementKind.JumpFar)
            {
                ValidateStep(request.ObjectId, current, state.To, instruction.Direction!.Value, request.AllowScriptedOverlap,
                    state.Program.ConnectedMap, doorway);
                bool connected = state.Program.ConnectedMap is not null &&
                    (_signedNpcFrames002.ContainsKey(request.ObjectId) || _world.Maps.Find(state.Map)!.Cell(state.To.X, state.To.Y) is null);
                var result = connected || request.AllowScriptedOverlap || instruction.Kind == SourceMovementKind.JumpFar ||
                    AtOpenDoor(state.From) || AtOpenDoor(state.To) || HeldWarpCell(state.To) || DestinationVacating(state.To, request.ObjectId)
                    ? CommitDoorStep(request.ObjectId, state.To, connected)
                    : request.ObjectId == "PLAYER" ? _world.Move(instruction.Direction.Value)
                    : MoveRegisteredObject(request.ObjectId, instruction.Direction.Value);
                if(result!=WorldMovementResult.Moved)throw new InvalidOperationException("Scripted step failed; warp not committed.");
                if(_facingLocks.TryGetValue(request.ObjectId,out var locked))Face(request.ExecutionId,request.ObjectId,locked.Facing);
            }
            AddSignal(request,"StepCompleted",instruction.Command,PositionFor(request.ObjectId,state.Map));
        }
        _poses[request.ObjectId]=new(request.ExecutionId,request.Token,request.ObjectId,state.From,state.To,FacingFor(request.ObjectId),instruction.Command,state.Elapsed,instruction.DurationTicks,instruction.Kind==SourceMovementKind.Jump?SourceMovementRules.NormalJumpOffsetY(state.Elapsed):instruction.Kind==SourceMovementKind.JumpFar?SourceMovementRules.FarJumpOffsetY(state.Elapsed):instruction.Kind==SourceMovementKind.JumpInPlace?SourceMovementRules.InPlaceJumpOffsetY008(state.Elapsed):0)
        {LandingEffectDisabled008=request.ObjectId=="PLAYER"?_world.PlayerLandingEffectDisabled008:_registry!.Find(request.ObjectId)!.LandingEffectDisabled008};
        if(state.Elapsed<instruction.DurationTicks)return;
        state.Index++;state.Elapsed=0;
        if(state.Index==state.Program.Instructions.Length)
        {
            _active.Remove(request.Token);_programs.Remove(request.Token);_completed.Add(request.Token);
            AddSignal(request,"ProgramCompleted",state.Program.Label,PositionFor(request.ObjectId,state.Map));
        }
        else _active[request.Token]=request with{CompletedSteps=state.Index};
    }
    private void SetInvisible(string objectId,bool invisible)
    {
        if(objectId=="PLAYER")_world.SetPlayerHidden(invisible);
        else if(_registry?.Find(objectId) is {} actor)actor.SetInvisible(invisible);
        else throw new InvalidOperationException("Visibility actor missing: "+objectId);
    }
    private WorldMovementResult CommitDoorStep(string objectId,MapFramePoint to, bool connected = false)
    {
        // Terrain and bounds were checked twice; only explicit source-held actions allow actor overlap.
        // Never auto-warp a held source action: Application owns the transition.
        if(objectId=="PLAYER")
        {
            if(to.Map!=_world.CurrentMap || _world.Maps.Find(to.Map)!.Cell(to.X,to.Y) is null)
                (ConnectedMapOwner002??throw new NotSupportedException("Connected source map owner unavailable."))
                    .CommitConnectedScriptStep(_active.Values.Single(r=>r.ObjectId=="PLAYER").ExecutionId,to.ToPersistentCoordinates());
            else _world.SetPosition(to.Map,checked((ushort)to.X),checked((ushort)to.Y));
        }
        else
        {
            var actor=_registry!.Find(objectId)!;
            if(!to.FitsPersistentCoordinates || connected && _world.Maps.Find(to.Map)!.Cell(to.X, to.Y) is null)
                _signedNpcFrames002[objectId]=(_active.Values.Single(r=>r.ObjectId==objectId).ExecutionId,to);
            else
            {
                _signedNpcFrames002.Remove(objectId);
                actor.SetPosition(checked((ushort)to.X),checked((ushort)to.Y));
                _world.SetDynamicObjectPosition($"{to.Map}:{objectId}",to.Map,checked((ushort)to.X),checked((ushort)to.Y));
            }
        }
        return WorldMovementResult.Moved;
    }
    public void CancelExecution(string executionId)=>EndExecution(executionId,true);
    public void FinishExecution(string executionId)=>EndExecution(executionId,false);
    private void EndExecution(string executionId,bool restoreVisibility)
    {
        _departures.Clear();
        if(!restoreVisibility && _signedNpcFrames002.Any(p=>p.Value.Execution==executionId&&_registry?.Find(p.Key) is not null))
            throw new NotSupportedException("An actor outside the map must be hidden or returned before the scene ends.");
        foreach(string id in _signedNpcFrames002.Where(p=>p.Value.Execution==executionId).Select(p=>p.Key).ToArray())_signedNpcFrames002.Remove(id);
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
        foreach (var entry in _authoredStarts.Where(pair => pair.Key.Execution == executionId).ToArray())
        {
            _authoredStarts.Remove(entry.Key);
            var (at, facing) = entry.Value;
            if (!restoreVisibility || at.Map != _world.CurrentMap) continue;
            if (entry.Key.Object == "PLAYER")
            {
                _world.SetPosition(at.Map, at.X, at.Y);
                _world.Face(facing);
            }
            else if (_registry?.SetObjectPosition(_world, entry.Key.Object, at.X, at.Y) == true)
                Face(executionId, entry.Key.Object, facing);
        }
        _registry?.ReleaseSceneVisibility(_world, executionId);
    }
}

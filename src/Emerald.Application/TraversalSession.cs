using Emerald.World;
using Emerald.Core;
using MapPosition=Emerald.World.MapPosition;

namespace Emerald.Application;

public sealed record TraversalSnapshot(long Tick,string Map,int X,int Y,Facing Facing,byte Elevation,string Phase,int RemainingTicks,
    long StepId,int CompletedSteps,int Transitions,string LastOutcome,MapPosition From,MapPosition To,int DurationTicks);
public sealed record TraversalSignal(long Tick,long StepId,string Kind,string Map,int X,int Y,string Detail);
public sealed record ReplayInput(int Tick,string? Direction);
public sealed record TraversalReplay(int TotalTicks,ReplayInput[] Inputs,string Description);

/// <summary>Fixed 60 Hz application coordinator. WorldState alone commits cells; presentation consumes immutable values.</summary>
public sealed partial class TraversalSession
{
    private readonly Func<WorldMap, WarpResourceStatus>? _warpResources;
    private string _warpPhase = "Idle", _warpResult = "Ready";
    private int _warpTicks;
    private long _warpSequence;
    private bool _warpNeutral;
    private ResolvedWorldWarp? _pendingWarp;
    private MapPosition _warpRollback;
    public WarpTransitionSnapshot WarpSnapshot => new(_warpPhase, _warpTicks > 0, _warpNeutral, _warpSequence, _warpResult, _pendingWarp);
    public const int WalkTicks=16, TurnTicks=4;
    private readonly WorldState _world;
    private readonly NativeObjectRegistry _objects=new();
    private int _remaining,_duration,_completed;
    private long _tick,_step;
    private string _phase="Idle",_outcome="Ready";
    private MapPosition _from,_to,_fromBeforeStep;
    private readonly List<TraversalSignal> _signals=[];
    private readonly List<TraversalSnapshot> _checkpoints=[];
    public TraversalSnapshot Snapshot => new(_tick,_world.CurrentMap,_world.Position.X,_world.Position.Y,_world.Facing,_world.Elevation,_phase,_remaining,_step,_completed,_world.WarpCount,_outcome,_from,_to,_duration);
    public IReadOnlyList<TraversalSignal> Signals => _signals.AsReadOnly();
    public IReadOnlyList<TraversalSnapshot> Checkpoints => _checkpoints.AsReadOnly();
    public IReadOnlyList<DynamicObjectSnapshot> Occupants => _world.DynamicObjects;
    public WorldMapCatalogue Catalogue { get; }
    public WorldEventSession? Events { get; }
    public ApplicationGameState GameState { get; }
    public PartyState Party => GameState.Party;
    public IReadOnlyList<ActorSnapshot> Actors=>Array.AsReadOnly(_objects.ActiveObjects.Select(o=>new ActorSnapshot(o.Definition.Map,o.Definition.LocalId,o.X,o.Y,o.Facing)).ToArray());
    public TraversalSession(WorldMapCatalogue catalogue,string map="MAP_LITTLEROOT_TOWN",ushort x=10,ushort y=10,Facing facing=Facing.Down,IReadOnlyDictionary<string,int>? diagnosticVariables=null,EventContentCatalog? eventContent=null,Func<WorldMap,WarpResourceStatus>? warpResources=null,InteriorStartupState? startup=null,ApplicationGameState? gameState=null,TrainerCampaignConfiguration098? trainers=null)
    {
        _persistentContent=eventContent;_persistentTrainers=trainers??new(_=>throw new NotSupportedException("No explicit source trainer identity input is available; no team or seed is invented."));
        Catalogue=catalogue;_warpResources=warpResources;GameState=gameState??ApplicationGameState.Empty(BitConverter.ToUInt32(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4)));
        if (catalogue.Find(map)?.Cell(x,y) is not {} cell || cell.Collision!=0)throw new InvalidDataException("Invalid traversal start.");
        _world=new(map,x,y,facing,catalogue){EnableInteriorWarps=warpResources is not null};_from=_to=_world.Position;
        if(diagnosticVariables is not null)foreach(var pair in diagnosticVariables)_world.SetVar(pair.Key,pair.Value);
        if(startup is not null)
        {
            // Perfil diagnóstico de visibilidad derivado de fuente; no reconstruye la historia ni una partida.
            _world.SetPlayerIdentity("PLAYER",startup.PlayerGender);
            foreach(string flag in startup.Flags)_world.SetFlag(flag);
        }
        // Diagnostic traversal starts with clear flags/zero vars; it is not a NewGame/save/story reconstruction.
        EnterMap();if(eventContent is not null)Events=new(_world,_objects,eventContent,GameState,_persistentTrainers);_checkpoints.Add(Snapshot);
    }
    private void EnterMap()
    {
        var map=Catalogue.Find(_world.CurrentMap)!;
        var definitions=map.Objects.Select(o=>new SourceObjectEvent(map.Id,o.LocalId,o.GraphicsId,o.X,o.Y,
            o.MovementType.EndsWith("_UP",StringComparison.Ordinal)?Facing.Up:o.MovementType.EndsWith("_LEFT",StringComparison.Ordinal)?Facing.Left:o.MovementType.EndsWith("_RIGHT",StringComparison.Ordinal)?Facing.Right:Facing.Down,
            o.MovementType,ScriptFor(o),"",$"data/maps/{map.Name}/map.json",o.Flag));
        _objects.EnterMap(map.Id,_world,definitions);
    }
    public bool TryCommand(Facing direction)
    {
        if (!Enum.IsDefined(direction) || _remaining>0 || _warpTicks>0 || _warpNeutral || Events is{IsActive:true} || Events is{RequiresNeutralInput:true})return false;
        _from=_world.Position;_to=_from;_fromBeforeStep=_from;
        if (direction!=_world.Facing)
        {
            _world.Face(direction);_phase="Turning";_remaining=_duration=TurnTicks;_outcome="TurnOnly";
            _signals.Add(new(_tick,_step,"Turn",_world.CurrentMap,_world.Position.X,_world.Position.Y,direction.ToString()));return true;
        }
        if (_warpResources is not null && WorldWarpResolver.ArrowDirection(Catalogue.Find(_world.CurrentMap)!.Cell(_world.Position.X,_world.Position.Y)!.Behavior) == direction)
        {
            if(HasCoordinateCandidate()) { WarpSignal("WarpBlockedByCoordinateEvent","Source step script has priority"); return false; }
            _warpRollback=_world.Position;
            BeginWarp();
            return true;
        }
        var result=_world.Move(direction);_outcome=result==WorldMovementResult.BlockedByBoundary ? _world.LastMovementBlockReason.ToString() : result.ToString();
        if (result==WorldMovementResult.BlockedByBoundary)
        {
            _phase="Blocked";_remaining=_duration=TurnTicks;
            _signals.Add(new(_tick,_step,"Blocked",_world.CurrentMap,_world.Position.X,_world.Position.Y,_outcome));
            int nx=_world.Position.X+(direction==Facing.Left?-1:direction==Facing.Right?1:0),ny=_world.Position.Y+(direction==Facing.Up?-1:direction==Facing.Down?1:0);
            foreach(var warp in Catalogue.Find(_world.CurrentMap)!.Warps.Where(w=>w.X==nx && w.Y==ny))
                _signals.Add(new(_tick,_step,"WarpRecognized",_world.CurrentMap,nx,ny,$"{warp.DestinationMap}:{warp.DestinationWarpId}; interior lifecycle NOT_RUN"));
            return true;
        }
        _to=_world.Position;_step++;_phase=result==WorldMovementResult.Warped?"Transition":"Walking";_remaining=_duration=WalkTicks;
        _signals.Add(new(_tick,_step,"StepStarted",_to.Map,_to.X,_to.Y,_outcome));
        if(result==WorldMovementResult.Warped)EnterMap();
        return true;
    }
    public TraversalSnapshot Tick(Facing? held)
    {
        _tick++;
        bool scriptedOwner=Events?.IsActive==true;
        Events?.Tick(_tick,held);
        if(scriptedOwner && _remaining==0){_from=_to=_world.Position;return Snapshot;}
        if (_warpNeutral && held is null) _warpNeutral=false;
        if (_warpTicks>0) { AdvanceWarp(); return Snapshot; }
        if (_remaining==0 && held.HasValue)TryCommand(held.Value);
        if (_remaining>0 && --_remaining==0)
        {
            if (_phase is "Walking" or "Transition")
            {
                _completed++;
                _signals.Add(new(_tick,_step,"PositionEntered",_to.Map,_to.X,_to.Y,"Completed logical step"));
                if(_phase=="Transition")_signals.Add(new(_tick,_step,"MapTransitioned",_to.Map,_to.X,_to.Y,"Imported edge connection; once per completed step"));
                foreach(var e in Catalogue.Find(_to.Map)!.CoordEvents.Where(e=>e.X==_to.X && e.Y==_to.Y && (e.Elevation==0 || e.Elevation==_world.Elevation) && _world.GetVar(e.Variable)==e.Value))
                    _signals.Add(new(_tick,_step,"CoordTriggerRecognized",_to.Map,_to.X,_to.Y,$"{e.Index}:{e.Script}; {e.Variable}={e.Value}; executor NOT_RUN"));
            }
            bool entered=_phase is "Walking" or "Transition";
            _phase="Idle";_from=_to=_world.Position;_checkpoints.Add(Snapshot);
            if(entered)
            {
                Events?.PositionEntered(_step);
                // La fuente prueba primero el evento por coordenadas; un candidato bloqueado no permite saltarlo con un warp.
                bool coordinateCandidate=Catalogue.Find(_world.CurrentMap)!.CoordEvents.Any(e=>e.X==_world.Position.X && e.Y==_world.Position.Y
                    && (e.Elevation==0 || e.Elevation==_world.Elevation) && _world.GetVar(e.Variable)==e.Value);
                var cell=Catalogue.Find(_world.CurrentMap)!.Cell(_world.Position.X,_world.Position.Y)!;
                if(_warpResources is not null && !coordinateCandidate && cell.Behavior is 0x60 or 0x61 or 0x69
                    && WorldWarpResolver.Find(Catalogue.Find(_world.CurrentMap)!,_world.Position.X,_world.Position.Y,_world.Elevation)>=0)
                { _warpRollback=_fromBeforeStep;BeginWarp(); }
            }
        }
        return Snapshot;
    }
    public EventCommandResult Interact()=>Events?.Interact(_remaining>0 || _warpTicks>0 || _warpNeutral)??new(false,"NarrativeDisabledRegressionProfile");
    private bool HasCoordinateCandidate()=>Catalogue.Find(_world.CurrentMap)!.CoordEvents.Any(e=>e.X==_world.Position.X && e.Y==_world.Position.Y
        && (e.Elevation==0 || e.Elevation==_world.Elevation) && _world.GetVar(e.Variable)==e.Value);
    private void WarpSignal(string kind,string detail) => _signals.Add(new(_tick,_step,kind,_world.CurrentMap,_world.Position.X,_world.Position.Y,detail));
    private void BeginWarp()
    {
        if (_warpTicks>0 || Events?.IsActive==true) return;
        var resolution=WorldWarpResolver.Resolve(Catalogue,_world.Position,_world.Elevation,_world.Facing);
        _pendingWarp=resolution.Warp;
        _warpSequence++;
        _warpPhase="Preparing";_warpResult=resolution.Reason;_warpTicks=6;
        WarpSignal("WarpPreparing",resolution.Reason);
    }
    private void AdvanceWarp()
    {
        if (--_warpTicks>0) return;
        if (_warpPhase=="Preparing")
        {
            string reason=_warpResult;
            bool ready=false;
            try
            {
                if (_pendingWarp is {} warp)
                {
                    var resources=_warpResources!(Catalogue.Find(warp.DestinationMap)!);
                    if(resources.Ready)
                    {
                        var target=Catalogue.Find(warp.DestinationMap)!;
                        NativeObjectRegistry.ValidateDefinitions(target.Objects.Select(o=>new SourceObjectEvent(target.Id,o.LocalId,o.GraphicsId,o.X,o.Y,Facing.Down,o.MovementType,ScriptFor(o),"","",o.Flag)));
                    }
                    reason=resources.Reason;
                    ready=resources.Ready && _world.TryCommitWarp(warp,out reason);
                }
            }
            catch(Exception ex) { reason="ResourceLoadFailed:"+ex.GetType().Name+":"+ex.Message; }
            if (ready)
            {
                EnterMap();_from=_to=_world.Position;
                _warpResult="Committed";_warpPhase="Revealing";
                WarpSignal("WarpCommitted",System.Text.Json.JsonSerializer.Serialize(_pendingWarp));
            }
            else
            {
                _world.SetPosition(_warpRollback.Map,_warpRollback.X,_warpRollback.Y);
                _from=_to=_world.Position;
                _warpResult=reason;_warpPhase="Recovering";WarpSignal("WarpRejected",reason);
            }
            _warpTicks=6;
        }
        else
        {
            // La entrada retenida no puede producir otra transición ni consumir el paso dos veces.
            _warpPhase="Idle";_warpNeutral=true;_phase="Idle";
            WarpSignal("WarpControlReleased",_warpResult);_checkpoints.Add(Snapshot);
        }
    }
    private static string ScriptFor(WorldObject source)
    {
        using var json=System.Text.Json.JsonDocument.Parse(source.RawJson);
        return json.RootElement.GetProperty("script").GetString()!;
    }
}

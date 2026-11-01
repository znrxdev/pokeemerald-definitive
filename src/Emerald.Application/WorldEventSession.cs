using Emerald.World;
using Emerald.Battle;
using Emerald.Core;
using System.Text.Json;

namespace Emerald.Application;

public sealed record DialogueSnapshot(string ExecutionId,long Revision,string MessageId,string Speaker,string Text,int Page,int PageCount,string RawText,string SourcePath);
public sealed record EventCommandResult(bool Accepted,string Reason);
public sealed record WorldVariableSnapshot(string Id,int Value);
public sealed record EventSessionSnapshot(bool Active,string Phase,string? ExecutionId,string? EventId,bool InputLocked,DialogueSnapshot? Dialogue,
    string LastResult,int LockCount,int ReleaseCount,IReadOnlyList<string> Flags,IReadOnlyList<WorldVariableSnapshot> Variables,IReadOnlyList<EventTrace> Trace);
public sealed record EventLifecycleSignal(long Tick,string Kind,string EventId,string ExecutionId,string Detail);
public sealed record ActorSnapshot(string Map,string LocalId,ushort X,ushort Y,Facing Facing);

public sealed partial class WorldEventSession
{
    private readonly WorldState _world;
    private readonly NativeObjectRegistry _objects;
    private readonly EventContentCatalog _content;
    private readonly NativeSourceMapTriggerRouter _triggers=new();
    private readonly RecordingEventHostService _host=new();
    private readonly EventDialogueService _dialogue;
    private readonly NativeEventServices _services;
    private readonly NativeMovementScheduler _movement;
    public IReadOnlyList<TimedMovementPose> MovementPoses=>_movement.Poses;
    public IReadOnlyList<ScheduledMovementSignal> MovementSignals=>_movement.Signals;
    public int ProgramCounter=>_executor?.ProgramCounter??0;
    private EventScriptExecutor? _executor;
    private readonly List<EventLifecycleSignal> _signals=[];
    private long _sequence,_tick,_lastEntry=-1;
    private string? _eventId;
    private string _lastResult="Ready";
    public bool IsActive { get; private set; }
    public bool RequiresNeutralInput { get; private set; }
    public IReadOnlyList<EventLifecycleSignal> Signals=>_signals.AsReadOnly();
    public EventSessionSnapshot Snapshot=>new(IsActive,_executor?.Context.Phase.ToString()??"Idle",_executor?.ExecutionId,_eventId,IsActive||_host.InputLocked,
        _dialogue.Snapshot,_lastResult,_host.LockCount,_host.ReleaseCount,Array.AsReadOnly(_world.Flags.Order(StringComparer.Ordinal).ToArray()),
        Array.AsReadOnly(_world.Vars.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new WorldVariableSnapshot(p.Key,p.Value)).ToArray()),
        Array.AsReadOnly(_executor?.Context.Trace.ToArray()??[]));
    public WorldEventSession(WorldState world,NativeObjectRegistry objects,EventContentCatalog content,ApplicationGameState? state=null,TrainerCampaignConfiguration098? trainers=null)
    {
        _world=world;_objects=objects;_content=content;_dialogue=new(content);
        _movement=new(world,objects);
        if(state is not null && trainers is not null)TrainerBattles=new(state,world,_dialogue,trainers);
        _services=new(_dialogue,_host,_movement,new SourceWorldStateService(world),objects,TrainerBattles);
    }
    public void Tick(long tick,Facing? held)
    {
        if(tick<=_tick)return;
        _tick=tick;_movement.ObserveTick(tick);
        if(!IsActive && held is null)RequiresNeutralInput=false;
        if(!IsActive || !_content.MovementEnabled)return;
        try
        {
            _movement.AdvanceClock(_executor!.ExecutionId,tick);
            if(_executor.Context.Phase is WorldEventPhase.SuspendedForMovement or WorldEventPhase.SuspendedForDelay)Resume(false);
        }
        catch(Exception ex){Recover(ex);}
    }
    private EventCommandResult Result(bool accepted,string reason)
    {_lastResult=reason;return new(accepted,reason);}
    public EventCommandResult Interact(bool avatarBusy)
    {
        if(IsActive)return Result(false,"EventAlreadyActive");
        if(avatarBusy)return Result(false,"AvatarBusy");
        int x=_world.Position.X+(_world.Facing==Facing.Left?-1:_world.Facing==Facing.Right?1:0);
        int y=_world.Position.Y+(_world.Facing==Facing.Up?-1:_world.Facing==Facing.Down?1:0);
        var npc=_objects.ActiveObjects.FirstOrDefault(o=>o.X==x&&o.Y==y);
        if(npc is not null)
        {
            var definition=_world.Maps.Find(_world.CurrentMap)!.Objects.Single(o=>o.LocalId==npc.Definition.LocalId);
            if(!TerrainRules.ElevationsMeet(_world.Elevation,definition.Elevation))return Result(false,"ObjectElevationMismatch");
            return Begin(npc.Definition.ScriptSymbol,npc.Definition,npc.Definition.LocalId);
        }
        var map=_world.Maps.Find(_world.CurrentMap)!;
        using var json=JsonDocument.Parse(map.OriginalHeaderJson);
        foreach(var bg in json.RootElement.GetProperty("bg_events").EnumerateArray())
        {
            if(bg.GetProperty("x").GetInt32()!=x || bg.GetProperty("y").GetInt32()!=y || bg.GetProperty("type").GetString()!="sign")continue;
            if(!TerrainRules.ElevationsMeet(_world.Elevation,checked((byte)bg.GetProperty("elevation").GetInt32())))return Result(false,"BackgroundElevationMismatch");
            string facing=bg.GetProperty("player_facing_dir").GetString()!;
            if(facing!="BG_EVENT_PLAYER_FACING_ANY")return Result(false,"UnsupportedBackgroundFacing");
            return Begin(bg.GetProperty("script").GetString()!,null,"Sign");
        }
        return Result(false,"NoEventInFront");
    }
    public void PositionEntered(long stepId)
    {
        // La identidad del paso evita repetir por frame; no consume permanentemente un trigger ordinario.
        if(_lastEntry==stepId)return;_lastEntry=stepId;
        if(IsActive)return;
        if(_triggers.Resolve(_world) is not {} match)return;
        _signals.Add(new(_tick,"CoordinateCandidate",match.Script,"",$"{match.Map}({match.X},{match.Y}) {match.Variable}={match.ExpectedValue}"));
        _=Begin(match.Script,null,"Coordinate event");
    }
    private EventCommandResult Begin(string id,SourceObjectEvent? selected,string speaker)
    {
        if(IsActive)return Result(false,"EventAlreadyActive");
        try
        {
            var program=_content.GetExecutable(id);
            _eventId=id;_executor=new(program.Operations,$"event-{++_sequence:D4}",externalMovementClock:_content.MovementEnabled);
            if(selected.HasValue)_executor.Context.SelectObject(selected.Value);
            foreach(var pair in _world.Vars)_executor.Context.Vars[pair.Key]=pair.Value;
            foreach(string flag in _world.Flags)_executor.Context.Flags.Add(flag);
            var trainerEntry=program.Operations.FirstOrDefault(op=>op.Code==EventOpCode.StartTrainerBattle);
            string displaySpeaker=trainerEntry.Code==EventOpCode.StartTrainerBattle?TrainerCatalog.Get(trainerEntry.Argument).Name:speaker;
            _dialogue.Bind(_executor.ExecutionId,displaySpeaker);IsActive=true;RequiresNeutralInput=true;
            _signals.Add(new(_tick,"EventStarted",id,_executor.ExecutionId,program.SourcePath+":"+program.SourceLine));
            Resume(false);return Result(true,IsActive?(_executor.Context.Phase==WorldEventPhase.SuspendedForChoice?"DialogueSuspended":_executor.Context.Phase.ToString()):"EventCompleted");
        }
        catch(NotSupportedException ex)
        {
            _signals.Add(new(_tick,"EventBlocked",id,"",ex.Message));
            if(IsActive)Recover(ex);
            return Result(false,"UnsupportedEvent: "+ex.Message);
        }
        catch(Exception ex){Recover(ex);return Result(false,"EventFailed: "+ex.Message);}
    }
    public EventCommandResult Confirm(string executionId,long revision)
    {
        if(!IsActive || _executor?.ExecutionId!=executionId || _dialogue.Snapshot?.Revision!=revision)return Result(false,"StaleDialogueAcknowledgement");
        try
        {
            if(!_dialogue.Advance())return Result(true,"PageAdvanced");
            if(TrainerBattles is { Phase:TrainerCampaignPhase098.Intro or TrainerCampaignPhase098.DefeatText })
            {
                TrainerBattles.ConfirmDialogue(executionId);
                if(TrainerBattles.Phase==TrainerCampaignPhase098.Active)return Result(true,"TrainerBattleActive");
                Resume(false);
            }
            else Resume(true);return Result(true,IsActive?(_executor!.Context.Phase==WorldEventPhase.SuspendedForChoice?"DialogueSuspended":_executor.Context.Phase.ToString()):"EventCompleted");
        }
        catch(Exception ex){Recover(ex);return Result(false,"EventFailed: "+ex.Message);}
    }
    public EventCommandResult CancelDialogue()=>Result(false,IsActive?"CancellationNotAllowedByMessageScript":"NoActiveEvent");
    public EventCommandResult DiagnosticAbort(string executionId)
    {
        if(!IsActive || _executor?.ExecutionId!=executionId)return Result(false,"StaleExecution");
        try{_executor.Cancel("Explicit diagnostic session abort",_services);}
        finally{Finish("DiagnosticAbort");}
        return Result(true,"DiagnosticAborted");
    }
    private void Resume(bool acknowledged)
    {
        _executor!.RunUntilSuspendedOrComplete(()=>null,world:_world,services:_services,confirmationProvider:()=>acknowledged);
        if(_executor.Context.Phase==WorldEventPhase.Completed){Finish("EventCompleted");return;}
        if(_executor.Context.Phase==WorldEventPhase.SuspendedForBattle && TrainerBattles is not null)return;
        if(_content.MovementEnabled && _executor.Context.Phase is WorldEventPhase.SuspendedForMovement or WorldEventPhase.SuspendedForDelay)
        {_signals.Add(new(_tick,_executor.Context.Phase.ToString(),_eventId!,_executor.ExecutionId,"pc="+_executor.ProgramCounter));return;}
        if(_executor.Context.Phase!=WorldEventPhase.SuspendedForChoice || _dialogue.Snapshot is null)
            throw new NotSupportedException("Unavailable continuation: "+_executor.Context.Phase);
        _signals.Add(new(_tick,"DialogueSuspended",_eventId!,_executor.ExecutionId,_dialogue.Snapshot.MessageId));
    }
    private void Recover(Exception ex)
    {
        if(_executor is not null && IsActive)
        {
            _executor.Fail("Application recovery: "+ex.GetType().Name,_services);
            Finish("EventFailed: "+ex.GetType().Name);
        }
        _lastResult="EventFailed: "+ex.Message;
    }
    private void Finish(string result)
    {
        if(!IsActive)return;
        _lastResult=result;
        // La limpieza de resiliencia no ejecuta el resto del script ni concede efectos narrativos.
        if(_dialogue.IsOpen)_dialogue.Close();
        if(_host.InputLocked)_host.ReleaseAll();
        _movement.CancelExecution(_executor!.ExecutionId);
        _executor.Context.ClearSelectedObject();IsActive=false;RequiresNeutralInput=true;
        _signals.Add(new(_tick,result,_eventId!,_executor.ExecutionId,"Control returned once; callbacks invalidated"));
    }
}

internal sealed class EventDialogueService(EventContentCatalog content) : IDialogueService
{
    private readonly List<string> _history=[];
    private string _executionId="",_speaker="";
    private SourceDialogueEntry? _entry;
    private string[] _pages=[];
    private int _page;
    private long _revision;
    public bool IsOpen=>_entry is not null;
    public string? CurrentMessage=>_entry?.Id;
    public IReadOnlyList<string> History=>_history.AsReadOnly();
    public DialogueSnapshot? Snapshot=>_entry is null?null:new(_executionId,_revision,_entry.Id,_speaker,_pages[_page],_page+1,_pages.Length,_entry.RawText,_entry.SourcePath);
    public void Bind(string executionId,string speaker){_executionId=executionId;_speaker=speaker;}
    public void Show(string id)
    {
        if(IsOpen)throw new InvalidOperationException("Dialogue already open.");
        _entry=content.Dialogue(id);_pages=_entry.DisplayText.Split('\f').Select(p=>p.Replace('\u001b','\n')).ToArray();_page=0;_revision++;_history.Add(id);
    }
    public bool Advance()
    {
        if(!IsOpen)throw new InvalidOperationException("No dialogue.");
        _revision++;
        if(_page+1<_pages.Length){_page++;return false;}
        return true;
    }
    public void Close(){_entry=null;_pages=[];_revision++;}
}

using Emerald.Application;
using Emerald.World;
using Emerald.MapImport;
using System.Text.Json;
using System.Security.Cryptography;

string root=Path.GetFullPath(args[0]),output=Path.GetFullPath(args[1]);Directory.CreateDirectory(output);
var options=new JsonSerializerOptions{WriteIndented=true};
var maps=new WorldMapCatalogue(JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/WorldMaps.json")))!.Select(n=>ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/Imported",n,"map.json")))!)));
SourceEventBundle Read(string name)=>JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/Events",name)),EventContentCatalog.JsonOptions)!;
var original=Read("source-events.json");var interiors=Read("interior-events-054.json");var extra=Read("movement-events-057.json");
var bundle=new SourceEventBundle(1,original.Events.Concat(interiors.Events).Where(e=>!extra.Events.Any(n=>n.Id==e.Id)).Concat(extra.Events).ToArray(),original.Dialogues.Concat(interiors.Dialogues).Concat(extra.Dialogues).DistinctBy(d=>d.Id).ToArray(),original.MacroSourceSha256);
var content=new EventContentCatalog(bundle,movementEnabled:true);
var startup=JsonSerializer.Deserialize<InteriorStartupState>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/InteriorVisibility.json")))!;
const string Map="MAP_OLDALE_TOWN",Event="OldaleTown_EventScript_BlockedPath",Actor="LOCALID_FOOTPRINTS_MAN";
TraversalSession Session(EventContentCatalog? catalogue=null,WorldMapCatalogue? data=null,IReadOnlyDictionary<string,int>? variables=null)=>new(data??maps,Map,1,10,Facing.Left,variables,catalogue??content,_=>WarpResourceStatus.Available,startup);
void Enter(TraversalSession s){for(int i=0;i<16;i++)s.Tick(Facing.Left);}
EventContentCatalog Controlled(params EventOperation[] operations)
{
 var entry=extra.Events.Single();return new(new(1,[entry with{Program=entry.Program! with{Operations=operations.Select(DataDrivenEventOperation.FromRuntime).ToArray()},BlockReason=null}],bundle.Dialogues,bundle.MacroSourceSha256),true);
}
var reports=new List<object>();int failures=0;
void Check(string name,Func<bool> action)
{
 try{bool pass=action();reports.Add(new{name,status=pass?"PASS":"FAIL"});if(!pass){failures++;Console.WriteLine("FAIL "+name);}}
 catch(Exception ex){failures++;reports.Add(new{name,status="FAIL",error=ex.ToString()});Console.WriteLine("FAIL "+name+" "+ex.Message);}
}
bool Reject(Action action){try{action();return false;}catch(Exception ex)when(ex is InvalidOperationException or NotSupportedException or InvalidDataException or FileNotFoundException or ArgumentException){return true;}}
TimedMovementProgram Program(string command)=>new("TEST_ONLY_ACTION","test-only/controlled",new string('0',64),[NativeSourceMovementCompiler.DecodeTimed(command)]);
(WorldState World,NativeObjectRegistry Objects,NativeMovementScheduler Scheduler) Harness(ushort x=1,ushort y=10)
{
 var world=new WorldState(Map,x,y,Facing.Left,maps);var objects=new NativeObjectRegistry();var map=maps.Find(Map)!;
 objects.EnterMap(Map,world,map.Objects.Select(o=>new SourceObjectEvent(Map,o.LocalId,o.GraphicsId,o.X,o.Y,Facing.Left,o.MovementType,"0","","",o.Flag)));
 return(world,objects,new(world,objects));
}
var compiled=content.GetExecutable(Event);
Check("Authentic source event keeps three apply programs and LAST_MOVED waits",()=>compiled.Operations.Count(o=>o.Code==EventOpCode.ApplyMovement)==3&&compiled.Operations.Count(o=>o.Code==EventOpCode.WaitMovement)==2&&compiled.Operations.Where(o=>o.Code==EventOpCode.WaitMovement).All(o=>o.Target=="LAST_MOVED"));
Check("Embedded movement labels hash exact selected source",()=>compiled.Operations.Where(o=>o.Code==EventOpCode.ApplyMovement).All(o=>{var p=TimedMovementProgramCodec.Read(o.Argument2);return p.SourceSha256==Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,"content/original",p.SourcePath))));}));
Check("Linear and flow compiler preserve original asynchronous apply order",()=>NativeSourceControlFlowCompiler.Compile(Event,Path.Combine(root,"content/original"),true).Operations.Count(o=>o.Code==EventOpCode.ApplyMovement)==3);
Check("Legacy movement cannot bypass timed-source preflight",()=>Reject(()=>Controlled(new EventOperation(EventOpCode.ApplyMovement,"UP",1,"PLAYER")).GetExecutable(Event)));
Check("Missing movement label rejects",()=>Reject(()=>NativeSourceMovementCompiler.CompileTimed("TEST_ONLY_MISSING_LABEL",Path.Combine(root,"content/original"))));
Check("Unsupported macro rejects instead of no-op",()=>Reject(()=>TimedMovementProgramCodec.Read(JsonSerializer.Serialize(Program("TEST_ONLY_UNKNOWN")))));
Check("Forged duration rejects",()=>Reject(()=>TimedMovementProgramCodec.Read(JsonSerializer.Serialize(Program("walk_right")with{Instructions=[new("walk_right",Facing.Right,true,SourceMovementKind.Directional,1)]}))));
Check("Unimported Common movement remains explicit blocked source",()=>Reject(()=>NativeSourceMovementCompiler.CompileTimed("Common_Movement_ExclamationMark",Path.Combine(root,"content/original"))));
Check("Normal16 fast8 faster4 slow31 source durations",()=>new[]{"walk_up","walk_fast_up","walk_faster_up","walk_slow_up"}.Select(c=>NativeSourceMovementCompiler.DecodeTimed(c).DurationTicks).SequenceEqual(new[]{16,8,4,31}));
Check("In-place and delay preserve durations",()=>new[]{"walk_in_place_normal_up","walk_in_place_fast_up","walk_in_place_faster_up","delay_8"}.Select(c=>NativeSourceMovementCompiler.DecodeTimed(c).DurationTicks).SequenceEqual(new[]{16,8,4,8}));
Check("No coordinate trigger before completed player step",()=>{var s=Session();for(int i=0;i<15;i++)s.Tick(Facing.Left);return !s.Events!.IsActive&&s.Events.Signals.Count==0;});
Check("Exact source condition/elevation triggers at step16",()=>{var s=Session();Enter(s);return s.Events!.Snapshot is{Active:true,EventId:Event,Phase:"SuspendedForMovement",LockCount:1}&&s.Events.MovementSignals.Count==2;});
Check("Wrong source variable blocks eligibility",()=>{var s=Session(variables:new Dictionary<string,int>{{"VAR_OLDALE_TOWN_STATE",1}});Enter(s);return !s.Events!.IsActive&&s.Events.Signals.Count==0;});
Check("Wrong trigger elevation rejects",()=>{var data=new WorldMapCatalogue(maps.Maps.Select(m=>m.Id==Map?m with{CoordEvents=m.CoordEvents.Select(e=>e.Script==Event?e with{Elevation=4}:e).ToArray()}:m));var s=Session(data:data);Enter(s);return !s.Events!.IsActive;});
Check("Same step cannot retrigger execution",()=>{var s=Session();Enter(s);for(int i=0;i<5;i++)s.Events!.PositionEntered(1);return s.Events!.Snapshot.LockCount==1&&s.Events.Signals.Count(e=>e.Kind=="EventStarted")==1;});
Check("Movement advances once per application tick",()=>{var s=Session();Enter(s);s.Tick(null);var pose=s.Events!.MovementPoses.ToArray();s.Events.Tick(17,null);return s.Events.MovementPoses.SequenceEqual(pose)&&pose.All(p=>p.ElapsedTicks==1);});
Check("No premature NPC/player position commit",()=>{var s=Session();Enter(s);for(int i=0;i<7;i++)s.Tick(null);return s.Snapshot.X==0&&s.Actors.Single(a=>a.LocalId==Actor) is{X:8,Y:9};});
Check("NPC fast step commits at tick24",()=>{var s=Session();Enter(s);while(s.Snapshot.Tick<24)s.Tick(null);return s.Actors.Single(a=>a.LocalId==Actor)is{X:8,Y:8}&&s.Snapshot.X==0;});
Check("Concurrent player commits at40, locked NPC right at45",()=>{var s=Session();Enter(s);while(s.Snapshot.Tick<45)s.Tick(null);return s.Snapshot.X==1&&s.Actors.Single(a=>a.LocalId==Actor)is{X:9,Y:8,Facing:Facing.Left}&&s.Events!.Snapshot.Dialogue is null;});
Check("LAST_MOVED finishes46 then dialogue suspends with stable execution",()=>{var s=Session();Enter(s);string id=s.Events!.Snapshot.ExecutionId!;while(s.Snapshot.Tick<46)s.Tick(null);return s.Events.Snapshot.ExecutionId==id&&s.Events.Snapshot.Phase=="SuspendedForChoice"&&s.Events.Snapshot.Dialogue!.MessageId=="OldaleTown_Text_WaitDontComeInHere";});
Check("Movement completion cannot confirm dialogue",()=>{var s=Session();Enter(s);while(s.Snapshot.Tick<100)s.Tick(null);return s.Events!.IsActive&&s.Events.Snapshot.ReleaseCount==0&&s.Events.Snapshot.Dialogue is not null;});
Check("Input/warp/duplicate interaction blocked during movement",()=>{var s=Session();Enter(s);return !s.TryCommand(Facing.Down)&&!s.Interact().Accepted&&s.WarpSnapshot.Sequence==0;});
Check("Stale dialogue acknowledgement rejects movement suspension",()=>{var s=Session();Enter(s);return !s.Events!.Confirm("event-0001",1).Accepted&&s.Events.Snapshot.Phase=="SuspendedForMovement";});
Check("Diagnostic abort cancels all owned movement exactly once",()=>{var s=Session();Enter(s);string id=s.Events!.Snapshot.ExecutionId!;bool first=s.Events.DiagnosticAbort(id).Accepted;for(int i=0;i<60;i++)s.Tick(null);return first&&!s.Events.DiagnosticAbort(id).Accepted&&s.Events.Snapshot is{Phase:"Cancelled",ReleaseCount:1,Active:false}&&s.Actors.Single(a=>a.LocalId==Actor)is{X:8,Y:9}&&s.Events.MovementPoses.Count==0;});
Check("Message cancellation does not abort movement owner",()=>{var s=Session();Enter(s);return !s.Events!.CancelDialogue().Accepted&&s.Events.IsActive&&s.Events.Snapshot.ReleaseCount==0;});
Check("Invalid actor failure releases and cancels pending player request",()=>{var ops=compiled.Operations.Select(o=>o.Target==Actor?o with{Target="TEST_ONLY_MISSING_ACTOR"}:o).ToArray();var s=Session(Controlled(ops));Enter(s);for(int i=0;i<30;i++)s.Tick(null);return s.Events!.Snapshot is{Active:false,Phase:"Failed",ReleaseCount:1}&&s.Snapshot.X==0&&s.Events.MovementPoses.Count==0;});
Check("Event delay suspends and resumes on exact logical tick",()=>{var s=Session(Controlled(new(EventOpCode.LockAll),new(EventOpCode.Delay,Value:3),new(EventOpCode.ReleaseAll),new(EventOpCode.End)));Enter(s);s.Tick(null);s.Tick(null);bool before=s.Events!.IsActive;s.Tick(null);return before&&!s.Events.IsActive&&s.Events.Snapshot.ReleaseCount==1;});
Check("Missing actor removed during scheduler action rejects",()=>{var h=Harness();h.Scheduler.ApplyProgram("test",Actor,Program("walk_up"));h.Objects.RemoveObject(h.World,Actor);bool rejected=Reject(()=>h.Scheduler.AdvanceClock("test",1));h.Scheduler.CancelExecution("test");return rejected&&!h.Scheduler.HasActive("test");});
Check("Blocked terrain rejects with authoritative position unchanged",()=>{var h=Harness(1,2);h.Scheduler.ApplyProgram("test","PLAYER",Program("walk_up"));return Reject(()=>h.Scheduler.AdvanceClock("test",1))&&h.World.Position==new MapPosition(Map,1,2);});
Check("Occupied destination rejects",()=>{var h=Harness(8,8);h.Scheduler.ApplyProgram("test","PLAYER",Program("walk_down"));return Reject(()=>h.Scheduler.AdvanceClock("test",1))&&h.World.Position.Y==8;});
Check("Duplicate apply rejects across execution identities",()=>{var h=Harness();h.Scheduler.ApplyProgram("first",Actor,Program("walk_up"));return Reject(()=>h.Scheduler.ApplyProgram("second",Actor,Program("walk_right")));});
Check("Wrong execution clock cannot steal actor",()=>{var h=Harness();h.Scheduler.ApplyProgram("first",Actor,Program("walk_up"));return Reject(()=>h.Scheduler.AdvanceClock("wrong",1))&&h.Objects.Find(Actor)!.Y==9;});
Check("Stale/cancelled token cannot move or complete",()=>{var h=Harness();var req=h.Scheduler.ApplyProgram("test",Actor,Program("walk_up"));h.Scheduler.CancelExecution("test");return !h.Scheduler.IsComplete("test",req.Token)&&!h.Scheduler.TryGetActive("test",req.Token,out _)&&Reject(()=>h.Scheduler.Tick("test",req.Token));});
Check("Completed request survives until correct wait consumes it",()=>{var h=Harness();var req=h.Scheduler.ApplyProgram("test",Actor,Program("walk_fast_up"));for(int i=1;i<=8;i++)h.Scheduler.AdvanceClock("test",i);return h.Scheduler.IsComplete("test",req.Token)&&!h.Scheduler.IsComplete("wrong",req.Token);});
Check("Scripted warp entry and cross-map boundary remain unsupported",()=>{var h=Harness(6,17);h.Scheduler.ApplyProgram("test","PLAYER",Program("walk_up"));return Reject(()=>h.Scheduler.AdvanceClock("test",1))&&h.World.CurrentMap==Map&&h.World.Position.Y==17;});
Check("End cannot silently complete active required movement",()=>{var apply=compiled.Operations.First(o=>o.Code==EventOpCode.ApplyMovement);var s=Session(Controlled(new(EventOpCode.LockAll),apply,new(EventOpCode.End)));Enter(s);return s.Events!.Snapshot is{Active:false,Phase:"Failed",ReleaseCount:1};});

EventOperation Apply(string actor,string command)=>new(EventOpCode.ApplyMovement,"TEST_ONLY_PROGRAM",Target:actor,Argument2:JsonSerializer.Serialize(Program(command)));
Check("LAST_MOVED differs from wait-all and dialogue never starves player",()=>
{
 var s=Session(Controlled(new(EventOpCode.LockAll),Apply("PLAYER","walk_right"),Apply(Actor,"walk_fast_up"),new(EventOpCode.WaitMovement,Target:"LAST_MOVED"),
     new(EventOpCode.Message,"OldaleTown_Text_WaitDontComeInHere"),new(EventOpCode.CloseMessage),new(EventOpCode.ReleaseAll),new(EventOpCode.End)));
 Enter(s);while(s.Snapshot.Tick<24)s.Tick(null);bool first=s.Snapshot.X==0&&s.Events!.Snapshot.Dialogue is not null;
 while(s.Snapshot.Tick<32)s.Tick(null);return first&&s.Snapshot.X==1&&s.Events!.Snapshot.Dialogue!.Page==1&&s.Events.Snapshot.ReleaseCount==0;
});
Check("Repeated waitmovement0 retains last-applied object identity",()=>
{
 var s=Session(Controlled(new(EventOpCode.LockAll),Apply("PLAYER","walk_slow_right"),Apply(Actor,"walk_fast_up"),new(EventOpCode.WaitMovement,Target:"LAST_MOVED"),
     new(EventOpCode.WaitMovement,Target:"LAST_MOVED"),new(EventOpCode.Message,"OldaleTown_Text_WaitDontComeInHere"),new(EventOpCode.CloseMessage),new(EventOpCode.ReleaseAll),new(EventOpCode.End)));
 Enter(s);while(s.Snapshot.Tick<24)s.Tick(null);return s.Snapshot.X==0&&s.Events!.Snapshot.Phase=="SuspendedForChoice";
});
Check("Wait-all explicitly waits for both requests",()=>
{
 var s=Session(Controlled(new(EventOpCode.LockAll),Apply("PLAYER","walk_right"),Apply(Actor,"walk_fast_up"),new(EventOpCode.WaitMovementAll),new(EventOpCode.ReleaseAll),new(EventOpCode.End)));
 Enter(s);while(s.Snapshot.Tick<31)s.Tick(null);bool pending=s.Events!.IsActive;s.Tick(null);return pending&&!s.Events.IsActive&&s.Snapshot.X==1;
});
Check("Movement completed before wait resumes without an extra tick",()=>
{
 var s=Session(Controlled(new(EventOpCode.LockAll),Apply(Actor,"walk_fast_up"),new(EventOpCode.Delay,Value:16),new(EventOpCode.WaitMovement,Target:Actor),new(EventOpCode.ReleaseAll),new(EventOpCode.End)));
 Enter(s);while(s.Snapshot.Tick<32)s.Tick(null);return !s.Events!.IsActive&&s.Events.Snapshot.ReleaseCount==1&&s.Actors.Single(a=>a.LocalId==Actor).Y==8;
});
Check("Scheduler invalidation cannot strand a waiting event",()=>
{
 var h=Harness();h.Scheduler.ApplyProgram("test",Actor,Program("walk_up"));h.Scheduler.InvalidateObject(Actor);
 bool rejected=Reject(()=>h.Scheduler.AdvanceClock("test",1));h.Scheduler.CancelExecution("test");return rejected&&!h.Scheduler.HasActive("test");
});
Check("Failed coordinate execution is not permanently consumed",()=>
{
 // A locked held NPC may now enter the source's signed map-padding strip.
 // Use an actual blocked interior destination to preserve this recovery test;
 // leaving y=0 no longer represents a failure in the original controller.
 var blocked=maps.Find(Map)!.Cells.First(c=>c.Collision!=0&&c.Y>0&&c.Y+1<maps.Find(Map)!.Height);
 var h=Harness(0,10);var e=new WorldEventSession(h.World,h.Objects,content);
 h.Objects.SetObjectPermanentPosition(h.World,Actor,(ushort)blocked.X,(ushort)(blocked.Y+1));
 e.PositionEntered(1);e.Tick(1,null);bool failed=e.Snapshot is{Active:false,Phase:"Failed",ReleaseCount:1};
 h.Objects.SetObjectPermanentPosition(h.World,Actor,8,9);e.Tick(2,null);e.PositionEntered(2);
 return failed&&e.IsActive&&e.Snapshot.ExecutionId=="event-0002"&&e.Snapshot.LockCount==2;
});
Check("A source NPC cannot walk through the player",()=>{var h=Harness(8,8);h.Scheduler.ApplyProgram("test",Actor,Program("walk_up"));return Reject(()=>h.Scheduler.AdvanceClock("test",1))&&h.Objects.Find(Actor)!.Y==9;});
Check("Selected object target cannot be invented for coordinate events",()=>{var s=Session(Controlled(new(EventOpCode.LockAll),Apply("SELECTED","walk_up"),new(EventOpCode.End)));Enter(s);return s.Events!.Snapshot is{Phase:"Failed",ReleaseCount:1,Active:false};});

var replay=JsonSerializer.Deserialize<MovementReplayDefinition>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/Fixtures/movement-057-replay.json")))!;
var session=Session();var held=new HashSet<string>();var frames=new List<MovementReplayFrame>();
for(int tick=1;tick<=replay.TotalTicks;tick++)
{
 foreach(var input in replay.Inputs.Where(i=>i.Tick==tick))
 {
  if(input.Pressed)held.Add(input.Key);else held.Remove(input.Key);
  if(input.Key=="Z"&&input.Pressed)EventProductCommands.Activate(session);
 }
 Facing? direction=held.Contains("Left")?Facing.Left:held.Contains("Right")?Facing.Right:null;
 session.Tick(direction);frames.Add(new(session.Snapshot,session.Events!.Snapshot,session.Actors,session.Events.MovementPoses,session.Events.ProgramCounter));
}
Check("Source-authentic replay repeats event and restores movement",()=>session.Snapshot is{Map:Map,X:2,Y:10,CompletedSteps:3,Transitions:0}&&session.Events!.Snapshot is{Active:false,LockCount:2,ReleaseCount:2});
Check("Replay NPC returns original cell without duplication",()=>session.Actors.Single(a=>a.LocalId==Actor)is{X:8,Y:9}&&frames.All(f=>f.Actors.Select(a=>a.Map+":"+a.LocalId).Distinct().Count()==f.Actors.Count));
Check("Source event changes no story flag or variable",()=>session.Events!.Snapshot.Flags.SequenceEqual(startup.Flags.Order(StringComparer.Ordinal))&&session.Events.Snapshot.Variables.All(v=>v.Id=="VAR_PLAYER_GENDER"&&v.Value==0));
File.WriteAllText(Path.Combine(output,"tests.json"),JsonSerializer.Serialize(new{status=failures==0?"UNIT_TESTED":"FAIL",scenarios=reports.Count,failures,tests=reports},options));
File.WriteAllText(Path.Combine(output,"movement-replay.json"),JsonSerializer.Serialize(new{frames,signals=session.Events!.Signals,movement_signals=session.Events.MovementSignals,final=frames[^1]},options));
Console.WriteLine($"MOVEMENT_TESTS scenarios={reports.Count} failures={failures} ticks={frames.Count} locks={session.Events.Snapshot.LockCount} releases={session.Events.Snapshot.ReleaseCount}");
return failures==0?0:1;

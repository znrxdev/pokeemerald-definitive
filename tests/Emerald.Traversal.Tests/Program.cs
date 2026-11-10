using System.Text.Json;
using Emerald.Application;
using Emerald.MapImport;
using Emerald.World;

if(args.Length is < 1 or > 2)throw new ArgumentException("Expected workspace root [evidence output]");
string root=Path.GetFullPath(args[0]);
var reports=new List<object>();int failures=0;
void Check(string name,Func<bool> action){try{bool pass=action();reports.Add(new{name,status=pass?"PASS":"FAIL"});if(!pass){failures++;Console.WriteLine("FAIL "+name);}}catch(Exception e){reports.Add(new{name,status="FAIL",error=e.ToString()});failures++;Console.WriteLine("FAIL "+name+" "+e.Message);}}
bool Reject(Action action){try{action();return false;}catch(Exception e)when(e is InvalidDataException or InvalidOperationException or ArgumentException){return true;}}
ImportedMap Read(string name)=>JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/Imported",name,"map.json")))!;
var imported=new[]{Read("LittlerootTown"),Read("Route101"),Read("OldaleTown")};
var maps=imported.Select(ImportedWorldAdapter.Adapt).ToArray();var catalogue=new WorldMapCatalogue(maps);
WorldState World(ushort x=6,ushort y=10,Facing d=Facing.Up)=>new("MAP_ROUTE101",x,y,d,catalogue);
var route=maps[1];
WorldMapCatalogue Alter(string id,int x,int y,Func<WorldCell,WorldCell> alter)
 =>new(maps.Select(m=>m.Id!=id?m:m with{Cells=Array.AsReadOnly(m.Cells.Select(c=>c.X==x&&c.Y==y?alter(c):c).ToArray())}));
foreach(var pair in imported.Zip(maps))
{
 var (source,target)=pair;
 Check(source.Name+" lossless geometry + raw layout bits + attributes",()=>source.Cells.All(c=>target.Cell(c.X,c.Y) is {} w && w.Raw==c.Raw && w.Collision==c.Collision && w.Elevation==c.Elevation && w.MetatileId==c.MetatileId && w.RawAttributes==source.Metatiles.Single(m=>m.Id==c.MetatileId).RawAttributes));
 Check(source.Name+" header/layout/provenance retained",()=>target.OriginalHeaderJson==source.Header.GetRawText() && target.OriginalLayoutJson==source.Layout.GetRawText() && target.ProvenanceJson==JsonSerializer.Serialize(source.Sources));
}
Check("Unknown metatile rejected",()=>Reject(()=>ImportedWorldAdapter.Adapt(imported[0] with{Metatiles=[]})));
Check("Corrupt raw geometry rejected",()=>Reject(()=>ImportedWorldAdapter.Adapt(imported[0] with{Cells=imported[0].Cells.Select((c,i)=>i==0?c with{Collision=(c.Collision+1)%4}:c).ToArray()})));
Check("Eight graphic gaps preserve 400 logical cells",()=>imported[0].SourceGaps.Length==8 && maps[0].Cells.Count==400 && maps[0].Cell(4,13)!.Raw==imported[0].Cells[13*20+4].Raw);
Check("Free cell TRV-001",()=>{var w=World();return w.Move(Facing.Up)==WorldMovementResult.Moved && w.Position==new MapPosition("MAP_ROUTE101",6,9);});
Check("Turn only TRV-003",()=>{var s=new TraversalSession(catalogue,"MAP_ROUTE101",6,10);s.Tick(Facing.Up);return s.Snapshot.X==6 && s.Snapshot.Y==10 && s.Snapshot.Facing==Facing.Up && s.Snapshot.Phase=="Turning";});
Check("Actual source solid blocks (Town12,8)",()=>{var w=new WorldState("MAP_LITTLEROOT_TOWN",11,8,Facing.Right,catalogue);return w.Move(Facing.Right)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.Terrain && w.Position.X==11;});
Check("TRV-002 source premise discrepancy: collision=0, youngster occupancy",()=>{var w=World(15,8,Facing.Right);return route.Cell(16,8)!.Collision==0 && w.Move(Facing.Right)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.Object;});
Check("Same elevation compatible",()=>TerrainRules.ElevationsMeet(3,3));
Check("Elevation mismatch TRV-004 controlled fixture",()=>{var w=new WorldState(route.Id,6,10,Facing.Up,Alter(route.Id,6,9,c=>c with{Elevation=2}));return w.Move(Facing.Up)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.Elevation && w.Position.Y==10;});
// ObjectEventUpdateElevation preserves previousElevation on transition(0);
// PlayerGetElevation returns that previous level, not currentElevation(0).
// The former expectation of 0 encoded the old C# defect (R131 evidence).
Check("Source transition zero preserves previous player elevation",()=>{var w=new WorldState(route.Id,6,10,Facing.Up,Alter(route.Id,6,9,c=>c with{Elevation=0}));return w.Move(Facing.Up)==WorldMovementResult.Moved && w.Elevation==3;});
Check("Multi-level destination retains prior elevation",()=>{var w=new WorldState(route.Id,6,10,Facing.Up,Alter(route.Id,6,9,c=>c with{Elevation=15}));return w.Move(Facing.Up)==WorldMovementResult.Moved && w.Elevation==3;});
Check("Directional source blocks leaving east",()=>{var w=new WorldState(route.Id,6,10,Facing.Right,Alter(route.Id,6,10,c=>c with{Behavior=0x30}));return w.Move(Facing.Right)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.Directional;});
Check("Directional destination west edge blocks east entry",()=>{var w=new WorldState(route.Id,6,10,Facing.Right,Alter(route.Id,7,10,c=>c with{Behavior=0x31}));return w.Move(Facing.Right)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.Directional;});
Check("Directional east edge permits east entry",()=>{var w=new WorldState(route.Id,6,10,Facing.Right,Alter(route.Id,7,10,c=>c with{Behavior=0x30}));return w.Move(Facing.Right)==WorldMovementResult.Moved;});
Check("Unknown behavior fails closed",()=>{var w=new WorldState(route.Id,6,10,Facing.Up,Alter(route.Id,6,9,c=>c with{Behavior=254}));return w.Move(Facing.Up)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.UnsupportedMode;});
Check("Corrupt metadata fails closed",()=>{var w=new WorldState(route.Id,6,10,Facing.Up,Alter(route.Id,6,9,c=>c with{Behavior=1000}));return w.Move(Facing.Up)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.UnsupportedMetadata;});
Check("Surf behavior explicitly unsupported",()=>{var w=new WorldState(route.Id,6,10,Facing.Up,Alter(route.Id,6,9,c=>c with{Behavior=0x10}));return w.Move(Facing.Up)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.UnsupportedMode;});
Check("Absent map no permissive fallback",()=>{var w=new WorldState("UNKNOWN",0,0);return w.Move(Facing.Up)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.UnsupportedMetadata;});
Check("Invalid direction no orientation/position mutation",()=>{var w=World();var before=w.Snapshot();return w.Move((Facing)99)==WorldMovementResult.BlockedByBoundary && w.Position==before.Position && w.Facing==before.Facing;});
Check("Dynamic NPC occupancy TRV-006",()=>{var w=World();w.SetDynamicObjectPosition("fixture",route.Id,6,9);return w.Move(Facing.Up)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.Object;});
Check("Hidden dynamic object no longer occupies",()=>{var w=World();w.SetDynamicObjectPosition("fixture",route.Id,6,9);w.HideDynamicObject("fixture");return w.Move(Facing.Up)==WorldMovementResult.Moved;});
Check("Source hide-flag polarity",()=>{var w=World(6,14,Facing.Right);w.SetFlag("FLAG_HIDE_ROUTE_101_BIRCH_STARTERS_BAG");return w.Move(Facing.Right)==WorldMovementResult.Moved;});
Check("Registry refresh hide flag removes occupancy",()=>{var w=World();var reg=new NativeObjectRegistry();var def=new SourceObjectEvent(route.Id,"TEST","GFX",6,9,Facing.Down,"MOVEMENT_TYPE_FACE_DOWN","","","fixture","FLAG_TEST");reg.EnterMap(route.Id,w,[def]);bool occupied=reg.IsOccupied(route.Id,6,9);w.SetFlag("FLAG_TEST");reg.RefreshVisibility(w);return occupied && !reg.IsOccupied(route.Id,6,9) && w.Move(Facing.Up)==WorldMovementResult.Moved;});
Check("Nonconnected boundary blocks",()=>{var w=new WorldState("MAP_LITTLEROOT_TOWN",0,10,Facing.Left,catalogue);return w.Move(Facing.Left)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.Boundary;});
Check("Town north actual connection",()=>{var w=new WorldState("MAP_LITTLEROOT_TOWN",10,0,Facing.Up,catalogue);return w.Move(Facing.Up)==WorldMovementResult.Warped && w.Position==new MapPosition(route.Id,10,19) && w.WarpCount==1;});
Check("Route south actual connection",()=>{var w=World(10,19,Facing.Down);return w.Move(Facing.Down)==WorldMovementResult.Warped && w.Position==new MapPosition("MAP_LITTLEROOT_TOWN",10,0);});
Check("TRV-007 invalid source premise: Route6,0 is solid",()=>route.Cell(6,0)!.Collision==1);
Check("Oldale north through actual free edge",()=>{var w=World(10,0);return w.Move(Facing.Up)==WorldMovementResult.Warped && w.Position==new MapPosition("MAP_OLDALE_TOWN",10,19);});
Check("Oldale return through actual free edge",()=>{var w=new WorldState("MAP_OLDALE_TOWN",10,19,Facing.Down,catalogue);return w.Move(Facing.Down)==WorldMovementResult.Warped && w.Position==new MapPosition(route.Id,10,0);});
Check("Unavailable destination blocked",()=>{var cat=new WorldMapCatalogue([maps[1]]);var w=new WorldState(route.Id,6,0,Facing.Up,cat);return w.Move(Facing.Up)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.UnsupportedDestination;});
Check("Connected destination collision validated",()=>{var w=new WorldState("MAP_LITTLEROOT_TOWN",10,0,Facing.Up,Alter(route.Id,10,19,c=>c with{Collision=1}));return w.Move(Facing.Up)==WorldMovementResult.BlockedByBoundary && w.CurrentMap=="MAP_LITTLEROOT_TOWN" && w.WarpCount==0;});
Check("Offset no silent clamping",()=>{var town=maps[0] with{Connections=[new(route.Id,Facing.Up,11)]};var w=new WorldState(town.Id,10,0,Facing.Up,new WorldMapCatalogue([town,route]));return w.Move(Facing.Up)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.Boundary;});
Check("Historical state2 gate opt-in TRV-009",()=>{var w=World(6,0);w.EnableHistoricalRoute101Gate=true;w.SetVar("VAR_ROUTE101_STATE",2);return w.Move(Facing.Up)==WorldMovementResult.BlockedByBoundary && w.LastMovementBlockReason==WorldMovementBlockReason.StoryGate;});
Check("Scheduler actual PLAYER step TRV-010 subset",()=>{var w=World(6,13);var sch=new NativeMovementScheduler(w);var req=sch.Apply("e","PLAYER",Facing.Up,1);var outcome=sch.TryTick("e",req.Token);return outcome.Outcome==NativeMovementOutcome.Moved && sch.IsComplete("e",req.Token) && w.Position==new MapPosition(route.Id,6,12);});
Check("Stale execution/cancel token TRV-012",()=>{var w=World(6,13);var sch=new NativeMovementScheduler(w);var req=sch.Apply("old","PLAYER",Facing.Up,1);bool rejected=sch.TryTick("new",req.Token).Outcome==NativeMovementOutcome.InvalidTarget;sch.Cancel("old",req.Token);return rejected && sch.TryTick("old",req.Token).Outcome==NativeMovementOutcome.InvalidTarget && w.Position.Y==13;});
Check("Scheduler duplicate movement owner rejected",()=>{var w=World();var sch=new NativeMovementScheduler(w);sch.Apply("a","PLAYER",Facing.Up,1);return Reject(()=>sch.Apply("a","PLAYER",Facing.Up,1));});
Check("Busy/transition command rejected",()=>{var s=new TraversalSession(catalogue,"MAP_LITTLEROOT_TOWN",10,0,Facing.Up);s.Tick(Facing.Up);var a=s.Snapshot;return a.Phase=="Transition" && !s.TryCommand(Facing.Down) && s.Snapshot==a;});
Check("PositionEntered and transition only at completion",()=>{var s=new TraversalSession(catalogue,"MAP_LITTLEROOT_TOWN",10,0,Facing.Up);for(int i=0;i<15;i++)s.Tick(Facing.Up);bool before=s.Signals.All(e=>e.Kind!="PositionEntered" && e.Kind!="MapTransitioned");s.Tick(null);return before && s.Signals.Count(e=>e.Kind=="MapTransitioned")==1 && s.Signals.Count(e=>e.Kind=="PositionEntered")==1;});
Check("Source coord trigger recognized once at completed entry",()=>{var s=new TraversalSession(catalogue,route.Id,10,18,Facing.Down,new Dictionary<string,int>{{"VAR_ROUTE101_STATE",1}});for(int i=0;i<16;i++)s.Tick(Facing.Down);for(int i=0;i<40;i++)s.Tick(null);return s.Snapshot.Y==19 && s.Signals.Count(e=>e.Kind=="CoordTriggerRecognized")==1 && s.Signals.Single(e=>e.Kind=="CoordTriggerRecognized").Detail.Contains("executor NOT_RUN",StringComparison.Ordinal);});
Check("TRV-011 source discrepancy explicit",()=>!route.CoordEvents.Any(e=>e.X==10 && e.Y==13) && route.Objects.Any(o=>o.X==10 && o.Y==13));
Check("Warp recognized without unimplemented interior teleport",()=>{var s=new TraversalSession(catalogue,"MAP_LITTLEROOT_TOWN",5,9,Facing.Up);s.Tick(Facing.Up);return s.Signals.Any(e=>e.Kind=="WarpRecognized") && s.Snapshot.Map=="MAP_LITTLEROOT_TOWN" && s.Snapshot.Y==9;});

var replay=JsonSerializer.Deserialize<TraversalReplay>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/Fixtures/traversal-replay.json")))!;
(TraversalSession Session,List<TraversalSnapshot> Frames) Replay(){var s=new TraversalSession(catalogue);var frames=new List<TraversalSnapshot>();Facing? held=null;foreach(int tick in Enumerable.Range(1,replay.TotalTicks)){foreach(var input in replay.Inputs.Where(i=>i.Tick==tick))held=input.Direction is null?null:Enum.Parse<Facing>(input.Direction);frames.Add(s.Tick(held));}return(s,frames);}
var first=Replay();var second=Replay();
Check("Replay every tick deterministic",()=>first.Frames.SequenceEqual(second.Frames) && first.Session.Signals.SequenceEqual(second.Session.Signals));
using var expected=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"tests/fixtures/traversal-expected.json")));
var expectedSteps=expected.RootElement.GetProperty("completed_steps").EnumerateArray().ToArray();
var actualSteps=first.Session.Signals.Where(s=>s.Kind=="PositionEntered").ToArray();
Check("138 steps against independent binary-source route",()=>expectedSteps.Length==actualSteps.Length && expectedSteps.Zip(actualSteps).All(p=>p.First.GetProperty("Map").GetString()==p.Second.Map && p.First.GetProperty("X").GetInt32()==p.Second.X && p.First.GetProperty("Y").GetInt32()==p.Second.Y && p.First.GetProperty("CompletedAtTick").GetInt64()==p.Second.Tick));
Check("Six transitions exactly once",()=>first.Session.Signals.Count(s=>s.Kind=="MapTransitioned")==6 && first.Session.Snapshot.Transitions==6 && first.Session.Signals.Where(s=>s.Kind=="MapTransitioned").Select(s=>s.StepId).Distinct().Count()==6);
Check("Replay solid attempt rejected",()=>first.Session.Signals.Any(e=>e.Kind=="Blocked" && e.Detail=="Terrain"));
Check("Replay returns to initial map/cell",()=>first.Session.Snapshot is{Map:"MAP_LITTLEROOT_TOWN",X:10,Y:10,Phase:"Idle"});
var output=args.Length==2?Path.GetFullPath(args[1]):Path.Combine(root,"evidence/headless");Directory.CreateDirectory(output);
void Write(string name,object data)=>File.WriteAllText(Path.Combine(output,name),JsonSerializer.Serialize(data,new JsonSerializerOptions{WriteIndented=true}));
Write("tests.json",new{status=failures==0?"PASS":"FAIL",tests=reports.Count,failures,cases=reports});
Write("replay.json",new{method="Application fixed-tick input; no Godot",frames=first.Frames,signals=first.Session.Signals,checkpoints=first.Session.Checkpoints,final=first.Session.Snapshot});
// Consume 047's actual fixtures. Keep provisional/full-script cases separate from the 52 scenario checks above.
using var oracleDocument=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"references/EMERALD-CSHARP-WORLD-TRAVERSAL-CONTRACT-047/10_INDEPENDENT-TRAVERSAL-ORACLES.json")));
var oracleResults=new List<object>();
foreach(var item in oracleDocument.RootElement.GetProperty("cases").EnumerateArray())
{
    string id=item.GetProperty("case_id").GetString()!;string status="PARTIAL",detail="",evidence="evidence/headless/tests.json";bool? verified=null;
    var initial=item.GetProperty("initial_world_state");var xy=initial.GetProperty("position").EnumerateArray().Select(e=>e.GetInt32()).ToArray();
    string mapName=initial.GetProperty("map").GetString()!;var map=maps.SingleOrDefault(m=>m.Name==mapName);
    var facing=Enum.Parse<Facing>(initial.GetProperty("direction").GetString()!,true);
    if(id is "TRV-001" or "TRV-003" or "TRV-004" or "TRV-006")
    {
        var data=id=="TRV-004"?Alter(map!.Id,xy[0],xy[1]-1,c=>c with{Elevation=(byte)item.GetProperty("map_metadata").GetProperty("destinationElevation").GetInt32()}):catalogue;
        MapPosition actual;Facing actualFacing;
        if(id=="TRV-003"){var s=new TraversalSession(data,map!.Id,(ushort)xy[0],(ushort)xy[1],facing);s.Tick(Facing.Up);actual=new(s.Snapshot.Map,(ushort)s.Snapshot.X,(ushort)s.Snapshot.Y);actualFacing=s.Snapshot.Facing;}
        else{var w=new WorldState(map!.Id,(ushort)xy[0],(ushort)xy[1],facing,data);if(id=="TRV-006")foreach(var o in item.GetProperty("object_state").EnumerateArray()){var p=o.GetProperty("position").EnumerateArray().Select(e=>e.GetInt32()).ToArray();w.SetDynamicObjectPosition(o.GetProperty("id").GetString()!,map.Id,(ushort)p[0],(ushort)p[1]);}w.Move(Facing.Up);actual=w.Position;actualFacing=w.Facing;}
        var pExpected=item.GetProperty("expected_position").EnumerateArray().Select(e=>e.GetInt32()).ToArray();verified=actual.X==pExpected[0] && actual.Y==pExpected[1] && actual.Map==map!.Id && actualFacing==Enum.Parse<Facing>(item.GetProperty("expected_direction").GetString()!,true);
        status=verified.Value?"UNIT_TESTED":"FAIL";detail="Fixture 047 read directly; coordinate/direction expectation matched. No claim of C runtime equivalence.";
    }
    else if(id=="TRV-012")
    {var w=new WorldState(map!.Id,(ushort)xy[0],(ushort)xy[1],facing,catalogue);var scheduler=new NativeMovementScheduler(w);var req=scheduler.Apply("old","PLAYER",Facing.Up,1);verified=scheduler.TryTick("new",req.Token).Outcome==NativeMovementOutcome.InvalidTarget && w.Position.X==xy[0] && w.Position.Y==xy[1];status=verified.Value?"UNIT_TESTED":"FAIL";detail="Wrong-execution fixture rejected; cancellation additionally covered by scenario test.";}
    else detail=id switch
    {
        "TRV-002"=>"SOURCE_DISCREPANCY: destination (16,8) has collision 0 and Youngster. Outcome blocked by object, not the asserted static collision.",
        "TRV-005"=>"047 expects UNKNOWN final position. Transition elevation predicate unit-tested in controlled fixture; full oracle remains PARTIAL.",
        "TRV-007"=>"SOURCE_DISCREPANCY: source Route101(6,0) raw1492/collision1/elevation0; actual validated crossing uses free edge (10,0).",
        "TRV-008"=>"NOT_TESTED: BirchLab interior not imported. Warp metadata recognized and unsupported entry blocks without teleport.",
        "TRV-009"=>"Historical state2 gate unit-tested opt-in. Story/source equivalence pending; fixture source (6,0) solid. Not enabled in diagnostic traversal.",
        "TRV-010"=>"Scheduler movement/token completed at (6,12), but ScriptSuspended/ScriptResumed NOT_TESTED: executor is outside 049.",
        "TRV-011"=>"SOURCE_DISCREPANCY: no coord event at (10,13); Zigzagoon occupies it. Real rescue trigger at (10,19), var1. Recognition tested, ScriptStarted NOT_RUN.",
        _=>"Unmapped oracle; NOT_TESTED"
    };
    if(id=="TRV-008")status="NOT_TESTED";
    if(verified==false)failures++;
    oracleResults.Add(new{case_id=id,status,verified,detail,evidence,original_status=item.GetProperty("status").GetString()});
}
Write("oracles047.json",new{method="Original 047 JSON fixtures consumed; unproven premises/full narrative cases retained PARTIAL or NOT_TESTED; not added to scenario test count",cases=oracleResults});
Console.WriteLine($"Traversal tests={reports.Count} failures={failures}; replay steps={first.Session.Snapshot.CompletedSteps} transitions={first.Session.Snapshot.Transitions}");
Environment.ExitCode=failures==0?0:1;

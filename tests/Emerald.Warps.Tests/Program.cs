using Emerald.Application;
using Emerald.MapImport;
using Emerald.World;
using System.Text.Json;

string root=Path.GetFullPath(args[0]),output=Path.GetFullPath(args[1]);Directory.CreateDirectory(output);
var options=new JsonSerializerOptions{WriteIndented=true};
var names=JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/WorldMaps.json")))!;
var imported=names.Select(n=>JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/Imported",n,"map.json")))!).ToArray();
var maps=new WorldMapCatalogue(imported.Select(ImportedWorldAdapter.Adapt));
var original=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/Events/source-events.json")),EventContentCatalog.JsonOptions)!;
var interiors=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/Events/interior-events-054.json")),EventContentCatalog.JsonOptions)!;
var content=new EventContentCatalog(new(1,original.Events.Concat(interiors.Events).ToArray(),original.Dialogues.Concat(interiors.Dialogues).DistinctBy(d=>d.Id).ToArray(),original.MacroSourceSha256));
var startup=JsonSerializer.Deserialize<InteriorStartupState>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/InteriorVisibility.json")))!;
const string Town="MAP_LITTLEROOT_TOWN",Lab="MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB";
TraversalSession Session(string map=Town,ushort x=7,ushort y=17,Facing facing=Facing.Up,Func<WorldMap,WarpResourceStatus>? loader=null,WorldMapCatalogue? data=null)
    =>new(data??maps,map,x,y,facing,eventContent:content,warpResources:loader??(_=>WarpResourceStatus.Available));
WorldMapCatalogue Alter(string id,Func<WorldMap,WorldMap> change)=>new(maps.Maps.Select(m=>m.Id==id?change(m):m));
WarpResolution Resolve(WorldMapCatalogue? data=null)=>WorldWarpResolver.Resolve(data??maps,new(Town,7,16),0,Facing.Up);
var reports=new List<object>();int failures=0;
void Check(string name,Func<bool> action)
{
    try{bool pass=action();reports.Add(new{name,status=pass?"PASS":"FAIL"});if(!pass){failures++;Console.WriteLine("FAIL "+name);}}
    catch(Exception ex){failures++;reports.Add(new{name,status="FAIL",error=ex.ToString()});Console.WriteLine("FAIL "+name+" "+ex.Message);}
}
foreach(var m in imported.Skip(3))
{
    Check(m.Name+" original header + layout + raw cells + metatile attributes retained",()=>
    {
        var source=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"content/original/data/maps",m.Name,"map.json")));
        byte[] raw=File.ReadAllBytes(Path.Combine(root,"content/original",m.Layout.GetProperty("blockdata_filepath").GetString()!));
        return System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(source.RootElement.GetRawText()),System.Text.Json.Nodes.JsonNode.Parse(m.Header.GetRawText())) && m.Cells.All(c=>c.Raw==System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan((c.Y*m.Width+c.X)*2,2)))
            && m.SourceGaps.Length==0;
    });
}
Check("Town warp index2 resolves Lab index0, original cell6,12 Up elevation0",()=>Resolve().Warp is{SourceWarpId:2,DestinationMap:Lab,DestinationWarpId:0,WarpPosition:{X:6,Y:12},ArrivalPosition:{X:6,Y:12},Facing:Facing.Up,Elevation:0});
foreach(int x in new[]{6,7})Check("Shared Lab exit "+x+",12 resolves Town index2 then forced step7,17 Down",()=>
    WorldWarpResolver.Resolve(maps,new(Lab,(ushort)x,12),0,Facing.Down).Warp is{DestinationMap:Town,DestinationWarpId:2,WarpPosition:{X:7,Y:16},ArrivalPosition:{X:7,Y:17},Facing:Facing.Down,SpawnPolicy:"OriginalDoorForcedStepDown"});
Check("Missing source warp rejects",()=>!WorldWarpResolver.Resolve(maps,new(Town,7,17),0,Facing.Up).Accepted);
Check("Source elevation mismatch rejects",()=>!Resolve(Alter(Town,m=>m with{Warps=m.Warps.Select((w,i)=>i==2?w with{RawJson="{\"elevation\":7}"}:w).ToArray()})).Accepted);
Check("Missing map rejects",()=>Resolve(new(maps.Maps.Where(m=>m.Id!=Lab))).Reason.StartsWith("DestinationMapMissing"));
Check("Invalid destination ID rejects",()=>Resolve(Alter(Town,m=>m with{Warps=m.Warps.Select((w,i)=>i==2?w with{DestinationWarpId=99}:w).ToArray()})).Reason=="DestinationWarpIdInvalid");
Check("Missing layout rejects",()=>Resolve(Alter(Lab,m=>m with{OriginalLayoutJson="{}"})).Reason=="DestinationLayoutMissing");
Check("Mismatched layout rejects",()=>Resolve(Alter(Lab,m=>m with{OriginalLayoutJson=m.OriginalLayoutJson.Replace("\"width\": 13","\"width\": 14")})).Reason=="DestinationLayoutMismatch");
Check("Invalid target coordinate rejects without 0,0 fallback",()=>Resolve(Alter(Lab,m=>m with{Warps=m.Warps.Select((w,i)=>i==0?w with{X=99}:w).ToArray()})).Reason=="DestinationCoordinatesInvalid");
Check("Target collision rejects",()=>Resolve(Alter(Lab,m=>m with{Cells=m.Cells.Select(c=>c.X==6&&c.Y==12?c with{Collision=1}:c).ToArray()})).Reason=="DestinationCollision");
Check("Unsupported warp behavior rejects",()=>Resolve(Alter(Lab,m=>m with{Cells=m.Cells.Select(c=>c.X==6&&c.Y==12?c with{Behavior=0x67}:c).ToArray()})).Reason=="DestinationWarpBehaviorUnsupported");
Check("Door south/side entry blocked",()=>{var s=Session(x:6,y:16,facing:Facing.Right,data:Alter(Town,m=>m with{Cells=m.Cells.Select(c=>c.X==6&&c.Y==16?c with{Collision=0}:c).ToArray()}));new ReplayDriver(s).Step(Facing.Right);return s.Snapshot.Map==Town&&s.Snapshot.X==6&&s.Snapshot.Transitions==0;});
Check("Transition only after16 logical ticks",()=>{var s=Session();for(int i=0;i<15;i++)s.Tick(Facing.Up);bool before=s.WarpSnapshot.Sequence==0;s.Tick(Facing.Up);return before&&s.WarpSnapshot is{Phase:"Preparing",Sequence:1}&&s.Snapshot.Map==Town;});
Check("Input/interact blocked during transition",()=>{var s=Session();for(int i=0;i<16;i++)s.Tick(Facing.Up);return !s.TryCommand(Facing.Left)&&!s.Interact().Accepted;});
Check("Held input cannot bounce or duplicate",()=>{var s=Session();for(int i=0;i<120;i++)s.Tick(Facing.Up);return s.Snapshot.Map==Lab&&s.Snapshot.X==6&&s.Snapshot.Y==12&&s.Snapshot.Transitions==1&&s.WarpSnapshot.RequiresNeutralInput;});
foreach(string reason in new[]{"GraphicResourceMissing","LayoutResourceMissing","LoadAborted"})Check(reason+" recovers prior source position and objects",()=>
{
    var s=Session(loader:_=>new(false,reason));var actors=s.Actors.ToArray();for(int i=0;i<100;i++)s.Tick(Facing.Up);
    return s.Snapshot.Map==Town&&s.Snapshot.X==7&&s.Snapshot.Y==17&&s.Snapshot.Transitions==0&&s.WarpSnapshot.LastResult==reason&&s.Actors.SequenceEqual(actors)&&s.WarpSnapshot.RequiresNeutralInput;
});
Check("Loader exception rolls back and releases",()=>{var s=Session(loader:_=>throw new IOException("controlled failure"));for(int i=0;i<40;i++)s.Tick(Facing.Up);return s.Snapshot.Map==Town&&s.Snapshot.Y==17&&!s.WarpSnapshot.InputLocked&&s.WarpSnapshot.LastResult.StartsWith("ResourceLoadFailed");});
Check("Missing destination preserves map without provider invocation",()=>{bool called=false;var s=Session(data:new(maps.Maps.Where(m=>m.Id!=Lab)),loader:_=>{called=true;return WarpResourceStatus.Available;});new ReplayDriver(s).Step(Facing.Up);return !called&&s.Snapshot.Map==Town&&s.Snapshot.Y==17;});
Check("Arrival object blocks atomic commit",()=>
{
    var data=Alter(Lab,m=>m with{Objects=m.Objects.Append(m.Objects[0] with{LocalId="TEST_ONLY_ARRIVAL_OBSTRUCTION",X=6,Y=12,Elevation=0}).ToArray()});var s=Session(data:data);new ReplayDriver(s).Step(Facing.Up);
    return s.Snapshot.Map==Town&&s.Snapshot.Y==17&&s.WarpSnapshot.LastResult=="ArrivalObjectBlocked";
});
Check("Narrative owner forbids movement/warp",()=>{var s=Session(x:14,y:18);s.Interact();for(int i=0;i<40;i++)s.Tick(Facing.Up);return s.Events!.IsActive&&s.Snapshot.X==14&&s.Snapshot.Y==18&&s.WarpSnapshot.Sequence==0;});
Check("Original sign flag retained during input lock",()=>{var s=Session(x:15,y:14);s.Interact();return s.Events!.Snapshot.Flags.Contains("FLAG_SAFE_FOLLOWER_MOVEMENT")&&!s.TryCommand(Facing.Left);});
Check("Legacy non-narrative profile still rejects warp door",()=>{var s=new TraversalSession(maps,Town,7,17,Facing.Up,eventContent:content);new ReplayDriver(s).Step(Facing.Up);return s.Snapshot.Map==Town&&s.Snapshot.Y==17;});

Check("Controlled coordinate event owns door step before warp",()=>
{
    var data=Alter(Town,m=>m with{CoordEvents=m.CoordEvents.Append(new WorldCoordEvent(99,7,16,0,"VAR_TEST_ONLY_PRIORITY",0,"LittlerootTown_EventScript_TownSign","{}")).ToArray()});
    var session=Session(data:data);for(int i=0;i<40;i++)session.Tick(Facing.Up);
    return session.Events!.IsActive&&session.Events.Snapshot.EventId=="LittlerootTown_EventScript_TownSign"&&session.WarpSnapshot.Sequence==0&&session.Snapshot.Map==Town;
});
Check("Controlled unsupported coordinate candidate cannot be bypassed by warp",()=>
{
    var data=Alter(Town,m=>m with{CoordEvents=m.CoordEvents.Append(new WorldCoordEvent(99,7,16,0,"VAR_TEST_ONLY_PRIORITY",0,"TEST_ONLY_UNAVAILABLE_EVENT","{}")).ToArray()});
    var session=Session(data:data);for(int i=0;i<16;i++)session.Tick(Facing.Up);
    return !session.Events!.IsActive&&session.Events.Signals.Any(e=>e.Kind=="EventBlocked")&&session.WarpSnapshot.Sequence==0&&session.Snapshot.Map==Town;
});
Check("Failed preparation permits source-authentic retry after neutral",()=>
{
    bool available=false;var session=Session(loader:_=>new(available,"ControlledAvailability"));var replay=new ReplayDriver(session);
    replay.Step(Facing.Up);bool preserved=session.Snapshot is{Map:Town,X:7,Y:17,Transitions:0};available=true;replay.Wait(2);replay.Step(Facing.Up);
    return preserved&&session.Snapshot is{Map:Lab,X:6,Y:12,Transitions:1};
});
Check("Stale resolved warp cannot commit twice",()=>
{
    var world=new WorldState(Town,7,16,Facing.Up,maps);var warp=Resolve().Warp!;
    return world.TryCommitWarp(warp,out _)&&!world.TryCommitWarp(warp,out _)&&world.CurrentMap==Lab&&world.WarpCount==1;
});
Check("Decoratable floor B5/C3 retains authentic collision/elevation",()=>
{
    var a=maps.Find("MAP_LITTLEROOT_TOWN_MAYS_HOUSE_2F")!.Cell(1,3)!;
    var b=maps.Find("MAP_LITTLEROOT_TOWN_MAYS_HOUSE_2F")!.Cell(2,4)!;
    return a.Behavior==0xB5&&b.Behavior==0xC3&&TerrainRules.Check(a,b,Facing.Down,3)==WorldMovementBlockReason.None
        &&TerrainRules.Check(a,b with{Collision=1},Facing.Down,3)==WorldMovementBlockReason.Terrain
        &&TerrainRules.Check(a,b with{Elevation=4},Facing.Down,3)==WorldMovementBlockReason.Elevation;
});

var driver=new ReplayDriver(new(maps,eventContent:content,warpResources:_=>WarpResourceStatus.Available,startup:startup));
driver.Navigate(7,17);driver.Step(Facing.Up);
Check("Product keyboard route enters genuine Lab",()=>driver.Session.Snapshot is{Map:Lab,X:6,Y:12,Facing:Facing.Up});
driver.Navigate(10,9);int beforeSteps=driver.Session.Snapshot.CompletedSteps;driver.Step(Facing.Right);
Check("Real Lab wall collision",()=>driver.Session.Snapshot.X==10&&driver.Session.Snapshot.Y==9&&driver.Session.Snapshot.CompletedSteps==beforeSteps);
driver.Navigate(0,8);driver.Step(Facing.Up);driver.Activate();
Check("Authentic Lab bookshelf opens original dialogue",()=>driver.Session.Events!.Snapshot.Dialogue is{MessageId:"LittlerootTown_ProfessorBirchsLab_Text_CrammedWithBooksOnPokemon"});
for(int i=0;i<10&&driver.Session.Events!.IsActive;i++)driver.Activate();
Check("Lab sign macro releases temporary flag",()=>!driver.Session.Events!.IsActive&&!driver.Session.Events.Snapshot.Flags.Contains("FLAG_SAFE_FOLLOWER_MOVEMENT"));
driver.Navigate(6,11);driver.Step(Facing.Down);
Check("South arrow entered without premature warp",()=>driver.Session.Snapshot is{Map:Lab,X:6,Y:12});
driver.Step(Facing.Down);
Check("Return through original source arrow",()=>driver.Session.Snapshot is{Map:Town,X:7,Y:17,Facing:Facing.Down});
driver.Step(Facing.Up);driver.Navigate(7,12);driver.Step(Facing.Down);
Check("Second Lab exit and reentry avoid duplicate actors",()=>driver.Session.Snapshot.Map==Town&&driver.Session.Snapshot.Transitions==4&&driver.Session.Actors.Select(a=>a.Map+":"+a.LocalId).Distinct().Count()==driver.Session.Actors.Count);
// Las expectativas de aparición se transcriben de los registros originales, no del resolver bajo prueba.
const string Brendan1="MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_1F",Brendan2="MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_2F";
const string May1="MAP_LITTLEROOT_TOWN_MAYS_HOUSE_1F",May2="MAP_LITTLEROOT_TOWN_MAYS_HOUSE_2F";
driver.Navigate(5,9);driver.Step(Facing.Up);
Check("Male source profile enters Brendan player house index1 cell8,8 Up",()=>driver.Session.Snapshot is{Map:Brendan1,X:8,Y:8,Facing:Facing.Up});
driver.Navigate(8,3);driver.Step(Facing.Up);
Check("Authentic house floor warp spawns7,1 then forced step7,2 Down",()=>driver.Session.Snapshot is{Map:Brendan2,X:7,Y:2,Facing:Facing.Down});
driver.Navigate(6,3);driver.Navigate(7,2);driver.Step(Facing.Up);
Check("House second floor returns to1F8,3 Down",()=>driver.Session.Snapshot is{Map:Brendan1,X:8,Y:3,Facing:Facing.Down});
driver.Navigate(9,8);driver.Step(Facing.Down);
Check("Brendan house returns Town5,9",()=>driver.Session.Snapshot is{Map:Town,X:5,Y:9});
driver.Navigate(14,9);driver.Step(Facing.Up);
Check("May rival house keeps source destination index1 cell2,8 Up",()=>driver.Session.Snapshot is{Map:May1,X:2,Y:8,Facing:Facing.Up});
driver.Navigate(2,3);driver.Step(Facing.Up);
Check("May upstairs source spawn1,1 and forced step1,2",()=>driver.Session.Snapshot is{Map:May2,X:1,Y:2,Facing:Facing.Down});
driver.Navigate(1,3);driver.Navigate(1,2);driver.Step(Facing.Up);
Check("May downstairs source spawn2,3",()=>driver.Session.Snapshot is{Map:May1,X:2,Y:3,Facing:Facing.Down});
driver.Navigate(1,8);driver.Step(Facing.Down);
Check("May house return source Town14,9",()=>driver.Session.Snapshot is{Map:Town,X:14,Y:9});
driver.Navigate(10,0);driver.Step(Facing.Up);
Check("Normal profile retains Town Route101 edge",()=>driver.Session.Snapshot.Map=="MAP_ROUTE101");
driver.Navigate(10,0);driver.Step(Facing.Up);
Check("Normal profile retains Route101 Oldale edge",()=>driver.Session.Snapshot.Map=="MAP_OLDALE_TOWN");
var oldale=maps.Find("MAP_OLDALE_TOWN")!;
var center=oldale.Warps[2];driver.Navigate(center.X,center.Y+1);driver.Step(Facing.Up);
Check("PokemonCenter original index0 spawn7,8 elevation3",()=>driver.Session.Snapshot is{Map:"MAP_OLDALE_TOWN_POKEMON_CENTER_1F",X:7,Y:8,Elevation:3});
driver.Navigate(7,4);driver.Navigate(6,8);driver.Step(Facing.Down);
Check("PokemonCenter shared exit returns real exterior",()=>driver.Session.Snapshot.Map=="MAP_OLDALE_TOWN"&&driver.Session.Snapshot.X==center.X&&driver.Session.Snapshot.Y==center.Y+1);
var mart=oldale.Warps[3];driver.Navigate(mart.X,mart.Y+1);driver.Step(Facing.Up);
Check("Mart original index0 spawn3,7",()=>driver.Session.Snapshot is{Map:"MAP_OLDALE_TOWN_MART",X:3,Y:7});
driver.Navigate(8,6);driver.Navigate(4,7);driver.Step(Facing.Down);
Check("Mart shared exit restores real exterior and control",()=>driver.Session.Snapshot.Map=="MAP_OLDALE_TOWN"&&driver.Session.Snapshot.X==mart.X&&driver.Session.Snapshot.Y==mart.Y+1&&!driver.Session.WarpSnapshot.InputLocked);
Check("Source visibility flags survive all floor/building transitions",()=>startup.Flags.All(f=>driver.Session.Events!.Snapshot.Flags.Contains(f)));
driver.Wait(15);
var replay=new EventReplayDefinition((int)driver.Session.Snapshot.Tick,driver.Inputs.ToArray(),"054 P1: Town10,10 → Lab twice + bookshelf → both houses/floors → Route101 → Oldale Center/Mart; original warp IDs, source initial interior visibility, keyboard walking");
File.WriteAllText(Path.Combine(output,"generated-replay.json"),JsonSerializer.Serialize(replay,options));
File.WriteAllText(Path.Combine(output,"headless-replay.json"),JsonSerializer.Serialize(new{frames=driver.Frames,signals=driver.Session.Signals,final=driver.Session.Snapshot},options));
File.WriteAllText(Path.Combine(output,"tests.json"),JsonSerializer.Serialize(new{status=failures==0?"UNIT_TESTED":"FAIL",scenarios=reports.Count,failures,tests=reports},options));
Console.WriteLine($"WARP_TESTS scenarios={reports.Count} failures={failures}; replay ticks={replay.TotalTicks} transitions={driver.Session.Snapshot.Transitions}");
return failures==0?0:1;

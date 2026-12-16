using Emerald.Application;
using Emerald.MapImport;
using Emerald.World;
using System.Text.Json;

if(args.Length!=2)throw new ArgumentException("Expected game root and evidence output");
string root=Path.GetFullPath(args[0]),output=Path.GetFullPath(args[1]);Directory.CreateDirectory(output);
var options=new JsonSerializerOptions{WriteIndented=true};
var maps=new WorldMapCatalogue(new[]{"LittlerootTown","Route101","OldaleTown"}.Select(name=>ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/Imported",name,"map.json")))!)));
var bundle=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/Events/source-events.json")),EventContentCatalog.JsonOptions)!;
var content=new EventContentCatalog(bundle);
TraversalSession Session(ushort x=14,ushort y=18,Facing facing=Facing.Up,EventContentCatalog? data=null)=>new(maps,"MAP_LITTLEROOT_TOWN",x,y,facing,eventContent:data??content);
var reports=new List<object>();int failures=0;
void Check(string name,Func<bool> action){try{bool pass=action();reports.Add(new{name,status=pass?"PASS":"FAIL"});if(!pass){failures++;Console.WriteLine("FAIL "+name);}}catch(Exception e){reports.Add(new{name,status="FAIL",error=e.ToString()});failures++;Console.WriteLine("FAIL "+name+" "+e.Message);}}
void Ack(TraversalSession s){var d=s.Events!.Snapshot.Dialogue!;if(!s.Events.Confirm(d.ExecutionId,d.Revision).Accepted)throw new InvalidOperationException("Ack rejected");}
void Complete(TraversalSession s){for(int i=0;i<16&&s.Events!.IsActive;i++)Ack(s);}
EventContentCatalog Controlled(params EventOperation[] ops)
{
 var original=bundle.Events.Single(e=>e.Id=="LittlerootTown_EventScript_Boy");
    var p=original.Program! with{SourcePath="test-only/controlled-operations",SourceSha256=new string('0',64),Operations=ops.Select(DataDrivenEventOperation.FromRuntime).ToArray(),UnsupportedCommands=[]};
    return new(new(1,[new(original.Id,p,null)],bundle.Dialogues,bundle.MacroSourceSha256));
}
Check("Authentic NPC event binds original identity and script",()=>{var s=Session();return s.Interact().Accepted && s.Events!.Snapshot.EventId=="LittlerootTown_EventScript_Boy" && s.Events.Snapshot.Dialogue!.MessageId=="LittlerootTown_Text_BirchSpendsDaysInLab";});
Check("No adjacent object rejects",()=>!Session(10,10).Interact().Accepted);
Check("Object outside interaction range rejects",()=>!Session(13,18).Interact().Accepted);
Check("Wrong facing does not interact through avatar",()=>!Session(facing:Facing.Down).Interact().Accepted);
Check("FacePlayer follows actual source actor identity",()=>{var s=Session(13,17,Facing.Right);s.Interact();return s.Actors.Single(a=>a.LocalId=="LOCALID_3").Facing==Facing.Left;});
Check("Macro NPC expands original lock face message close release end",()=>content.GetExecutable("LittlerootTown_EventScript_Boy").Operations.Select(o=>o.Code).SequenceEqual(new[]{EventOpCode.LockAll,EventOpCode.FacePlayer,EventOpCode.Message,EventOpCode.CloseMessage,EventOpCode.ReleaseAll,EventOpCode.End}));
Check("Begin owns controls and suspends executor",()=>{var s=Session();s.Interact();return s.Events!.Snapshot is{Active:true,InputLocked:true,Phase:"SuspendedForChoice",LockCount:1,ReleaseCount:0};});
Check("Held movement and direct command blocked while dialogue",()=>{var s=Session();s.Interact();bool rejected=!s.TryCommand(Facing.Left);for(int i=0;i<40;i++)s.Tick(Facing.Left);return rejected&&s.Snapshot.X==14&&s.Snapshot.Y==18&&s.Snapshot.CompletedSteps==0;});
Check("Source page advance keeps executor suspended",()=>{var s=Session();s.Interact();Ack(s);return s.Events!.Snapshot.Dialogue!.Page==2 && s.Events.Snapshot.Active && s.Events.Snapshot.ReleaseCount==0;});
Check("Repeated page acknowledgement cannot advance again",()=>{var s=Session();s.Interact();var d=s.Events!.Snapshot.Dialogue!;s.Events.Confirm(d.ExecutionId,d.Revision);return !s.Events.Confirm(d.ExecutionId,d.Revision).Accepted&&s.Events.Snapshot.Dialogue!.Page==2;});
Check("Repeated activation cannot replace owner",()=>{var s=Session();s.Interact();var id=s.Events!.Snapshot.ExecutionId;return !s.Interact().Accepted&&s.Events.Snapshot.ExecutionId==id&&s.Events.Snapshot.LockCount==1;});
Check("Original multi-page source and raw controls retained",()=>{var d=content.Dialogue("LittlerootTown_Text_BirchSpendsDaysInLab");return d.RawText.Contains("research…\\pWhen",StringComparison.Ordinal)&&d.RawText.Contains("\\l",StringComparison.Ordinal)&&d.DisplayText.Count(c=>c=='\f')==1;});
Check("Completion releases exactly once",()=>{var s=Session();s.Interact();Complete(s);var state=s.Events!.Snapshot;return !state.Active&&!state.InputLocked&&state.Dialogue is null&&state.ReleaseCount==1&&state.Phase=="Completed";});
Check("Terminal callbacks are stale",()=>{var s=Session();s.Interact();var d=s.Events!.Snapshot.Dialogue!;Complete(s);return !s.Events.Confirm(d.ExecutionId,d.Revision).Accepted&&s.Events.Snapshot.ReleaseCount==1;});
Check("Held input after completion requires neutral before a new step",()=>{var s=Session();s.Interact();Complete(s);for(int i=0;i<30;i++)s.Tick(Facing.Left);bool stayed=s.Snapshot.X==14;s.Tick(null);for(int i=0;i<20;i++)s.Tick(Facing.Left);return stayed&&s.Snapshot.X==13&&s.Snapshot.CompletedSteps==1;});
Check("Message cancellation is explicitly forbidden",()=>{var s=Session();s.Interact();return !s.Events!.CancelDialogue().Accepted&&s.Events.Snapshot.Active&&s.Events.Snapshot.ReleaseCount==0;});
Check("Diagnostic abort distinct from narrative cancel",()=>{var s=Session();s.Interact();return s.Events!.DiagnosticAbort(s.Events.Snapshot.ExecutionId!).Accepted&&!s.Events.IsActive&&s.Events.Snapshot.Phase=="Cancelled"&&s.Events.Snapshot.ReleaseCount==1;});
Check("Repeated abort cannot release twice",()=>{var s=Session();s.Interact();string id=s.Events!.Snapshot.ExecutionId!;s.Events.DiagnosticAbort(id);return !s.Events.DiagnosticAbort(id).Accepted&&s.Events.Snapshot.ReleaseCount==1;});
Check("Reading/recreating visual snapshots never cancels domain",()=>{var s=Session();s.Interact();for(int i=0;i<20;i++)JsonSerializer.Serialize(s.Events!.Snapshot);return s.Events!.IsActive&&s.Events.Snapshot.ReleaseCount==0;});
Check("Unsupported authentic script rejects without acquiring control",()=>{var s=Session(5,9,Facing.Up);var result=s.Interact();return !result.Accepted&&result.Reason.StartsWith("UnsupportedEvent:",StringComparison.Ordinal)&&!s.Events!.IsActive&&!s.Events.Snapshot.InputLocked&&s.Events.Snapshot.LockCount==0;});
Check("Unsupported opcode cannot be silently skipped",()=>{var s=Session(data:Controlled(new(EventOpCode.StartBattle),new(EventOpCode.End)));return !s.Interact().Accepted&&!s.Events!.IsActive&&s.Events.Snapshot.LockCount==0;});
Check("Interpreter error cleans up without executing continuation",()=>{var s=Session(data:Controlled(new(EventOpCode.LockAll),new(EventOpCode.Jump,"999"),new(EventOpCode.SetFlag,"FLAG_TEST_ONLY"),new(EventOpCode.End)));var r=s.Interact();return !r.Accepted&&!s.Events!.IsActive&&!s.Events.Snapshot.InputLocked&&s.Events.Snapshot.ReleaseCount==1&&!s.Events.Snapshot.Flags.Contains("FLAG_TEST_ONLY");});
Check("Runaway program bounded and unlocked",()=>{var s=Session(data:Controlled(new(EventOpCode.LockAll),new(EventOpCode.Jump,"1")));var r=s.Interact();return !r.Accepted&&!s.Events!.IsActive&&!s.Events.Snapshot.InputLocked;});
Check("Source sign flag set while suspended and cleared at completion",()=>{var s=Session(15,14);s.Interact();bool set=s.Events!.Snapshot.Flags.Contains("FLAG_SAFE_FOLLOWER_MOVEMENT");Complete(s);return set&&!s.Events.Snapshot.Flags.Contains("FLAG_SAFE_FOLLOWER_MOVEMENT")&&s.Events.Snapshot.ReleaseCount==1;});
Check("NPC dialogue leaves story vars and flags untouched",()=>{var s=Session();s.Interact();Complete(s);return s.Events!.Snapshot.Flags.Count==0&&s.Events.Snapshot.Variables.Count==0;});
Check("Coordinate candidate only after completed step",()=>{var s=Session(10,2);for(int i=0;i<15;i++)s.Tick(Facing.Up);bool before=s.Events!.Signals.All(e=>e.Kind!="CoordinateCandidate");s.Tick(Facing.Up);return before&&s.Events.Signals.Count(e=>e.Kind=="CoordinateCandidate")==1&&!s.Events.IsActive;});
Check("Unsupported coordinate continuation stays diagnostic no fake state",()=>{var s=Session(10,2);for(int i=0;i<16;i++)s.Tick(Facing.Up);for(int i=0;i<40;i++)s.Tick(null);return s.Events!.Signals.Count(e=>e.Kind=="CoordinateCandidate")==1&&s.Events.Signals.Any(e=>e.Kind=="EventBlocked")&&s.Events.Snapshot.Variables.Count==0;});
Check("Source coordinate condition false prevents candidate",()=>{var s=new TraversalSession(maps,"MAP_LITTLEROOT_TOWN",10,2,Facing.Up,new Dictionary<string,int>{{"VAR_LITTLEROOT_TOWN_STATE",9}},content);for(int i=0;i<16;i++)s.Tick(Facing.Up);return !s.Events!.Signals.Any(e=>e.Kind=="CoordinateCandidate");});
Check("Historical compare/branch uses World variables",()=>{var data=Controlled(new(EventOpCode.LockAll),new(EventOpCode.Compare,"VAR_TEST",Target:"1"),new(EventOpCode.BranchIfComparison,Value:(int)SourceComparisonOperator.Equal,Target:"4"),new(EventOpCode.SetFlag,"FLAG_WRONG_BRANCH"),new(EventOpCode.ReleaseAll),new(EventOpCode.End));var s=new TraversalSession(maps,"MAP_LITTLEROOT_TOWN",14,18,Facing.Up,new Dictionary<string,int>{{"VAR_TEST",1}},data);return s.Interact().Accepted&&!s.Events!.Snapshot.Flags.Contains("FLAG_WRONG_BRANCH")&&!s.Events.IsActive;});

Check("Controlled flag branch reads state committed by executor",()=>{var s=Session(data:Controlled(new(EventOpCode.SetFlag,"FLAG_SAFE_FOLLOWER_MOVEMENT"),new(EventOpCode.BranchIfFlagSet,"FLAG_SAFE_FOLLOWER_MOVEMENT",Target:"3"),new(EventOpCode.SetVar,"VAR_WRONG_BRANCH",99),new(EventOpCode.ClearFlag,"FLAG_SAFE_FOLLOWER_MOVEMENT"),new(EventOpCode.End)));return s.Interact().Accepted&&s.Events!.Snapshot.Flags.Count==0&&s.Events.Snapshot.Variables.Count==0;});
using var oracles=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"references/EMERALD-CSHARP-STORY-EVENT-CONTRACT-046/10_INDEPENDENT-EVENT-ORACLES.json")));
Check("EVT-010 original fixture resolve consume resolve subset",()=>
{
    var item=oracles.RootElement.GetProperty("cases").EnumerateArray().Single(e=>e.GetProperty("case_id").GetString()=="EVT-010");
    var initial=item.GetProperty("initial_state");var pos=initial.GetProperty("position").EnumerateArray().Select(p=>p.GetInt32()).ToArray();
    var map=maps.Maps.Single(m=>m.Name==initial.GetProperty("map").GetString());
    var w=new WorldState(map.Id,(ushort)pos[0],(ushort)pos[1],maps:maps);
    foreach(var pair in initial.GetProperty("variables").EnumerateObject())w.SetVar(pair.Name,pair.Value.GetInt32());
    var match=NativeSourceMapTriggerRouter.Resolve(w);
    return match.HasValue&&NativeSourceMapTriggerRouter.TryConsume(match.Value,w)&&NativeSourceMapTriggerRouter.Resolve(w) is null&&w.ConsumedSourceTriggers.Contains(item.GetProperty("expected_world_state").GetProperty("consumedKey").GetString()!);
});
var oracleResults=oracles.RootElement.GetProperty("cases").EnumerateArray().Select(e=>new{case_id=e.GetProperty("case_id").GetString(),status=e.GetProperty("case_id").GetString() is "EVT-005" or "EVT-010"?"PARTIAL":"NOT_TESTED",detail=e.GetProperty("case_id").GetString() switch{"EVT-005"=>"Coordinate+condition+completion boundary tested; source trigger is NeedPokemonTriggerLeft, full continuation unsupported.","EVT-010"=>"Resolve/consume/no-second-match UNIT_TESTED from original fixture. NativeSaveCodec save/load NOT_TESTED; Application does not permanently consume ordinary NPC/coordinate entry.",_=>"Full story, battle, gifts, map callbacks or reload continuation outside 052; not credited as PASS."}}).ToArray();
File.WriteAllText(Path.Combine(output,"oracles046.json"),JsonSerializer.Serialize(oracleResults,options));
var definition=JsonSerializer.Deserialize<EventReplayDefinition>(File.ReadAllText(Path.Combine(root,"src/Emerald.Godot/Fixtures/events-052-replay.json")))!;
(List<EventReplayFrame> Frames,TraversalSession Session) Replay()
{
    var s=new TraversalSession(maps,eventContent:content);var held=new HashSet<string>();var frames=new List<EventReplayFrame>();
    for(int tick=1;tick<=definition.TotalTicks;tick++)
    {
        foreach(var input in definition.Inputs.Where(i=>i.Tick==tick))
        {
            if(input.Pressed)held.Add(input.Key);else held.Remove(input.Key);
            if(input.Pressed&&input.Key=="Z")EventProductCommands.Activate(s);
            if(input.Pressed&&input.Key=="Escape")s.Events!.CancelDialogue();
        }
        s.Tick(EventProductCommands.HeldDirection(held));frames.Add(new(s.Snapshot,s.Events!.Snapshot));
    }
    return(frames,s);
}
var first=Replay();var second=Replay();
Check("Event replay fully deterministic",()=>JsonSerializer.Serialize(first.Frames)==JsonSerializer.Serialize(second.Frames)&&JsonSerializer.Serialize(first.Session.Events!.Signals)==JsonSerializer.Serialize(second.Session.Events!.Signals));
using var expected=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"tests/fixtures/events-052-expected.json")));
Check("Independent route expectations all completed cells match",()=>{var actual=first.Session.Signals.Where(s=>s.Kind=="PositionEntered").ToArray();var source=expected.RootElement.GetProperty("steps").EnumerateArray().ToArray();return actual.Length==source.Length&&actual.Zip(source).All(p=>p.First.X==p.Second.GetProperty("X").GetInt32()&&p.First.Y==p.Second.GetProperty("Y").GetInt32()&&p.First.Tick==p.Second.GetProperty("Tick").GetInt64());});
Check("Two source events lock and release once each",()=>first.Session.Events!.Snapshot is{Active:false,LockCount:2,ReleaseCount:2}&&first.Session.Events.Signals.Count(s=>s.Kind=="EventStarted")==2);
Check("Original dialogue text equals independent source literal fixture",()=>expected.RootElement.GetProperty("dialogues").EnumerateArray().All(e=>content.Dialogue(e.GetProperty("Id").GetString()!).RawText==e.GetProperty("RawText").GetString()));
Check("Source macro flags appear during sign but no story progression",()=>first.Frames.Any(f=>f.Event.Flags.Contains("FLAG_SAFE_FOLLOWER_MOVEMENT"))&&first.Session.Events!.Snapshot.Flags.Count==0&&first.Session.Events.Snapshot.Variables.Count==0);
Check("Movement restored after both events",()=>first.Session.Snapshot is{X:14,Y:18,CompletedSteps:22}&&first.Session.Events!.Signals.Last().Kind=="EventCompleted");
File.WriteAllText(Path.Combine(output,"tests.json"),JsonSerializer.Serialize(new{status=failures==0?"PASS":"FAIL",scenarios=reports.Count,failures,cases=reports},options));
File.WriteAllText(Path.Combine(output,"event-replay.json"),JsonSerializer.Serialize(new{frames=first.Frames,signals=first.Session.Events!.Signals,final=first.Frames[^1]},options));
Console.WriteLine($"EVENT_TESTS scenarios={reports.Count} failures={failures}; replay ticks={first.Frames.Count} locks={first.Session.Events.Snapshot.LockCount} releases={first.Session.Events.Snapshot.ReleaseCount}");Environment.ExitCode=failures==0?0:1;

using Emerald.World;
using System.Text.Json;
using System.Security.Cryptography;

if(args.Length==4&&args[0]=="map-callbacks")
{
    string source=Path.GetFullPath(args[1]),target=Path.GetFullPath(args[3]);
    if(target.StartsWith(source+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||File.Exists(target))throw new InvalidOperationException("Use a new callback output outside source.");
    var map=SourceMapScriptImporter.Import(source,args[2]);Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    using var file=new FileStream(target,FileMode.CreateNew,FileAccess.Write);file.Write(JsonSerializer.SerializeToUtf8Bytes(new[]{map}));file.Flush(true);Console.WriteLine("SOURCE_MAP_CALLBACKS "+map.Map);return;
}

if(args.Length<2)throw new ArgumentException("Expected selected source bundle and new output JSON");
string root=Path.GetFullPath(args[0]),output=Path.GetFullPath(args[1]);
if(File.Exists(output) || output.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Use a new output outside source.");
var ids=new SortedSet<string>(StringComparer.Ordinal);
foreach(string name in args.Length>2?args.Skip(2).Where(a=>!a.StartsWith("--",StringComparison.Ordinal)):new[]{"LittlerootTown","Route101","OldaleTown"})
{
    using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"data/maps",name,"map.json")));
    foreach(string key in new[]{"object_events","coord_events","bg_events"})
        foreach(var e in doc.RootElement.GetProperty(key).EnumerateArray())if(e.TryGetProperty("script",out var script)&&script.GetString() is {} id && id is not("0"or"0x0"))ids.Add(id);
}
var entries=new List<SourceEventEntry>();var dialogues=new Dictionary<string,SourceDialogueEntry>();
bool timed=args.Contains("--timed-movement");
var selected=args.Where(a=>a.StartsWith("--event=",StringComparison.Ordinal)).Select(a=>a[8..]).ToArray();
if(selected.Length>0){ids.Clear();foreach(string id in selected)ids.Add(id);}
foreach(string id in ids)
{
    try
    {
        var guards=args.Where(a=>a.StartsWith("--entry-var=",StringComparison.Ordinal)).Select(a=>a[12..].Split('=',2)).ToDictionary(a=>a[0],a=>int.Parse(a[1]));
        foreach(var flag in args.Where(a=>a.StartsWith("--entry-flag=",StringComparison.Ordinal)).Select(a=>a[13..].Split('=',2)))guards.Add(flag[0],int.Parse(flag[1]));
        var domains=args.Where(a=>a.StartsWith("--entry-domain=",StringComparison.Ordinal)).Select(a=>a[15..].Split('=',2))
            .ToDictionary(a=>a[0],a=>a[1].Split(',').Select(int.Parse).ToArray());
        var compiled=NativeSourceScriptCompiler.Compile(id,root,timedMovements:timed,entryConditions:guards.Count>0?guards:null,entryDomains:domains.Count>0?domains:null);
        foreach(var op in compiled.Operations.Where(o=>o.Code==EventOpCode.Message))
            if(!dialogues.ContainsKey(op.Argument))dialogues.Add(op.Argument,SourceDialogueImporter.Import(op.Argument,root));
        foreach(var op in compiled.Operations.Where(o=>o.Code==EventOpCode.StartTrainerBattle))
            foreach(string text in new[]{op.Target,op.Argument2})
                if(!string.IsNullOrEmpty(text)&&!dialogues.ContainsKey(text))dialogues.Add(text,SourceDialogueImporter.Import(text,root));
        entries.Add(new(id,DataDrivenEventProgramCodec.FromCompiled(compiled),compiled.IsSupported?null:string.Join(",",compiled.UnsupportedCommands)));
    }
    catch(Exception e)when(e is InvalidDataException or NotSupportedException or IOException or KeyNotFoundException)
    {entries.Add(new(id,null,e.GetType().Name+": "+e.Message));}
}
foreach (var argument in args.Where(argument => argument.StartsWith("--dialogue=", StringComparison.Ordinal)))
{
    string id = argument[11..];
    if (!dialogues.ContainsKey(id)) dialogues.Add(id, SourceDialogueImporter.Import(id, root));
}
string macro=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,"data/scripts/std_msgbox.inc"))));
var bundle=new SourceEventBundle(1,entries.ToArray(),dialogues.Values.ToArray(),macro);var catalogue=new EventContentCatalog(bundle,movementEnabled:timed,trainerBattlesEnabled:args.Contains("--trainer-battles"),sourceObjectsEnabled:args.Contains("--source-objects"),sceneServicesEnabled:args.Contains("--scene-services"));
bool requireExecutable = args.Contains("--require-executable");
var blocked = requireExecutable ? new List<string>() : null;
int supported=0,guarded=0;
foreach(var entry in entries)
{
    try
    {
        WorldState? declaredContext=null;
        if(entry.Program is { } profile && (profile.EntryConditions is not null||profile.EntryDomains is not null))
        {
            // Capability validation only. This declared sample is not gameplay
            // or proof that the campaign has legally reached these conditions.
            declaredContext=new("SOURCE_CAPABILITY_VALIDATION",0,0);guarded++;
            foreach(var pair in profile.EntryConditions??new Dictionary<string,int>())Set(pair.Key,pair.Value);
            foreach(var pair in profile.EntryDomains??new Dictionary<string,int[]>())Set(pair.Key,pair.Value[0]);
            void Set(string key,int value){if(key.StartsWith("FLAG_",StringComparison.Ordinal)){if(value==1)declaredContext.SetFlag(key);}else declaredContext.SetVar(key,value);}
        }
        catalogue.GetExecutable(entry.Id,declaredContext);supported++;
    }
    catch (NotSupportedException error)
    {
        blocked?.Add($"{entry.Id}: {error.Message}");
    }
}
if (blocked is { Count: > 0 })
{
    foreach (string failure in blocked)
        Console.Error.WriteLine(failure);
    Environment.ExitCode = 1;
    return;
}
Directory.CreateDirectory(Path.GetDirectoryName(output)!);File.WriteAllText(output,JsonSerializer.Serialize(bundle,EventContentCatalog.JsonOptions));
Console.WriteLine($"SOURCE_EVENTS events={entries.Count} executable={supported} guarded={guarded} validation=HOST_CAPABILITIES_NOT_GAMEPLAY dialogues={dialogues.Count} macro={macro}");

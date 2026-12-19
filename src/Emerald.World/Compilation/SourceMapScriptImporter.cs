using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Emerald.World;
public sealed record SourceMapCallback(string Kind,string Label);
public sealed record SourceMapConditional(string Kind,string Variable,int Value,string Label);
public sealed record SourceMapScriptDefinition(string Map,string SourcePath,string SourceSha256,SourceMapCallback[] Callbacks,SourceMapConditional[] Conditions)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>? SharedTableHashes { get; init; }
}
public static class SourceMapScriptImporter
{
    private static string ReadSharedTable(string root, string label, Dictionary<string, string> hashes)
    {
        var pattern = new Regex(@"(?ms)^[ \t]*" + Regex.Escape(label) +
            @":{1,2}[ \t]*(?:@[^\r\n]*)?\r?\n(?<table>.*?)(?=^[ \t]*\w+:{1,2}|\z)");
        string? table = null;
        foreach (var file in NativeSourceMovementCompiler.EnumerateSourceScriptFiles(root))
        {
            foreach (Match match in pattern.Matches(File.ReadAllText(file)))
            {
                if (table is not null)
                    throw new InvalidDataException("Ambiguous shared map callback table: " + label);
                table = match.Groups["table"].Value;
                hashes[Path.GetRelativePath(root, file).Replace('\\', '/')] =
                    Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
            }
        }
        return table ?? throw new InvalidDataException("Missing shared map callback table: " + label);
    }

    public static SourceMapScriptDefinition Import(string root,string name)
    {
        string relative=$"data/maps/{name}/scripts.inc",path=Path.Combine(root,relative),text=File.ReadAllText(path);
        using var header=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,$"data/maps/{name}/map.json")));
        var blocks=Regex.Matches(text,@"(?m)^\s*(\w+):{1,2}[^\r\n]*\r?\n(.*?)(?=^\s*\w+:{1,2}|\z)",RegexOptions.Singleline|RegexOptions.Multiline).ToDictionary(m=>m.Groups[1].Value,m=>m.Groups[2].Value,StringComparer.Ordinal);
        if(!blocks.TryGetValue(name+"_MapScripts",out var body))throw new InvalidDataException("Map script header missing.");
        var shared = new Dictionary<string, string>(StringComparer.Ordinal);
        var callbacks=new List<SourceMapCallback>();var conditions=new List<SourceMapConditional>();bool terminated=false;
        foreach(string raw in body.Split('\n'))
        {
            var line=raw.Split('@')[0].Trim();if(line.Length==0)continue;
            if(Regex.IsMatch(line,@"^\.byte\s+0$")){terminated=true;break;}
            var m=Regex.Match(line,@"^map_script\s+(MAP_SCRIPT_\w+),\s*(\w+)$");if(!m.Success)throw new NotSupportedException("Unknown map-script directive: "+line);
            string kind=m.Groups[1].Value,label=m.Groups[2].Value;

            if(kind is "MAP_SCRIPT_ON_FRAME_TABLE" or "MAP_SCRIPT_ON_WARP_INTO_MAP_TABLE")
            {
                bool ended=false;
                if (!blocks.TryGetValue(label, out var table))
                    table = ReadSharedTable(root, label, shared);
                foreach(string tableRaw in table.Split('\n'))
                {
                    string row=tableRaw.Split('@')[0].Trim();if(row.Length==0)continue;
                    if(Regex.IsMatch(row,@"^\.2byte\s+0$")){ended=true;break;}
                    var entry=Regex.Match(row,@"^map_script_2\s+(VAR_\w+),\s*(\d+),\s*(\w+)$");
                    if(!entry.Success)throw new NotSupportedException("Unknown map-script table row: "+row);
                    // Tables may refer to a shared script in data/scripts, not only this map file.
                    string target=entry.Groups[3].Value;
                    if(!blocks.ContainsKey(target)&&!NativeSourceMovementCompiler.EnumerateSourceScriptFiles(root).Any(p=>Regex.IsMatch(File.ReadAllText(p),@"(?m)^\s*"+Regex.Escape(target)+@":{1,2}")))throw new InvalidDataException("Missing map-script target: "+target);
                    conditions.Add(new(kind,entry.Groups[1].Value,int.Parse(entry.Groups[2].Value),entry.Groups[3].Value));
                }
                if(!ended)throw new InvalidDataException("Unterminated map-script table.");
            }
            else if (kind is "MAP_SCRIPT_ON_TRANSITION" or "MAP_SCRIPT_ON_LOAD" or "MAP_SCRIPT_ON_RESUME")
            {
                if (!blocks.ContainsKey(label))
                {
                    var pattern = new Regex(@"(?m)^\s*" + Regex.Escape(label) + @":{1,2}\s*(?:@.*)?$");
                    int matches = NativeSourceMovementCompiler.EnumerateSourceScriptFiles(root)
                        .Sum(file => pattern.Matches(File.ReadAllText(file)).Count);
                    if (matches != 1)
                        throw new InvalidDataException("Missing or ambiguous shared map callback: " + label);
                }
                callbacks.Add(new(kind, label));
            }
            else throw new NotSupportedException("Unreviewed map callback: "+kind);
        }
        if(!terminated)throw new InvalidDataException("Unterminated map-script header.");
        if(callbacks.GroupBy(c=>c.Kind).Any(g=>g.Count()!=1))throw new InvalidDataException("Ambiguous map callbacks.");
        return new(header.RootElement.GetProperty("id").GetString()!,relative,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))),callbacks.ToArray(),conditions.ToArray())
        {
            SharedTableHashes = shared.Count == 0 ? null : shared
        };
    }
}
public static class SourceGraphicsEnum
{
    public static int Resolve(string root,string symbol)
    {
        string text=File.ReadAllText(Path.Combine(root,"include/constants/event_objects.h"));
        var m=Regex.Match(text,@"enum\s+\w*\s*\{(?<body>.*?OBJ_EVENT_GFX_BRENDAN_NORMAL.*?NUM_OBJ_EVENT_GFX.*?)\};",RegexOptions.Singleline);
        if(!m.Success)throw new InvalidDataException("Original graphics enum missing.");
        string body=Regex.Replace(m.Groups["body"].Value,@"//[^\r\n]*|/\*.*?\*/","",RegexOptions.Singleline);
        var values=body.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        if(values.Any(v=>!Regex.IsMatch(v,@"^[A-Z][A-Z0-9_]+$")))throw new NotSupportedException("Original graphics enum requires unsupported preprocessing or assignment.");
        int id=Array.IndexOf(values,symbol);return id>=0?id:throw new InvalidDataException("Unknown source graphics ID.");
    }
}

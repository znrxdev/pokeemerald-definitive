using System.Text.RegularExpressions;

namespace Emerald.World;

internal static class SourceSprayCompiler002
{
    internal static void Project(string root,string[] lines)
    {
        string config=File.ReadAllText(Path.Combine(root,"include/config/item.h"));
        string general=File.ReadAllText(Path.Combine(root,"include/config/general.h"));
        if(!Regex.IsMatch(config,@"(?m)^#define\s+VAR_LAST_REPEL_LURE_USED\s+0\b") ||
            !Regex.IsMatch(config,@"(?m)^#define\s+I_REPEL_LURE_MENU\s+TRUE\b") ||
            !Regex.IsMatch(config,@"(?m)^#define\s+I_REPEL_INCLUDE_FAINTED\s+GEN_LATEST\b") ||
            !Regex.IsMatch(general,@"(?m)^#define\s+GEN_LATEST\s+GEN_9\b"))
            throw new NotSupportedException("The reviewed spray configuration changed.");
        var aliases=new Dictionary<string,string>(StringComparer.Ordinal);
        string constants=File.ReadAllText(Path.Combine(root,"include/constants/items.h"));
        if(!Regex.IsMatch(constants,@"\bITEM_REPEL\s*=\s*114\b") ||
            !Regex.IsMatch(constants,@"\bITEM_LURE\s*=\s*117\b"))
            throw new NotSupportedException("The reviewed spray item constants changed.");
        var stack=new Stack<bool>();
        for(int index=0;index<lines.Length;index++)
        {
            string text=lines[index].Trim();
            var alias=Regex.Match(text,@"^\.set\s+(LOCAL_VAR_[A-Z_]+),\s*(VAR_0x[0-9A-Fa-f]{4})$");
            if(alias.Success){aliases.Add(alias.Groups[1].Value,alias.Groups[2].Value);lines[index]="";continue;}
            if(text.StartsWith(".if ",StringComparison.Ordinal))
            {
                stack.Push(text switch
                {
                    ".if VAR_LAST_REPEL_LURE_USED != 0"=>false,
                    ".if VAR_LAST_REPEL_LURE_USED == 0"=>true,
                    ".if I_REPEL_LURE_MENU == TRUE"=>true,
                    _=>throw new NotSupportedException("Unreviewed spray condition "+text)
                });
                lines[index]="";continue;
            }
            if(text==".else")
            {
                if(stack.Count==0)throw new InvalidDataException("Unmatched spray else.");
                stack.Push(!stack.Pop());lines[index]="";continue;
            }
            if(text==".endif")
            {
                if(stack.Count==0)throw new InvalidDataException("Unmatched spray endif.");
                stack.Pop();lines[index]="";continue;
            }
            if(stack.Contains(false)){lines[index]="";continue;}
            foreach(var pair in aliases)lines[index]=Regex.Replace(lines[index],@"\b"+pair.Key+@"\b",pair.Value);
            lines[index]=Regex.Replace(lines[index],@"\bITEM_REPEL\b","114");
            lines[index]=Regex.Replace(lines[index],@"\bITEM_LURE\b","117");
        }
        if(stack.Count!=0 || aliases.Count!=4)throw new InvalidDataException("Incomplete spray source projection.");
    }
}

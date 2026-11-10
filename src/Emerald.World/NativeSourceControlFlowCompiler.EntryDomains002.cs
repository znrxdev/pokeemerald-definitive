using System.Text.RegularExpressions;

namespace Emerald.World;

public static partial class NativeSourceControlFlowCompiler
{
    private static List<SourceLine> ConstrainDomains002(List<SourceLine> body,IReadOnlyDictionary<string,int[]> domains)
    {
        var result=new List<SourceLine>();int[]? switchValues=null;
        foreach(var line in body)
        {
            var a=line.Args.Split(',',StringSplitOptions.TrimEntries);
            if(line.Command=="case" && switchValues is not null && a.Length==2 && ResolveLiteral(a[0],out int caseValue))
            {
                // case always performs Compare, even when its branch is impossible.
                if(!switchValues.Contains(caseValue)){result.Add(new("compare","VAR_0x8000, "+a[0],line.Line));continue;}
                if(switchValues.All(v=>v==caseValue)){result.Add(new("compare","VAR_0x8000, "+a[0],line.Line));result.Add(new("goto",a[1],line.Line));break;}
                result.Add(line);continue;
            }
            switchValues=null;
            if(line.Command=="switch" && a.Length==1)domains.TryGetValue(a[0],out switchValues);
            bool flagBranch=a.Length==2&&line.Command is "goto_if_set" or "goto_if_unset" or "call_if_set" or "call_if_unset";
            if(flagBranch)
            {
                result.Add(new("checkflag",a[0],line.Line));
                if(domains.TryGetValue(a[0],out var flagValues))
                {
                    bool[] matches=flagValues.Select(v=>line.Command.EndsWith("_unset",StringComparison.Ordinal)?v==0:v==1).ToArray();
                    if(matches.All(v=>!v))continue;
                    if(matches.All(v=>v)){result.Add(new(line.Command.StartsWith("call",StringComparison.Ordinal)?"call":"goto",a[1],line.Line));if(line.Command.StartsWith("goto",StringComparison.Ordinal))break;continue;}
                }
            }
            bool directBranch=a.Length==3&&line.Command is "goto_if_eq" or "goto_if_ne" or "goto_if_lt" or "goto_if_ge" or "call_if_eq" or "call_if_ne" or "call_if_lt" or "call_if_ge";
            if(directBranch && ResolveLiteral(a[1],out int expected))
            {
                if(domains.TryGetValue(a[0],out var actualValues))
                {
                    bool Matches(int actual)=>line.Command.EndsWith("_eq",StringComparison.Ordinal)?actual==expected:
                        line.Command.EndsWith("_ne",StringComparison.Ordinal)?actual!=expected:
                        line.Command.EndsWith("_lt",StringComparison.Ordinal)?actual<expected:actual>=expected;
                    if(actualValues.All(v=>!Matches(v))){result.Add(new("compare",a[0]+", "+a[1],line.Line));continue;}
                    if(actualValues.All(Matches)){result.Add(new("compare",a[0]+", "+a[1],line.Line));result.Add(new(line.Command.StartsWith("call",StringComparison.Ordinal)?"call":"goto",a[2],line.Line));if(line.Command.StartsWith("goto",StringComparison.Ordinal))break;continue;}
                }
                if(line.Command is "goto_if_eq" or "goto_if_ne")result.Add(new("compare",a[0]+", "+a[1],line.Line));
            }
            result.Add(line);
            if(line.Command is "goto" or "return" or "end")break;
        }
        return result;
    }

    private static void ValidateDomainFootprint002(List<SourceLine> rawBody,SourceLine emitted,IReadOnlyDictionary<string,int[]> domains,string root)
    {
        int index=rawBody.FindIndex(line=>line.Line==emitted.Line);
        if(index<0)throw new InvalidDataException("Entry-domain proof lost its raw source provenance.");
        var line=rawBody[index];var a=line.Args.Split(',',StringSplitOptions.TrimEntries);
        bool Constrained(string variable)=>domains.ContainsKey(variable);
        void ImplicitWrite(string variable)
        {if(Constrained(variable))throw new NotSupportedException("Entry-domain value has an implicit source writer: "+variable);}
        bool writesVariable=(line.Command is "setvar" or "copyvar" or "addvar" or "subvar")&&Constrained(a[0]);
        bool writesFlag=(line.Command is "setflag" or "clearflag")&&Constrained(a[0]);
        if(writesVariable||writesFlag)
        {
            bool literal=line.Command is "setflag" or "clearflag" || line.Command=="setvar"&&a.Length==2&&ResolveLiteral(a[1],out _);
            if(!literal || !TerminalDomainSuffix002(rawBody,index,domains,root))
                throw new NotSupportedException("An entry-domain write requires a raw linear terminal suffix with no later guard reads.");
        }
        if(line.Command=="switch")ImplicitWrite("VAR_0x8000");
        if(line.Command=="giveitem")foreach(string variable in new[]{"VAR_0x8000","VAR_0x8001","VAR_0x8006","VAR_0x8007","VAR_RESULT"})ImplicitWrite(variable);
        if(line.Command is "checkitem" or "removeitem" or "checkplayergender" || line.Command=="msgbox"&&line.Args.Contains("MSGBOX_YESNO",StringComparison.Ordinal))ImplicitWrite("VAR_RESULT");
        if(line.Command=="specialvar")ImplicitWrite(a[0]);
        if(line.Command is "special" or "specialvar")
        {
            if(line.Command=="special"&&a.Length==1&&a[0]=="InitBirchState")
            {SourceNormalContext002.VerifyBirch(root);ImplicitWrite("VAR_BIRCH_STATE");}
            else throw new NotSupportedException("Entry domains require an explicit source special footprint: "+line.Args);
        }
        if(line.Command is "trainerbattle_single" or "trainerbattle_no_intro" or "callnative")
            throw new NotSupportedException("Entry domains cannot assume unknown battle/native effects preserve their values.");
        if((line.Command is "removeobject" or "hideobjectat") && domains.Keys.Any(key=>key.StartsWith("FLAG_",StringComparison.Ordinal)))
            throw new NotSupportedException("Object hide flags need a source footprint before flag-domain pruning.");
        if((line.Command is "warp" or "warpsilent" or "waitstate") && !TerminalDomainSuffix002(rawBody,index,domains,root))
            throw new NotSupportedException("Cross-map callbacks require a terminal entry-domain boundary.");
    }

    private static bool TerminalDomainSuffix002(List<SourceLine> rawBody,int writer,IReadOnlyDictionary<string,int[]> domains,string root)
    {
        foreach(var line in rawBody.Skip(writer+1))
        {
            if(domains.Keys.Any(key=>Regex.IsMatch(line.Args,@"\b"+Regex.Escape(key)+@"\b")))return false;
            if(line.Command=="end")return true;
            if(line.Command=="special"&&line.Args=="InitBirchState")
            {SourceNormalContext002.VerifyBirch(root);if(domains.ContainsKey("VAR_BIRCH_STATE"))return false;continue;}
            if(line.Command is "release" or "releaseall" or "fadedefaultbgm" or "waitstate")continue;
            var a=line.Args.Split(',',StringSplitOptions.TrimEntries);
            if(line.Command is "setflag" or "clearflag" or "playbgm" or "savebgm" or "playse")continue;
            if(line.Command=="setvar"&&a.Length==2&&ResolveLiteral(a[1],out _))continue;
            if(line.Command=="delay"&&a.Length==1&&int.TryParse(a[0],out _))continue;
            if(line.Command is "warp" or "warpsilent"&&a.Length==3&&ushort.TryParse(a[1],out _)&&ushort.TryParse(a[2],out _))continue;
            // In particular, do not follow calls/jumps or permit a return to a
            // caller compiled with a now-invalid fact. Inspect RAW, never pruned.
            return false;
        }
        return false;
    }
}

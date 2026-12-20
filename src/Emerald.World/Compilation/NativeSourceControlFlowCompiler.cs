using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Emerald.World;

public sealed record SourceControlFlowProgram(string Label, string SourcePath, int SourceLine,
    string SourceSha256, IReadOnlyList<EventOperation> Operations,
    IReadOnlyList<string> UnsupportedCommands, int EntryOperationPc)
{
    public IReadOnlyDictionary<string,int>? EntryConditions {get;init;}
    public IReadOnlyDictionary<string,int[]>? EntryDomains {get;init;}
    public bool IsSupported => Operations.Count > 0 && UnsupportedCommands.Count == 0;
}

/// <summary>Compiles a bounded, source-backed control-flow subset. Targets are
/// resolved from real script labels and unresolved/unsupported commands fail closed.</summary>
public static partial class NativeSourceControlFlowCompiler
{
    private static readonly Regex Label = new("^\\s*(?<name>[A-Za-z0-9_]+):{1,2}", RegexOptions.Compiled);
    private static readonly Regex Command = new("^\\s*(?<name>[a-z_][a-z0-9_]*)\\b(?<args>.*)$", RegexOptions.Compiled);

    private sealed record SourceLine(string Command, string Args, int Line);

    public static SourceControlFlowProgram Compile(string label, string? repositoryRoot = null, bool timedMovements = false,IReadOnlyDictionary<string,int>? entryConditions=null,IReadOnlyDictionary<string,int[]>? entryDomains=null)
    {
        var root = SourceTextResolver.FindRepositoryRoot(repositoryRoot ?? Directory.GetCurrentDirectory());
        var allBlocks = new Dictionary<string, List<SourceLine>>(StringComparer.Ordinal);
        string? entryPath = null;
        var entryLine = 0;
        foreach (var path in NativeSourceMovementCompiler.EnumerateSourceScriptFiles(root))
        {
            var lines = File.ReadAllLines(path);
            string relative = Path.GetRelativePath(root, path).Replace('\\', '/');
            bool importsNurse = label.EndsWith("_PokemonCenter_1F_EventScript_Nurse", StringComparison.Ordinal) ||
                label == "EventScript_AfterWhiteOutHeal" ||
                label.StartsWith("Common_EventScript_PkmnCenterNurse", StringComparison.Ordinal) ||
                label.StartsWith("EventScript_PkmnCenterNurse_", StringComparison.Ordinal);
            if (importsNurse && relative == "data/scripts/pkmn_center_nurse.inc")
                SourceCampaignServiceLowering.ProjectNurseConditions(root, lines);
            if(label=="EventScript_SprayWoreOff" && relative=="data/scripts/repel.inc")
                SourceSprayCompiler.Project(root,lines);
            if(label=="CableClub_OnResume" && relative=="data/scripts/cable_club.inc")
                SourceCampaignServiceLowering.ProjectCenterResume(root,lines);
            bool berryScript = SourceBerryLowering.IsEntry(label) && relative == SourceBerryLowering.PathInSource;
            if (berryScript) SourceBerryLowering.Project(root, lines);
            bool sourceMessageTiming = relative is "data/scripts/pkmn_center_nurse.inc" or "data/scripts/pc.inc" or "data/scripts/questionnaire.inc" or SourceCampaignServiceLowering.EasyChatProfilePath ||
                label=="EventScript_SprayWoreOff" && relative=="data/scripts/repel.inc" ||
                relative.EndsWith("_PokemonCenter_1F/scripts.inc", StringComparison.Ordinal) || berryScript;
            var blocks = ParseBlocks(lines, sourceMessageTiming);
            foreach (var pair in blocks)
            {
                if (allBlocks.ContainsKey(pair.Key))
                    throw new InvalidDataException($"Ambiguous source script label '{pair.Key}' appears in multiple files.");
                allBlocks.Add(pair.Key, pair.Value);
                if (pair.Key == label)
                {
                    entryPath = path;
                    entryLine = pair.Value.FirstOrDefault()?.Line ?? 0;
                }
            }
        }
        if (entryPath is null) throw new FileNotFoundException($"Source control-flow label '{label}' was not found.");
        if(entryDomains is not null&&entryConditions is not null)throw new InvalidDataException("Entry domains cannot be mixed with legacy constraints.");
        var rawBlocks=allBlocks;
        if(entryDomains is not null)
        {
            SourceEntryDomains.Validate(entryDomains);
            allBlocks=allBlocks.ToDictionary(p=>p.Key,p=>ConstrainDomains(p.Value,entryDomains),StringComparer.Ordinal);
        }
        if(entryConditions is{Count:>0})
        {
            if(entryConditions.Any(p=>!Regex.IsMatch(p.Key,@"^(VAR|FLAG)_[A-Za-z0-9_]+$")||p.Value is <0 or >65535||p.Key.StartsWith("FLAG_",StringComparison.Ordinal)&&p.Value>1))throw new InvalidDataException("Invalid source entry constraints.");
            allBlocks=allBlocks.ToDictionary(p=>p.Key,p=>Constrain(p.Value,entryConditions),StringComparer.Ordinal);
        }
        {
            var reachable = new HashSet<string>(StringComparer.Ordinal);
            var order = new List<string>();
            var pending = new Queue<string>(); pending.Enqueue(label);
            var unsupported = new List<string>();
            while (pending.Count > 0)
            {
                var current = pending.Dequeue();
                if (!reachable.Add(current)) continue;
                if (!allBlocks.TryGetValue(current, out var body)) { unsupported.Add($"missing-label:{current}"); continue; }
                order.Add(current);
                foreach (var line in body)
                {
                    if(entryDomains is not null)ValidateDomainFootprint(rawBlocks[current],line,entryDomains,root);
                    if(line.Command=="giveitem"&&entryConditions?.Keys.Any(key=>key is "VAR_0x8000" or "VAR_0x8001" or "VAR_0x8006" or "VAR_0x8007" or "VAR_RESULT")==true)
                        throw new NotSupportedException("A constrained gift scratch variable is written implicitly.");
                    if(entryConditions is{Count:>0}&&(line.Command is "special" or "specialvar" or "trainerbattle_single" or "trainerbattle_no_intro")&&!(line.Command=="special"&&line.Args=="HealPlayerParty")&&!SourceCampaignServiceLowering.PcSpecialPreservesEntry(line.Command,line.Args,entryConditions))throw new NotSupportedException("Cannot prove constrained vars unchanged across an implicit source service.");
                    if(entryConditions?.ContainsKey("VAR_0x8000")==true&&line.Command=="switch")throw new NotSupportedException("Source switch modifies constrained scratch variable.");
                    if(entryConditions?.ContainsKey("VAR_RESULT")==true&&(line.Command=="checkplayergender"||line.Command=="msgbox"&&line.Args.Contains("MSGBOX_YESNO",StringComparison.Ordinal)))throw new NotSupportedException("Constrained result is modified implicitly.");
                    if(entryConditions is{Count:>0}&&(line.Command is "setflag" or "clearflag")&&entryConditions.ContainsKey(line.Args))throw new NotSupportedException("A constrained source flag is written by a reachable block.");
                    var assigned=line.Args.Split(',',StringSplitOptions.TrimEntries);
                    if(entryConditions is{Count:>0}&&(line.Command is "setvar" or "copyvar" or "addvar" or "subvar")&&entryConditions.ContainsKey(assigned[0]))throw new NotSupportedException("A constrained source variable is written by a reachable block.");
                    var (target, kind) = TargetOf(line);
                    if (target is not null && (kind is "goto" or "call" or "branch")) pending.Enqueue(target);
                    if (!IsSupportedCommand(line.Command)) unsupported.Add(line.Command);
                }
            }

            VerifyReachableMacros(root, order.SelectMany(block => allBlocks[block]));
            var operations = new List<EventOperation>();
            var starts = new Dictionary<string, int>(StringComparer.Ordinal);
            var fixups = new List<(int Pc, string Target, bool Call, string? Variable, int Value, EventOpCode Code)>();
            foreach (var blockName in order)
            {
                starts[blockName] = operations.Count;
                foreach (var line in allBlocks[blockName])
                    Lower(line, operations, fixups, unsupported, root, timedMovements, label);
            }
            foreach (var fixup in fixups)
            {
                if (!starts.TryGetValue(fixup.Target, out var targetPc)) { unsupported.Add($"missing-label:{fixup.Target}"); continue; }
                var old = operations[fixup.Pc];
                operations[fixup.Pc] = fixup.Code switch
                {
                    EventOpCode.Call => old with { Argument = targetPc.ToString() },
                    EventOpCode.Jump => old with { Argument = targetPc.ToString() },
                    EventOpCode.StartTrainerBattle => old with { Value2 = targetPc },
                    _ => old with { Target = targetPc.ToString() }
                };
            }
            return new(label, Path.GetRelativePath(root, entryPath).Replace('\\', '/'), entryLine,
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(entryPath))), operations,
                unsupported.Distinct(StringComparer.Ordinal).ToArray(), starts[label]) {EntryConditions=entryConditions,EntryDomains=entryDomains};
        }
    }

    private static List<SourceLine> Constrain(List<SourceLine> body,IReadOnlyDictionary<string,int> conditions)
    {
        var result=new List<SourceLine>();
        foreach(var line in body)
        {
            var a=line.Args.Split(',',StringSplitOptions.TrimEntries);
            var lowered=line;
            if(a.Length==2&&conditions.TryGetValue(a[0],out int flagValue)&&a[0].StartsWith("FLAG_",StringComparison.Ordinal)&&line.Command is "goto_if_set" or "goto_if_unset" or "call_if_set" or "call_if_unset")
            {
                bool matches=line.Command.EndsWith("_unset",StringComparison.Ordinal)?flagValue==0:flagValue==1;
                if(!matches)continue;
                lowered=new(line.Command.StartsWith("call",StringComparison.Ordinal)?"call":"goto",a[1],line.Line);
            }
            if(a.Length==3&&conditions.TryGetValue(a[0],out int actual)&&ResolveLiteral(a[1],out int expected))
            {
                bool? matches=line.Command switch{"goto_if_eq" or "call_if_eq"=>actual==expected,"goto_if_ne" or "call_if_ne"=>actual!=expected,"goto_if_lt" or "call_if_lt"=>actual<expected,"goto_if_ge" or "call_if_ge"=>actual>=expected,_=>null};
                if(matches==false)continue;
                if(matches==true)lowered=new(line.Command.StartsWith("call",StringComparison.Ordinal)?"call":"goto",a[2],line.Line);
            }
            result.Add(lowered);
            if(lowered.Command is "goto" or "return" or "end")break;
        }
        return result;
    }
    private static Dictionary<string, List<SourceLine>> ParseBlocks(string[] lines, bool sourceMessageTiming)
    {
        var result = new Dictionary<string, List<SourceLine>>(StringComparer.Ordinal);
        string? current = null;
        int conditionDepth = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            if (SourceCampaignServiceLowering.IsConditionalDirective(lines[i]))
            {
                conditionDepth = Math.Max(0, conditionDepth + SourceCampaignServiceLowering.ConditionalDepthDelta(lines[i]));
                if (current is not null) result[current].Add(new("unresolved_source_condition", lines[i].Trim(), i + 1));
                continue;
            }
            var lm = Label.Match(lines[i]);
            if (lm.Success)
            {
                string next = lm.Groups["name"].Value;
                // Labels do not terminate a script. Since reachable blocks are
                // emitted in traversal order, preserve source fallthrough with
                // an explicit edge, including aliases and calls before a label.
                if (current is not null && (result[current].Count == 0 ||
                    result[current][^1].Command is not ("goto" or "return" or "end")))
                    result[current].Add(new("goto", next, i + 1));
                current = next; result[current] = [];
                if (conditionDepth > 0) result[current].Add(new("unresolved_source_condition", "conditional source label", i + 1));
                continue;
            }
            if (current is null) continue;
            // Conditional assembly/C preprocessing is not ordinary script
            // whitespace. Refuse a reachable unresolved branch instead of
            // executing both sides. Existing imported programs are unchanged.
            var cm = Command.Match(lines[i]);
            if (!cm.Success) continue;
            string command = cm.Groups["name"].Value;
            string arguments = cm.Groups["args"].Value;
            if (command == "trainerbattle_single") arguments = arguments.Split('@', 2)[0];
            if (sourceMessageTiming && command is "message" or "waitmessage" or "waitbuttonpress")
                command = "source_" + command;
            result[current].Add(new(command, arguments.Trim(), i + 1));
        }
        return result;
    }

    private static (string? Target, string Kind) TargetOf(SourceLine line)
    {
        var p = line.Args.Split(',', StringSplitOptions.TrimEntries);
        return line.Command switch
        {
            "case" => (p.LastOrDefault(),"branch"),
            "goto" or "call" => (p.LastOrDefault(), line.Command),
            "trainerbattle_single" when p.Length == 4 && IsTrainerVictoryScript(p[3]) => (p[3], "branch"),
            "call_if_set" or "call_if_unset" or "goto_if_set" or "goto_if_unset" or "goto_if_eq" or "goto_if_ne" or "goto_if_lt" or "goto_if_ge" or "call_if_eq" or "call_if_ne" or "call_if_lt" or "call_if_ge" => (p.LastOrDefault(), "branch"),
            _ => (null, "")
        };
    }

    private static bool IsTrainerVictoryScript(string name) =>
        name is not ("NULL" or "FALSE") && Regex.IsMatch(name, @"^[A-Za-z_][A-Za-z0-9_]*$");

    private static bool IsSupportedCommand(string command) => command switch
    {
        "getplayerxy" or "vsseeker_rematchid" or "checkflag" or "giveitem" or "faceplayer" or "lock" or "lockall" or "release" or "releaseall" or "compare" or "msgbox" or "message" or "closemessage" or "source_message" or "source_waitmessage" or "source_waitbuttonpress" or
        "bufferleadmonspeciesname" or "bufferitemname" or "dotimebasedevents" or "checkitem" or "removeitem" or "playmoncry" or "waitmoncry" or "waitse" or "turnobject" or "savebgm" or "fadedefaultbgm" or "playse" or "playbgm" or "playfanfare" or "waitfanfare" or "special" or "specialvar" or "pokemart" or "fadescreen" or "checkplayergender" or "hidefollower" or "dofieldeffect" or "waitfieldeffect" or "incrementgamestat" or "setvar" or "copyvar" or "setflag" or "clearflag" or "goto" or "call" or "return" or "end" or
        "call_if_set" or "call_if_unset" or "goto_if_set" or "goto_if_unset" or "goto_if_eq" or "goto_if_ne" or "goto_if_lt" or "goto_if_ge" or "call_if_eq" or "call_if_ne" or "call_if_lt" or "call_if_ge" or "waitmessage" or "waitbuttonpress" or "applymovement" or "waitmovement" or "delay" or "trainerbattle_single" or "trainerbattle_no_intro" or "fadescreenswapbuffers" or "callnative" or "textcolor" or "switch" or "case" or
        "setmetatile" or "setberrytree" or "setrespawn" or "setdynamicwarp" or "warp" or "warpsilent" or "opendoor" or "closedoor" or "waitdooranim" or "hideplayer" or "showplayer" or "addobject" or "removeobject" or "waitstate" or "setobjectxy" or "setobjectxyperm" or "copyobjectxytoperm" or "setobjectmovementtype" or "hideobjectat" or "showobjectat" => true,
        "bufferstring" or "buffernumberstring" or "showberrydescription" or "hideitemdescription" or
        "checkfieldmove" or "bufferpartymonnick" or "setfieldeffectargument" or "multichoice" => true,
        _ => false
    };

    private static int ResolveSourceDirection(string root, string token)
    {
        string path = Path.Combine(root, "include/constants/global.h");
        if (!File.Exists(path) || !Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))
            .Equals(SourceSceneRules.DirectionHeaderHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Direction enum source differs from reviewed profile.");
        return SourceSceneRules.ResolveDirection(token);
    }

    private static void Lower(SourceLine line, List<EventOperation> ops,
        List<(int Pc, string Target, bool Call, string? Variable, int Value, EventOpCode Code)> fixups, List<string> unsupported, string root, bool timedMovements, string entryLabel)
    {
        var a = line.Args.Split(',', StringSplitOptions.TrimEntries);
        if (line.Command == "checkitem" && a.Length == 1)
            a = [a[0], "1"];
        bool Literal(string token,out int value)
        {
            if(ResolveLiteral(token,out value))return true;
            if(SourceCampaignServiceLowering.TryPcLocation(root,token,out value))return true;
            if(SourceCampaignServiceLowering.TryMenuInput(root,token,out value))return true;
            if(SourceCampaignServiceLowering.TryEasyChatProfileType(root,token,out value))return true;
            if(SourceBerryLowering.TryLiteral(root,token,out value))return true;
            if(SourceSurfLowering.TryPartySize(root,token,out value))return true;
            if(!token.StartsWith("DIR_",StringComparison.Ordinal))return false;
            value=ResolveSourceDirection(root,token);return true;
        }
        switch (line.Command)
        {
            case "multichoice" when a is ["17", "6", "MULTI_YESNOINFO_2", "FALSE"]:
                ops.Add(SourceCampaignServiceLowering.LowerYesNoInfo(root));break;
            case "vsseeker_rematchid":ops.Add(SourceNormalContext.RematchNoOp(root,line.Args));break;
            case "checkfieldmove" when a.Length==1 && a[0]=="FIELD_MOVE_SURF":
                ops.Add(new(EventOpCode.SpecialVar,"CheckSurfParty002",Target:"VAR_RESULT"));break;
            case "bufferpartymonnick" when a.Length==2 && a[0]=="STR_VAR_1" && a[1]=="VAR_RESULT":
                ops.Add(new(EventOpCode.Special,"BufferSurfMember002"));break;
            case "setfieldeffectargument" when a.Length==2 && a[0]=="0" && a[1]=="VAR_RESULT":
                ops.Add(new(EventOpCode.Special,"BindSurfMember002"));break;
            case "checkflag" when a.Length==1&&a[0].StartsWith("FLAG_",StringComparison.Ordinal):
                ops.Add(new(EventOpCode.Compare,a[0],Target:"1"));break;
            case "compare" when a.Length==2 && a[0].StartsWith("VAR_",StringComparison.Ordinal):
                if(a[1].StartsWith("VAR_",StringComparison.Ordinal))
                    ops.Add(new(EventOpCode.Compare,a[0],Target:a[1]));
                else if(Literal(a[1],out var comparisonValue))
                    ops.Add(new(EventOpCode.Compare,a[0],Target:comparisonValue.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                else unsupported.Add("literal:"+a[1]);
                break;
            case "goto_if_eq" or "goto_if_ne" when a.Length==1:
                var comparison=line.Command=="goto_if_eq"?SourceComparisonOperator.Equal:SourceComparisonOperator.NotEqual;
                fixups.Add((ops.Count,a[0],false,null,0,EventOpCode.BranchIfComparison));
                ops.Add(new(EventOpCode.BranchIfComparison,Value:(int)comparison,Target:"0"));break;
            case "bufferitemname" when a.Length==2 && a[0] is "STR_VAR_1" or "STR_VAR_2" or "STR_VAR_3" &&
                Regex.IsMatch(a[1],@"^(ITEM_[A-Z0-9_]+|VAR_[A-Za-z0-9_]+|[0-9]+)$"):
                ops.Add(new(EventOpCode.Special,"BufferSourceItem002:"+a[0]+":"+a[1]));break;
            case "checkitem" or "removeitem" when a.Length==2 && ushort.TryParse(a[1],out var itemQuantity) && itemQuantity>0 &&
                Regex.IsMatch(a[0],@"^(ITEM_[A-Z0-9_]+|VAR_[A-Za-z0-9_]+|[0-9]+)$"):
                ops.Add(new(EventOpCode.SpecialVar,(line.Command=="checkitem"?"CheckSourceItem002:":"RemoveSourceItem002:")+a[0]+":"+a[1],Target:"VAR_RESULT"));break;
            case "callnative" when a.Length==1 && a[0] is "DrawSprayMenu" or "HandleSprayMenuChoice":
                ops.Add(new(EventOpCode.Special,a[0]+"002"));break;
            case "bufferstring" when a.Length==2 && a[0]=="STR_VAR_2" && a[1].StartsWith("BerryTree_Text_CareAdverb",StringComparison.Ordinal):
                var care=new SourceTextResolver(root).Resolve(SourceBerryLowering.PathInSource,a[1]);
                ops.Add(new(EventOpCode.Special,"BufferBerryCare002",Argument2:care.Text));break;
            case "buffernumberstring" when a.Length==2 && a[0]=="STR_VAR_2" && a[1]=="VAR_0x8006":
                ops.Add(new(EventOpCode.Special,"BufferBerryYield002"));break;
            case "showberrydescription" or "hideitemdescription" when line.Args.Length==0:
                SourceBerryLowering.VerifyDescriptionsOff(root);
                ops.Add(new(EventOpCode.SourceNoOp,"SourceItemDescriptionsDisabled002"));break;
            case "waitstate" when ops.LastOrDefault() is {Code:EventOpCode.Special,Argument:"DrawSprayMenu002"}:
                // The menu service owns the native waitstate until its answer.
                break;
            case "giveitem": SourceGiftItemLowering.Lower(root, entryLabel, line.Args, ops); break;
            case "lock" or "lockall": ops.Add(new(EventOpCode.LockAll)); break;
            case "release" or "releaseall": ops.Add(new(EventOpCode.ReleaseAll)); break;
            case "msgbox": SourceMessageLowering.Lower(line.Args,ops,unsupported); break;
            case "message": if (a.Length > 0) ops.Add(new(EventOpCode.Message,a[0])); break;
            case "source_message" when a.Length == 1:
                ops.Add(new(EventOpCode.Message, a[0], Value: 1)); break;
            case "source_waitmessage":
                ops.Add(new(EventOpCode.WaitMessagePrinted)); break;
            case "source_waitbuttonpress":
                ops.Add(new(EventOpCode.WaitMessageButton)); break;
            case "faceplayer": ops.Add(new(EventOpCode.FacePlayer,Target:"SELECTED")); break;
            case "closemessage": ops.Add(new(EventOpCode.CloseMessage)); break;
            case "playse": ops.Add(new(EventOpCode.PlaySe, a.FirstOrDefault() ?? "")); break;
            case "waitse" when line.Args.Length == 0: ops.Add(new(EventOpCode.WaitSe)); break;
            case "waitmoncry" when line.Args.Length == 0: ops.Add(new(EventOpCode.WaitMonCry)); break;
            case "playmoncry" when a.Length == 2 && SourceSoundService.SupportsCry(a[0], a[1]):
                ops.Add(new(EventOpCode.PlayMonCry, a[0], Argument2: a[1])); break;
            case "playbgm": ops.Add(new(EventOpCode.PlayBgm, a.FirstOrDefault() ?? "",a.Length>1&&a[1]=="TRUE"?1:0)); break;
            case "savebgm":ops.Add(new(EventOpCode.SaveBgm,a[0]));break;
            case "fadedefaultbgm":ops.Add(new(EventOpCode.FadeDefaultBgm));break;
            case "playfanfare": ops.Add(new(EventOpCode.PlayFanfare, a.FirstOrDefault() ?? "")); break;
            case "waitfanfare": ops.Add(new(EventOpCode.WaitFanfare)); break;
            case "dotimebasedevents" when line.Args.Length == 0:
                ops.Add(new(EventOpCode.Special, "DoTimeBasedEvents")); break;
            case "special" when a.Length == 1 && a[0] == "DoWaldaNamingScreen":
                ops.Add(new(EventOpCode.Special, a[0], Argument2: "VAR_0x8004")); break;
            case "special" when a.Length==1 && a[0]=="Bag_ChooseBerry":
                ops.Add(new(EventOpCode.Special,a[0],Argument2:"VAR_ITEM_ID"));
                ops.Add(new(EventOpCode.FadeScreen,"FADE_FROM_BLACK"));break;
            case "getplayerxy" when a.Length == 2 && a.All(name => name.StartsWith("VAR_", StringComparison.Ordinal)):
                ops.Add(new(EventOpCode.Special, "CapturePlayerCoordinates", Argument2: string.Join(',', a))); break;
            case "special": ops.Add(new(EventOpCode.Special, a.FirstOrDefault() ?? "")); break;
            case "hidefollower" when a.Length == 1 && a[0] == "0":
                ops.Add(new(EventOpCode.SourceNoOp, "FollowingPokemonDisabled")); break;
            case "dofieldeffect" when a.Length == 1 && a[0] == "FLDEFF_POKECENTER_HEAL":
                ops.Add(new(EventOpCode.Special, "StartPokemonCenterHeal")); break;
            case "dofieldeffect" when a.Length==1 && a[0]=="FLDEFF_USE_SURF":
                ops.Add(new(EventOpCode.Special,"UseSurf002"));break;
            case "waitfieldeffect" when a.Length == 1 && a[0] == "FLDEFF_POKECENTER_HEAL":
                ops.Add(new(EventOpCode.Special, "WaitPokemonCenterHeal")); break;
            case "pokemart": ops.Add(SourceCampaignServiceLowering.Pokemart(root,line.Args)); break;
            case "specialvar" when a.Length == 2 && !string.IsNullOrWhiteSpace(a[0]) && a[0].StartsWith("VAR_", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(a[1]):
                ops.Add(new(EventOpCode.SpecialVar, a[1], Target: a[0])); break;
            case "trainerbattle_no_intro" when a.Length==2&&a.All(value=>!string.IsNullOrWhiteSpace(value)):
                ops.Add(new(EventOpCode.StartTrainerBattle,a[0],TrainerBattleEntry.NoIntro,Target:"",Argument2:a[1]));break;
            case "switch" when a.Length==1&&a[0].StartsWith("VAR_",StringComparison.Ordinal):
                ops.Add(new(EventOpCode.CopyVar,"VAR_0x8000",Target:a[0]));break;
            case "case" when a.Length==2&&Literal(a[0],out int caseValue):
                ops.Add(new(EventOpCode.Compare,"VAR_0x8000",Target:caseValue.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                fixups.Add((ops.Count,a[1],false,null,0,EventOpCode.BranchIfComparison));ops.Add(new(EventOpCode.BranchIfComparison,Value:(int)SourceComparisonOperator.Equal,Target:"0"));break;
            case "trainerbattle_single" when (a.Length == 3 || a is [_, _, _, "NULL" or "FALSE"]) &&
                a.Take(3).All(value => !string.IsNullOrWhiteSpace(value)):
                ops.Add(new(EventOpCode.StartTrainerBattle, a[0], Target: a[1], Argument2: a[2])); break;
            case "trainerbattle_single" when a.Length == 4 && IsTrainerVictoryScript(a[3]) &&
                a.Take(3).All(value => !string.IsNullOrWhiteSpace(value)):
                fixups.Add((ops.Count, a[3], false, null, 0, EventOpCode.StartTrainerBattle));
                ops.Add(new(EventOpCode.StartTrainerBattle, a[0], TrainerBattleEntry.WithVictoryScript,
                    Target: a[1], Argument2: a[2]));
                break;
            case "bufferleadmonspeciesname" when a.Length==1&&a[0]=="STR_VAR_1":ops.Add(new(EventOpCode.Special,"BufferLeadSpeciesName"));break;
            case "turnobject" when a.Length==2:
                _=ResolveSourceDirection(root,a[1]);ops.Add(new(EventOpCode.Face,a[1].Replace("DIR_","",StringComparison.Ordinal),Target:a[0]=="LOCALID_PLAYER"?"PLAYER":a[0]));break;
            case "fadescreenswapbuffers" when a.Length==1&&a[0] is "FADE_TO_BLACK" or "FADE_FROM_BLACK":ops.Add(new(EventOpCode.Special,"HardwareFade:"+a[0]));break;
            case "textcolor" when a.Length==1&&a[0] is "NPC_TEXT_COLOR_FEMALE" or "NPC_TEXT_COLOR_MALE":ops.Add(new(EventOpCode.SourceNoOp,"TextColorUnused"));break;
            case "callnative" when a.Length==1&&a[0]=="UpdateFollowingPokemon":
                if(!Regex.IsMatch(File.ReadAllText(Path.Combine(root,"include/config/overworld.h")),@"(?m)^#define\s+OW_FOLLOWERS_ENABLED\s+FALSE\b"))throw new NotSupportedException("Active Pokemon followers unavailable.");
                ops.Add(new(EventOpCode.SourceNoOp,"FollowingPokemonDisabled"));break;
            case "fadescreen": ops.Add(new(EventOpCode.FadeScreen, a.FirstOrDefault() ?? "")); break;
            case "setberrytree":ops.Add(NativeBerryInitializationCompiler.Lower(line.Args,root));break;
            case "setmetatile" when a.Length==4&&ushort.TryParse(a[0],out var mx)&&ushort.TryParse(a[1],out var my)&&a[3] is "TRUE" or "FALSE":
                var match=Regex.Match(File.ReadAllText(Path.Combine(root,"include/constants/metatile_labels.h")),@"(?m)^#define\s+"+Regex.Escape(a[2])+@"\s+0x([0-9a-fA-F]+)\s*$");
                if(!match.Success)throw new NotSupportedException("Unresolved metatile: "+a[2]);
                ops.Add(new(EventOpCode.SetMetatile,$"{mx}:{my}:{a[2]}:{a[3]=="TRUE"}",Convert.ToInt32(match.Groups[1].Value,16)));break;
            case "setrespawn" when a.Length==1:ops.Add(new(EventOpCode.SetRespawn,a[0]));break;
            case "setdynamicwarp" when a.Length==3 && int.TryParse(a[1],out var dx) && int.TryParse(a[2],out var dy) && dx>=0 && dy>=0:
                ops.Add(new(EventOpCode.SetDynamicWarp,a[0],dx,Value2:dy));break;
            case "checkplayergender": ops.Add(new(EventOpCode.Special, "CheckPlayerGender")); break;
            case "incrementgamestat" when a.Length >= 1: ops.Add(new(EventOpCode.AddVar, $"GAME_STAT_{a[0]}", 1)); break;
            case "delay" when a.Length >= 1 && int.TryParse(a[0], out var delay): ops.Add(new(EventOpCode.Delay, Value: delay)); break;
            case "waitmovement" when timedMovements:
                ops.Add(NativeSourceMovementCompiler.LowerWait(a));break;
            case "waitmovementall" when timedMovements:ops.Add(new(EventOpCode.WaitMovementAll));break;
            case "waitmovement": ops.Add(string.Equals(a.FirstOrDefault(), "0", StringComparison.Ordinal)
                ? new(EventOpCode.WaitMovementAll) : new(EventOpCode.WaitMovement, Target: "PLAYER")); break;
            case "waitstate": ops.Add(new(EventOpCode.WaitState, string.IsNullOrWhiteSpace(a.FirstOrDefault()) ? "MAP_TRANSITION" : a[0])); break;
            case "opendoor": ops.Add(new(EventOpCode.OpenDoor, line.Args)); break;
            case "closedoor": ops.Add(new(EventOpCode.CloseDoor, line.Args)); break;
            case "waitdooranim": ops.Add(new(EventOpCode.WaitDoorAnimation)); break;
            case "hideplayer": ops.Add(new(EventOpCode.HidePlayer)); break;
            case "showplayer": ops.Add(new(EventOpCode.ShowPlayer)); break;
            case "addobject" when a.Length >= 1: ops.Add(new(EventOpCode.AddObject, a[0])); break;
            case "removeobject" when a.Length >= 1: ops.Add(new(EventOpCode.RemoveObject, Target: a[0])); break;
            case "hideobjectat" or "showobjectat" when a.Length == 2 && a[1].StartsWith("MAP_", StringComparison.Ordinal):
                ops.Add(new(EventOpCode.SetObjectHidden, a[1], line.Command == "hideobjectat" ? 1 : 0, a[0]));
                break;
            case "copyobjectxytoperm" when a.Length == 1 && Regex.IsMatch(a[0], @"^LOCALID_[A-Za-z0-9_]+$"):
                ops.Add(new(EventOpCode.SetObjectPermanentPosition, "current", Target: a[0])); break;
            case "setobjectxy" or "setobjectxyperm" when a.Length >= 3 && ushort.TryParse(a[1], out var objectX) && ushort.TryParse(a[2], out var objectY):
                ops.Add(new(line.Command=="setobjectxy"?EventOpCode.SetObjectPosition:EventOpCode.SetObjectPermanentPosition, Target: a[0]=="LOCALID_PLAYER"?"PLAYER":a[0], Value: objectX, Value2: objectY)); break;
            case "setobjectmovementtype" when a.Length >= 2:
                ops.Add(new(EventOpCode.SetObjectMovementType, a[1], Target: a[0])); break;
            case "warp" or "warpsilent" when a.Length >= 3 && ushort.TryParse(a[1], out var wx) && ushort.TryParse(a[2], out var wy):
                ops.Add(new(line.Command == "warp" ? EventOpCode.WarpToPosition : EventOpCode.WarpSilent, $"{a[0]}:{wx}:{wy}")); break;
            case "applymovement" when a.Length >= 2:
                if(timedMovements)
                {
                    ops.Add(NativeSourceMovementCompiler.LowerApply(a, root));
                    break;
                }
                var movement = NativeSourceMovementCompiler.Compile(a[1], root);
                if (!movement.IsSupported) { unsupported.AddRange(movement.UnsupportedCommands); break; }
                foreach (var instruction in movement.Instructions)
                {
                    var target = string.Equals(a[0], "LOCALID_PLAYER", StringComparison.Ordinal) ? "PLAYER" : a[0];
                    if (instruction.Kind == SourceMovementKind.Directional)
                        ops.Add(new(EventOpCode.ApplyMovement, instruction.Direction!.Value.ToString().ToUpperInvariant(), 1, target));
                    else if (instruction.Kind == SourceMovementKind.InPlace)
                        ops.Add(new(EventOpCode.AnimateInPlace, instruction.Direction!.Value.ToString().ToUpperInvariant(), instruction.DurationTicks, target));
                    else if (instruction.Kind == SourceMovementKind.OriginalDirection)
                        ops.Add(new(EventOpCode.Face, "ORIGINAL", Target: target));
                    else if (instruction.Kind == SourceMovementKind.FacePlayer)
                        ops.Add(new(EventOpCode.FacePlayer, Target: target));
                    else if (instruction.Kind == SourceMovementKind.Visibility)
                        ops.Add(new(EventOpCode.SetObjectHidden, Target: target));
                    else
                        ops.Add(new(EventOpCode.MovementDelay, Target: target, Value: instruction.DurationTicks));
                    if (instruction.Kind != SourceMovementKind.OriginalDirection)
                        ops.Add(new(EventOpCode.WaitMovement, Target: target));
                }
                break;
            // These waits are presentation-boundary acknowledgements.  The
            // deterministic headless executor has no keyboard/dialogue pump,
            // so preserve ordering with one logical tick instead of inventing
            // an audio effect or silently dropping the source command.
            case "waitmessage" or "waitbuttonpress": ops.Add(new(EventOpCode.Delay, Value: 0)); break;
            case "setvar" when a.Length >= 2 && Literal(a[1], out var sv): ops.Add(new(EventOpCode.SetVar, a[0], sv)); break;
            case "setvar" when a.Length==2 && a[0].StartsWith("VAR_OBJ_GFX_ID_",StringComparison.Ordinal) && a[1].StartsWith("OBJ_EVENT_GFX_",StringComparison.Ordinal):
                ops.Add(new(EventOpCode.SetGraphicsVariable,a[0],SourceGraphicsEnum.Resolve(root,a[1]),Argument2:a[1]));break;
            case "setvar" when a.Length >= 2 && a[1].StartsWith("LOCALID_", StringComparison.Ordinal):
                // Preserve source object identity for later applymovement/face_player.
                ops.Add(new(EventOpCode.SetVar, a[0], Target: a[1])); break;
            case "copyvar":
                var copyArgs = ParseCopyVarArguments(line.Args);
                if (copyArgs.Length == 2) ops.Add(new(EventOpCode.CopyVar, copyArgs[0], Target: copyArgs[1]));
                else unsupported.Add(line.Command);
                break;
            case "addvar" when a.Length >= 2 && Literal(a[1], out var addValue):
                ops.Add(new(EventOpCode.AddVar, a[0], addValue)); break;
            case "subvar" when a.Length >= 2:
                ops.Add(new(EventOpCode.SubVar, a[0], Target: a[1])); break;
            case "setflag" when a.Length >= 1: ops.Add(new(EventOpCode.SetFlag, a[0])); break;
            case "clearflag" when a.Length >= 1: ops.Add(new(EventOpCode.ClearFlag, a[0])); break;
            case "return": ops.Add(new(EventOpCode.Return)); break;
            case "end": ops.Add(new(EventOpCode.End)); break;
            case "goto": fixups.Add((ops.Count, a.Last(), false, null, 0, EventOpCode.Jump)); ops.Add(new(EventOpCode.Jump, "0")); break;
            case "call": fixups.Add((ops.Count, a.Last(), true, null, 0, EventOpCode.Call)); ops.Add(new(EventOpCode.Call, "0")); break;
            case "call_if_set" or "call_if_unset" when a.Length==2:
                var conditionalCall=line.Command=="call_if_set"?EventOpCode.CallIfFlagSet:EventOpCode.CallIfFlagUnset;
                fixups.Add((ops.Count,a[1],true,a[0],0,conditionalCall));ops.Add(new(conditionalCall,a[0],Target:"0"));break;
            case "goto_if_set" or "goto_if_unset" when a.Length >= 2:
                var flagCode = line.Command == "goto_if_set" ? EventOpCode.BranchIfFlagSet : EventOpCode.BranchIfFlagUnset;
                fixups.Add((ops.Count, a[^1], false, a[0], 0, flagCode)); ops.Add(new(flagCode, a[0], Target: "0")); break;
            case "goto_if_eq" or "goto_if_ne" when a.Length >= 3 && Literal(a[1], out var v):
                var varCode = line.Command == "goto_if_eq" ? EventOpCode.BranchIf : EventOpCode.BranchIfNot;
                fixups.Add((ops.Count, a[^1], false, a[0], v, varCode)); ops.Add(new(varCode, a[0], v, "0")); break;
            case "goto_if_lt" or "goto_if_ge" when a.Length >= 3 && Literal(a[1], out var rangeGotoValue):
                var gotoComparison = line.Command == "goto_if_lt" ? SourceComparisonOperator.LessThan : SourceComparisonOperator.GreaterThanOrEqual;
                ops.Add(new(EventOpCode.Compare, a[0], Target: a[1].StartsWith("DIR_",StringComparison.Ordinal)?rangeGotoValue.ToString():a[1]));
                fixups.Add((ops.Count, a[^1], false, null, 0, EventOpCode.BranchIfComparison));
                ops.Add(new(EventOpCode.BranchIfComparison, Value: (int)gotoComparison, Target: "0"));
                break;
            case "call_if_eq" or "call_if_ne" when a.Length >= 3:
                if (!Literal(a[1], out var callValue)) { unsupported.Add($"literal:{a[1]}"); break; }
                var callComparison = line.Command == "call_if_eq" ? SourceComparisonOperator.Equal : SourceComparisonOperator.NotEqual;
                ops.Add(new(EventOpCode.Compare, a[0], Target: a[1].StartsWith("DIR_",StringComparison.Ordinal)?callValue.ToString():a[1]));
                fixups.Add((ops.Count, a[^1], true, null, 0, EventOpCode.CallIfComparison));
                ops.Add(new(EventOpCode.CallIfComparison, Value: (int)callComparison, Target: "0"));
                break;
            case "call_if_lt" or "call_if_ge" when a.Length >= 3:
                if (!Literal(a[1], out var rangeValue)) { unsupported.Add($"literal:{a[1]}"); break; }
                var rangeComparison = line.Command == "call_if_lt" ? SourceComparisonOperator.LessThan : SourceComparisonOperator.GreaterThanOrEqual;
                ops.Add(new(EventOpCode.Compare, a[0], Target: a[1].StartsWith("DIR_",StringComparison.Ordinal)?rangeValue.ToString():a[1]));
                fixups.Add((ops.Count, a[^1], true, null, 0, EventOpCode.CallIfComparison));
                ops.Add(new(EventOpCode.CallIfComparison, Value: (int)rangeComparison, Target: "0"));
                break;
            default: unsupported.Add(line.Command); break;
        }
    }

    private static bool ResolveLiteral(string token, out int value)
    {
        if (int.TryParse(token, out value)) return true;
        value = token.Trim().ToUpperInvariant() switch
        {
            "MALE" or "FALSE" or "NO" => 0,
            "FEMALE" or "TRUE" or "YES" => 1,
            _ => int.MinValue
        };
        return value != int.MinValue;
    }

    private static string[] ParseCopyVarArguments(string args)
        => args.Split(',', StringSplitOptions.TrimEntries)
            .SelectMany(part => part.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Where(token => !token.StartsWith("warn=", StringComparison.OrdinalIgnoreCase))
            .ToArray();
}

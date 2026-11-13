using System.Text.Json;
using System.Text.RegularExpressions;

namespace Emerald.World;

/// <summary>Source validation for the bounded service boundaries represented
/// by the existing Special opcode. It does not execute services or infer stock
/// from a map name, and rejects unresolved directives inside a stock list.</summary>
public static class SourceCampaignServiceLowering001
{
    internal const string EasyChatProfilePath002 = "data/scripts/profile_man.inc";
    internal const string YesNoInfo002 = "ScriptMultichoiceYesNoInfo002";

    internal static EventOperation LowerYesNoInfo002(string root)
    {
        string menus = File.ReadAllText(Path.Combine(root, "src/data/script_menu.h"));
        if (!Regex.IsMatch(menus, @"MultichoiceList_YesNoInfo2\[\]\s*=\s*\{\s*\{gText_Yes\},\s*\{gText_No\},\s*\{gText_Info2\},\s*\};") ||
            !Regex.IsMatch(menus, @"\[MULTI_YESNOINFO_2\]\s*=\s*MULTICHOICE\(MultichoiceList_YesNoInfo2\)"))
            throw new NotSupportedException("Unreviewed YES/NO/INFO source menu.");
        return new(EventOpCode.Special, YesNoInfo002);
    }

    internal static bool TryEasyChatProfileType002(string root, string token, out int value)
    {
        value = 0;
        if (token is not ("EASY_CHAT_TYPE_PROFILE" or "EASY_CHAT_TYPE_QUESTIONNAIRE")) return false;
        value = token == "EASY_CHAT_TYPE_PROFILE" ? 0 : 20;
        string types = File.ReadAllText(Path.Combine(root, "include/constants/easy_chat.h"));
        if (!Regex.IsMatch(types, @"(?m)^#define\s+" + token + @"\s+" + value + @"[ \t\r]*$"))
            throw new NotSupportedException("Unreviewed Easy Chat profile type.");
        return true;
    }

    internal static void ProjectCenterResume002(string root,string[] lines)
    {
        string config=File.ReadAllText(Path.Combine(root,"include/config/overworld.h"));
        string link=File.ReadAllText(Path.Combine(root,"src/link.c"));
        if(!Regex.IsMatch(config,@"(?m)^#define\s+OW_FLAG_MOVE_UNION_ROOM_CHECK\s+0\s*(?://.*)?$") ||
            !Regex.IsMatch(link,@"bool32 ShouldCheckForUnionRoom\(void\)\s*\{\s*#ifdef PORTABLE\s*(?://[^\r\n]*\r?\n\s*)*return FALSE;\s*#endif"))
            throw new NotSupportedException("Unreviewed portable Union Room resume configuration.");
        int start=Array.FindIndex(lines,line=>line.Trim()=="CableClub_OnResume:");
        string[] expected=["special InitUnionRoom",".if OW_FLAG_MOVE_UNION_ROOM_CHECK != 0","return",".else","end",".endif"];
        if(start<0 || start+expected.Length>=lines.Length ||
            !lines.Skip(start+1).Take(expected.Length).Select(line=>line.Trim()).SequenceEqual(expected))
            throw new NotSupportedException("The source Center resume script changed.");
        foreach(int offset in new[]{2,3,4,6})lines[start+offset]="";
    }

    internal static bool PcSpecialPreservesEntry(string command,string argument,IReadOnlyDictionary<string,int> conditions)
        =>command=="special"&&conditions.Keys.All(key=>key is "FLAG_SYS_PC_LANETTE" or "FLAG_SYS_GAME_CLEAR")&&
            argument is "DoPCTurnOnEffect" or "DoPCTurnOffEffect" or "ScriptMenu_CreatePCMultichoice" or
                "PlayerPC" or "ShowPokemonStorageSystemPC";
    internal static bool TryMenuInput(string root,string token,out int value)
    {
        value=0;
        if(token!="MULTI_B_PRESSED")return false;
        string source=File.ReadAllText(Path.Combine(root,"include/constants/script_menu.h"));
        var match=Regex.Match(source,@"(?m)^\s*#define\s+MULTI_B_PRESSED\s+(\d+)\s*(?://.*)?$");
        if(!match.Success||!int.TryParse(match.Groups[1].Value,out value)||value!=127)
            throw new NotSupportedException("Unreviewed native multichoice cancellation value.");
        return true;
    }
    internal static bool IsConditionalDirective(string line)
        => Regex.IsMatch(line, @"^\s*(?:\.(?:if|ifdef|ifndef|elseif|else|endif)|#\s*(?:if|ifdef|ifndef|elif|else|endif))\b");
    internal static int ConditionalDepthDelta(string line)
        => Regex.IsMatch(line, @"^\s*(?:\.|#\s*)if(?:def|ndef)?\b") ? 1
            : Regex.IsMatch(line, @"^\s*(?:\.|#\s*)endif\b") ? -1 : 0;

    internal static void ProjectNurseConditions(string root, string[] lines)
    {
        string configuration = File.ReadAllText(Path.Combine(root, "include/config/overworld.h"));
        string version = File.ReadAllText(Path.Combine(root, "include/constants/global.h"));
        if (!Regex.IsMatch(configuration, @"(?m)^\s*#define\s+OW_FLAG_MOVE_UNION_ROOM_CHECK\s+0\s*(?://.*)?$") ||
            !version.Contains("#define GAME_VERSION (VERSION_EMERALD)", StringComparison.Ordinal))
            throw new NotSupportedException("The reviewed Emerald nurse configuration differs.");

        for (int i = 0; i < lines.Length; i++)
        {
            bool? include = lines[i].Trim() switch
            {
                ".if !IS_FRLG" => true,
                ".if OW_UNION_DISABLE_CHECK == FALSE && OW_FLAG_MOVE_UNION_ROOM_CHECK != 0" => false,
                _ => null
            };
            if (include is null) continue;
            lines[i] = "";
            for (i++; i < lines.Length && lines[i].Trim() != ".endif"; i++)
            {
                if (IsConditionalDirective(lines[i]))
                    throw new NotSupportedException("Unreviewed nested nurse condition.");
                if (include == false) lines[i] = "";
            }
            if (i == lines.Length) throw new InvalidDataException("Unterminated nurse condition.");
            lines[i] = "";
        }
    }

    public static EventOperation Pokemart(string root, string argument)
    {
        string label = argument.Trim();
        if (!Regex.IsMatch(label, @"^[A-Za-z_][A-Za-z0-9_]*$"))
            throw new NotSupportedException("Invalid source pokemart list label.");
        var labelPattern = new Regex(@"^\s*" + Regex.Escape(label) + @":{1,2}\s*(?:@.*)?$", RegexOptions.CultureInvariant);
        var matches = new List<(string[] Lines, int Start)>();
        foreach (string file in NativeSourceMovementCompiler.EnumerateSourceScriptFiles(root))
        {
            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
                if (labelPattern.IsMatch(lines[i]))
                    matches.Add((lines, i + 1));
        }
        if (matches.Count != 1) throw new InvalidDataException("Missing or ambiguous source pokemart list: " + label);
        var match = matches[0];
        int conditionDepth = 0;
        for (int i = 0; i < match.Start - 1; i++)
            if (IsConditionalDirective(match.Lines[i])) conditionDepth = Math.Max(0, conditionDepth + ConditionalDepthDelta(match.Lines[i]));
        if (conditionDepth > 0) throw new NotSupportedException("Pokemart list is under an unresolved source condition: " + label);
        var items = new List<string>();
        bool complete = false;
        for (int i = match.Start; i < match.Lines.Length; i++)
        {
            string line = match.Lines[i].Split('@')[0].Trim();
            if (line.Length == 0) continue;
            if (line == "pokemartlistend") { complete = true; break; }
            var entry = Regex.Match(line, @"^\.2byte\s+(ITEM_[A-Z0-9_]+(?:\s*,\s*ITEM_[A-Z0-9_]+)*)$");
            if (!entry.Success) throw new NotSupportedException("Unresolved command or condition in source pokemart list: " + line);
            items.AddRange(entry.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries));
        }
        if (!complete || items.Count == 0 || items.Distinct(StringComparer.Ordinal).Count() != items.Count)
            throw new InvalidDataException("Incomplete or duplicate source pokemart list: " + label);
        return new(EventOpCode.Special, "Pokemart:" + label, Argument2: JsonSerializer.Serialize(items));
    }

    public static bool TryPcLocation(string root, string token, out int value)
    {
        value = 0;
        if (!token.StartsWith("PC_LOCATION_", StringComparison.Ordinal)) return false;
        string header = File.ReadAllText(Path.Combine(root, "include/constants/field_specials.h"));
        var block = Regex.Match(header, @"enum\s+PCLocation\s*\{([^}]*)\}", RegexOptions.Singleline);
        string[] expected = ["PC_LOCATION_OTHER", "PC_LOCATION_BRENDANS_HOUSE", "PC_LOCATION_MAYS_HOUSE", "PC_LOCATION_PLAYER_HOUSE_FRLG"];
        var entries = block.Success ? block.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) : [];
        if (!entries.SequenceEqual(expected)) throw new NotSupportedException("Unreviewed source PC location enum.");
        value = Array.IndexOf(entries, token);
        if (value < 0) throw new NotSupportedException("Unknown source PC location: " + token);
        return true;
    }
    public static void ValidatePublishedPokemart(EventOperation operation)
        => _ = ReadPublishedPokemart(operation);

    public static string[] ReadPublishedPokemart(EventOperation operation)
    {
        string[] basic=["ITEM_POTION","ITEM_ANTIDOTE","ITEM_PARALYZE_HEAL","ITEM_AWAKENING"];
        string[] petalburg=["ITEM_POKE_BALL","ITEM_POTION","ITEM_ANTIDOTE","ITEM_PARALYZE_HEAL","ITEM_AWAKENING",
            "ITEM_ESCAPE_ROPE","ITEM_REPEL","ITEM_X_SPEED","ITEM_X_ATTACK","ITEM_X_DEFENSE","ITEM_ORANGE_MAIL"];
        string[] expected=operation.Argument switch
        {
            "Pokemart:OldaleTown_Mart_Pokemart_Basic"=>basic,
            "Pokemart:OldaleTown_Mart_Pokemart_Expanded"=>new[]{"ITEM_POKE_BALL"}.Concat(basic).ToArray(),
            "Pokemart:PetalburgCity_Mart_Pokemart_Basic"=>petalburg,
            "Pokemart:PetalburgCity_Mart_Pokemart_Expanded"=>new[]{"ITEM_POKE_BALL","ITEM_GREAT_BALL","ITEM_POTION","ITEM_SUPER_POTION"}.Concat(petalburg.Skip(2)).ToArray(),
            _=>throw new NotSupportedException("This published shop has no reviewed Application consumer.")
        };
        string[] items;
        try{items=JsonSerializer.Deserialize<string[]>(operation.Argument2)??throw new InvalidDataException("Missing shop items.");}
        catch(JsonException ex){throw new InvalidDataException("Invalid published shop list.",ex);}
        if(!items.SequenceEqual(expected,StringComparer.Ordinal))throw new InvalidDataException("The imported shop list differs from its reviewed consumer contract.");
        return items;
    }
}

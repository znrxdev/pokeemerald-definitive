using System.Text.RegularExpressions;
namespace Emerald.World;

/// <summary>The single reviewed scene profile: no intro/facing, continue script,
/// and bypass the defeated check. This does not implement other trainer modes.</summary>
public static class SourceTrainerNoIntro131
{
    public static void VerifySource(string root)
    {
        string macros=File.ReadAllText(Path.Combine(root,"asm/macros/event.inc"));
        var match=Regex.Match(macros,@"(?ms)^\s*\.macro trainerbattle_no_intro trainer:req, lose_text:req\s*\n(?<body>.*?)^\s*\.endm");
        const string expected=@"trainerbattle LOCALID_NONE, \trainer, NULL, \lose_text, NULL, LOCALID_NONE, TRAINER_NONE, NULL, NULL, NULL, NULL, NULL, FALSE, TRUE, FALSE, FALSE, TRUE, FALSE, FALSE, TRUE";
        if(!match.Success||Regex.Replace(match.Groups["body"].Value.Trim(),@"\s+"," ")!=expected)
            throw new NotSupportedException("Trainer no-intro macro changed; scene profile not compiled.");
        string setup=File.ReadAllText(Path.Combine(root,"src/battle_setup.c"));
        foreach(string literal in new[]{"bool32 isTrainerDefeated = !battleParams->params.skipFlagCheck && GetTrainerFlag();","PUSH_IF_SET(EventSnippet_ShowTrainerIntroMsg, battleParams->params.introTextA)","PUSH_IF_ELSE(EventSnippet_GotoPostBattleScript, EventSnippet_EndTrainerBattle, battleParams->params.continueScript)"})
            if(!setup.Contains(literal,StringComparison.Ordinal))throw new NotSupportedException("Native trainer scene entry/return contract changed.");
    }
}

using System.Text.RegularExpressions;

namespace Emerald.World;

public static partial class NativeSourceControlFlowCompiler
{
    // Inspect only dependencies of reachable source commands, once per compilation.
    // Already compiled programs and authored operations never need these files.
    private static void VerifyReachableMacros(string root, IEnumerable<SourceLine> lines)
    {
        bool usesSwitch = false, usesTrainer = false;
        foreach (var line in lines)
        {
            usesSwitch |= line.Command is "switch" or "case";
            usesTrainer |= line.Command == "trainerbattle_no_intro";
        }
        if (!usesSwitch && !usesTrainer)
            return;

        string macros = File.ReadAllText(Path.Combine(root, "asm/macros/event.inc"));
        void Verify(string signature, string expansion)
        {
            var match = Regex.Match(macros, @"(?ms)^\s*\.macro " + Regex.Escape(signature) + @"\s*\n(?<body>.*?)^\s*\.endm");
            if (!match.Success || Regex.Replace(match.Groups["body"].Value.Trim(), @"\s+", " ") != expansion)
                throw new NotSupportedException($"Source macro changed: {signature}.");
        }

        if (usesSwitch)
        {
            Verify("switch var:req", @"copyvar VAR_0x8000, \var");
            Verify("case condition:req, dest:req", @"compare VAR_0x8000, \condition goto_if_eq \dest");
        }

        if (!usesTrainer)
            return;
        Verify("trainerbattle_no_intro trainer:req, lose_text:req",
            @"trainerbattle LOCALID_NONE, \trainer, NULL, \lose_text, NULL, LOCALID_NONE, TRAINER_NONE, NULL, NULL, NULL, NULL, NULL, FALSE, TRUE, FALSE, FALSE, TRUE, FALSE, FALSE, TRUE");
        string setup = File.ReadAllText(Path.Combine(root, "src/battle_setup.c"));
        string[] requirements =
        [
            "bool32 isTrainerDefeated = !battleParams->params.skipFlagCheck && GetTrainerFlag();",
            "PUSH_IF_SET(EventSnippet_ShowTrainerIntroMsg, battleParams->params.introTextA)",
            "PUSH_IF_ELSE(EventSnippet_GotoPostBattleScript, EventSnippet_EndTrainerBattle, battleParams->params.continueScript)"
        ];
        if (requirements.Any(literal => !setup.Contains(literal, StringComparison.Ordinal)))
            throw new NotSupportedException("Native trainer scene entry/return contract changed.");
    }
}

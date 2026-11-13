using System.Text.Json;

namespace Emerald.Application;

/// <summary>Original tutorial back, text controls and local controller constants.
/// Shared mon effects are bounded adaptations; this does not certify a complete
/// native animation scheduler or native per-frame RNG.</summary>
public static class SourceWallyPresentation002
{
    private sealed record Profile(int Schema,string TrainerSymbol,string Resource,string ResourceSha256,
        int Width,int Height,int Frames,int Idle,int[] ThrowFrames,int[] ThrowTicks,
        int[] TrainerCenter,int InitialSlideSteps,int SendOutTranslationSteps,int SendOutDelay,
        int ReturnSlideSteps,int HealthboxSlideSteps,int[] ThrowOrigin,int ThrowReleaseTick,
        int ActionWait,int MoveWait,int[] BagSteps,int TextPause,Dictionary<string,string> Text);
    private static readonly Profile Data=Load();
    private static Profile Load()
    {
        using var stream=typeof(SourceWallyPresentation002).Assembly.GetManifestResourceStream("Emerald.Application.Data.wally-presentation-002.json")
            ??throw new InvalidDataException("The original Wally presentation profile is missing.");
        var p=JsonSerializer.Deserialize<Profile>(stream)??throw new InvalidDataException("Empty tutorial profile.");
        if(p.Schema!=1 || p.TrainerSymbol!="TRAINER_PIC_WALLY" || !p.Resource.StartsWith("res://BattleTutorial002/",StringComparison.Ordinal) ||
            p.ResourceSha256.Length!=64 || p.Width!=64 || p.Height!=64 || p.Frames!=4 || p.Idle!=3 ||
            !p.ThrowFrames.SequenceEqual(new[]{0,1,2,0,3}) || !p.ThrowTicks.SequenceEqual(new[]{24,9,24,9,50}) ||
            !p.TrainerCenter.SequenceEqual(new[]{80,80}) || !p.ThrowOrigin.SequenceEqual(new[]{64,91}) ||
            p.InitialSlideSteps!=120 || p.SendOutTranslationSteps!=50 || p.SendOutDelay!=31 || p.ReturnSlideSteps!=48 ||
            p.HealthboxSlideSteps!=23 || p.ThrowReleaseTick!=24 || p.ActionWait!=64 || p.MoveWait!=80 ||
            !p.BagSteps.SequenceEqual(new[]{102,204,306}) || p.TextPause!=127 ||
            new[]{"Wild","Go","Recall","Throw","UseItem","Caught"}.Any(key=>!p.Text.ContainsKey(key)))
            throw new InvalidDataException("Unreviewed tutorial presentation contract.");
        return p;
    }
    public static string Resource=>Data.Resource;
    public static int InitialSlideSteps=>Data.InitialSlideSteps;
    public static int SendOutDelay=>Data.SendOutDelay;
    public static int HealthboxSlideSteps=>Data.HealthboxSlideSteps;
    public static int ReturnSlideSteps=>Data.ReturnSlideSteps;
    public static int ThrowReleaseTick=>Data.ThrowReleaseTick;
    public static int ThrowTotalTicks=>Data.ThrowTicks.Sum();
    public static int TextPause=>Data.TextPause;
    public static int SendOutTicks=>SendOutDelay+BattleEntranceTiming008.SendOutTicks+HealthboxSlideSteps;
    public static int SendOutCryTick=>SendOutDelay+BattleEntranceTiming008.SendOutCryTick;

    // Special animation task passes after the initial 64-tick text wait.
    // The first script pass launches the particle and palette tasks. Delay 10
    // then yields through WaitAnimFrameCount before the shrink initializer.
    public const int RecallSoundTick = 0;
    public const string RecallSound = "SE_BALL_OPEN";
    public const int RecallShrinkTick = 12;
    public const int RecallHideTick = 23;
    public const int RecallParticleX = 72, RecallParticleY = 112;
    public const byte RecallRed5 = 31, RecallGreen5 = 22, RecallBlue5 = 30;
    public readonly record struct RecallFrame(int Matrix, int MonPalette, int BackgroundPalette)
    {
        public bool MonVisible => Matrix != 0;
    }
    private static readonly RecallFrame[] RecallFrames = BuildRecall();
    public static int RecallTicks => RecallFrames.Length;
    public static RecallFrame RecallAt(int tick) => RecallFrames[tick];

    private static RecallFrame[] BuildRecall()
    {
        var frames = new List<RecallFrame>();
        var fade = new SourcePaletteFade005(0,16);
        for (int tick = 0; ; tick++)
        {
            if (tick != 0) fade.Tick();
            int matrix = tick >= RecallHideTick ? 0 : 0x100 + Math.Max(0,tick - RecallShrinkTick) * 0x30;
            frames.Add(new(matrix,Math.Min(16,tick),fade.Background));
            if (fade.Active) continue;
            if (fade.Background == 0) return frames.ToArray();
            fade = new SourcePaletteFade005(16,0);
        }
    }

    public static int BackFrame(int tick)
    {
        if(tick<0)throw new ArgumentOutOfRangeException(nameof(tick));
        for(int i=0;i<Data.ThrowFrames.Length;i++)
        {if(tick<Data.ThrowTicks[i])return Data.ThrowFrames[i];tick-=Data.ThrowTicks[i];}
        return Data.Idle;
    }
    public static string Text(string key)
    {
        string value=Data.Text[key].Replace("{B_OPPONENT_MON1_NAME}","RALTS",StringComparison.Ordinal)
            .Replace("{B_PLAYER_MON1_NAME}","ZIGZAGOON",StringComparison.Ordinal)
            .Replace("{B_BUFF1}","ZIGZAGOON",StringComparison.Ordinal).Replace("{B_DEF_NAME}","RALTS",StringComparison.Ordinal)
            .Replace("{B_ATK_TRAINER_NAME_WITH_CLASS}","WALLY",StringComparison.Ordinal).Replace("{B_LAST_ITEM}","POKé BALL",StringComparison.Ordinal)
            .Replace("{PAUSE 127}","",StringComparison.Ordinal).Replace("{WAIT_SE}","",StringComparison.Ordinal)
            .Replace("{PLAY_BGM MUS_CAUGHT}","",StringComparison.Ordinal);
        if(value.Contains('{') || value.Contains('\\'))throw new InvalidDataException("Unresolved tutorial text control.");
        return value;
    }
}

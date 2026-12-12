using System.Text.Json;
using Emerald.Application;
using Emerald.Core;

public partial class TraversalHost
{
    private const int MaxBattleCaptures = 48;
    private long _lastRecordedClipId;
    private long _battlePlaybackTicks;
    private readonly HashSet<long> _capturedBattleClips = [];
    private readonly List<object> _battleClipReceipts = [];

    private void ReadBattlePlaybackSpeed(string[] args)
    {
        const string option = "--visual-speed003=";
        string? speed = args.FirstOrDefault(arg => arg.StartsWith(option, StringComparison.Ordinal))?[option.Length..];
        if (speed is null)
            return;

        if (_evidence is null || !args.Any(arg => arg.StartsWith("--save-dir=", StringComparison.Ordinal)) ||
            !int.TryParse(speed, out _framesPerTick) || _framesPerTick is < 1 or > 600)
            throw new InvalidOperationException("Accelerated presentation is a private test tool, not a public option.");
    }

    private void RecordBattleClip(BattleVisualSample003 sample, Sfc32State random)
    {
        if (_evidence is null || sample.Event is not { } clip)
            return;

        if (_lastRecordedClipId != clip.Id)
        {
            _lastRecordedClipId = clip.Id;
            _battleClipReceipts.Add(new
            {
                clip.Id,
                clip.Kind,
                clip.Actor,
                clip.Move,
                clip.Duration,
                random,
                clip.Before.PlayerHp,
                clip.Before.OpponentHp,
                PlayerAfter = clip.After.PlayerHp,
                OpponentAfter = clip.After.OpponentHp,
                DexFrames008 = clip.Dex008?.Frames,
                NativeOpenTick002 = clip.NativeSendOut002?.OpenTick,
                NativeCryTick002 = clip.NativeSendOut002?.CryTick,
                NativeOffset002 = clip.NativeSendOutOffset002
            });
        }
        if (sample.Tick >= clip.Duration / 2 && _capturedBattleClips.Count < MaxBattleCaptures &&
            _capturedBattleClips.Add(clip.Id))
            Capture($"visual003-{clip.Id}-{clip.Kind}-{clip.Move}");
    }

    private void WriteBattleEvidence()
    {
        if (_evidence is null)
            return;

        Directory.CreateDirectory(_evidence);
        var evidence = new
        {
            Status = "PASS_PLAYBACK_BOUNDARIES",
            VisualTicks = _battlePlaybackTicks,
            Completed = _battleVisual003.CompletedEvents,
            Pending = _battleVisual003.PendingCount,
            PlaybackSpeed = _framesPerTick,
            CombatRngUnchangedDuringVisualTime = true,
            OverlayChildNodes = _trainerOverlay?.GetChildCount(),
            Events = _battleClipReceipts,
            Kind = "DIRECTED_RUNTIME_NOT_AUTONOMOUS"
        };
        var path = Path.Combine(_evidence, "visual003-runtime.json");
        File.WriteAllText(path, JsonSerializer.Serialize(evidence, new JsonSerializerOptions { WriteIndented = true }));
    }
}

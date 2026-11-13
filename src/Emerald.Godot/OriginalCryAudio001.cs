using Emerald.Application;
using Emerald.Core;
using Godot;
using System.Security.Cryptography;
using System.Text.Json;

/// <summary>One presentation-owned cry voice. Original source PCM only;
/// no music substitute, sequencer, domain callbacks or blocking waits.</summary>
public partial class OriginalCryAudio001 : Node
{
    private readonly SourceCryBoundary001 _boundary = new();
    private readonly Dictionary<string, AudioStreamWav> _resources = new(StringComparer.Ordinal);
    private readonly List<object> _receipts = [];
    private AudioStreamPlayer? _voice;
    private AudioEffectPanner? _panner;
    private AudioEffectRecord? _recorder;
    private string? _bus;
    private byte[] _pokedexPcm002 = [];
    private int _pokedexRate002;
    private bool _duckBattleMusic002;
    internal bool DucksBattleMusic002 => _duckBattleMusic002 && _voice?.Playing == true;
    internal int PokedexSampleCursor002 { get; private set; }
    internal int PokedexSampleMixRate002 => (int)AudioServer.GetMixRate();
    public IReadOnlyList<object> Receipts001 => _receipts.ToArray();

    public override void _Ready()
    {
        _bus = "CampaignCries001_" + GetInstanceId();
        AudioServer.AddBus();
        int index = AudioServer.BusCount - 1;
        AudioServer.SetBusName(index, _bus); AudioServer.SetBusSend(index, "Master");
        _panner = new AudioEffectPanner(); AudioServer.AddBusEffect(index, _panner);
        _voice = new AudioStreamPlayer { Name = "OriginalCryVoice001", Bus = _bus, MaxPolyphony = 1 };
        AddChild(_voice);
    }

    public void ObserveStarter(CampaignBattleSnapshot? view, GameOptions? options = null)
    { Play(_boundary.ObserveStarter(view), options ?? new()); }

    public void ObserveSendOut(BattleVisualSample003? sample, GameOptions? options = null)
    { Play(_boundary.ObserveSendOut(sample), options ?? new()); }

    public void ObserveFaint002(BattleVisualSample003? sample, GameOptions? options = null)
    { Play(_boundary.ObserveFaint(sample), options ?? new()); }

    public void ObserveKnockout002(BattleVisualSample003? sample, GameOptions? options = null)
    {
        foreach (var attempt in _boundary.ObserveKnockout002(sample)) Play(attempt, options ?? new());
    }

    public void ObserveRegistration008(BattleVisualSample003 sample, GameOptions? options=null)
    { Play(_boundary.ObserveRegistration008(sample), options??new()); }

    internal bool PokedexCryPlaying002 => _voice?.Playing == true;

    internal void StopPokedex002() => _voice?.Stop();

    internal void PlayPokedex002(SpeciesId species, int national, long sequence, int sampleRate, bool cryPage, GameOptions options)
    {
        string resource = $"res://PokedexOriginal002/cries/{national}.wav";
        var cue = new SourceCryCue001("pokedex", "POKEDEX_CRY", sequence, species, resource, 0,
            125, "CRY_MODE_NORMAL_NO_DUCKING");
        Play(new("pokedex", cue.Boundary, sequence, species, "REQUESTED", cue), options, sampleRate);
        if (!cryPage || !_resources.TryGetValue(resource, out var stream) || stream.Format != AudioStreamWav.FormatEnum.Format8Bits)
            return;
        _pokedexPcm002 = stream.Data;
        _pokedexRate002 = sampleRate;
    }

    internal byte[] PokedexVisualSamples002()
    {
        var samples = new byte[16];
        PokedexSampleCursor002 = (int)((_voice?.GetPlaybackPosition() ?? 0) * _pokedexRate002);
        if (_voice?.Playing != true) return samples;
        for (int i = 0; i < samples.Length; i++)
        {
            int offset = PokedexSampleCursor002 + i * 2 * _pokedexRate002 / PokedexSampleMixRate002;
            if ((uint)offset < (uint)_pokedexPcm002.Length)
                samples[i] = unchecked((byte)((sbyte)_pokedexPcm002[offset] * 2));
        }
        return samples;
    }

    internal void ClearPokedexWaveform002() => _pokedexPcm002 = [];

    internal void PlaySurf002(string owner, SpeciesId species, int national, int sampleRate, GameOptions options)
    {
        var cue = new SourceCryCue001(owner, "FIELD_MOVE_SURF", 1, species,
            $"res://PokedexOriginal002/cries/{national}.wav", 0, 125, "CRY_MODE_NORMAL_NO_DUCKING");
        Play(new(owner, cue.Boundary, 1, species, "REQUESTED", cue), options, sampleRate);
    }

    private void Play(SourceCryAttempt001? attempt, GameOptions options, int sampleRate = 10512)
    {
        if (attempt is null) return;
        if (attempt.Cue is not { } cue)
        { _receipts.Add(new { attempt.Owner, attempt.Boundary, attempt.Sequence, attempt.Species, attempt.Status }); return; }
        if (_voice is null || _panner is null) throw new InvalidOperationException("Cry adapter must enter the scene before observation.");
        if (!_resources.TryGetValue(cue.Resource, out var stream))
        {
            stream = GD.Load<AudioStreamWav>(cue.Resource);
            if (stream is null)
            { _receipts.Add(new { cue.Owner, cue.Boundary, cue.Sequence, cue.Species, Status = "RESOURCE_LOAD_FAILED", cue.Resource }); return; }
            if (stream.MixRate != (cue.VolumeRendered ? 44100 : sampleRate) || stream.Stereo != cue.VolumeRendered ||
                cue.VolumeRendered && stream.Format != AudioStreamWav.FormatEnum.Format16Bits ||
                stream.LoopMode != AudioStreamWav.LoopModeEnum.Disabled)
                throw new InvalidDataException("Original cry resource import changed sample rate, channels or looping.");
            _resources.Add(cue.Resource, stream);
        }
        _voice.Stop(); _voice.Stream = stream; _voice.PitchScale = 1;
        _voice.VolumeDb = cue.VolumeRendered ? 0 : Mathf.LinearToDb(cue.SourceVolume / 127f);
        _panner.Pan = options.MonoSound ? 0 : cue.SourcePan / 64f;
        _duckBattleMusic002 = cue.DucksBattleMusic;
        _voice.Play();
        _receipts.Add(new
        {
            cue.Owner, cue.Boundary, cue.Sequence, cue.Species, cue.Mode, cue.Resource,
            Status = _voice.Playing ? "PLAYBACK_STARTED" : "PLAYBACK_START_FAILED",
            SampleRate = stream.MixRate, stream.Stereo, stream.Format, Seconds = stream.GetLength(),
            Volume = cue.SourceVolume, cue.VolumeRendered, Pan = _panner.Pan, options.MonoSound,
            DataSha256 = Convert.ToHexString(SHA256.HashData(stream.Data)), PhysicsFrame = Engine.GetPhysicsFrames(),
            EvidenceBoundary = "Original PCM and playback state. Host mixing and audible acceptance require separate evidence."
        });
    }

    // Explicit private-test hooks. Capture the actual Godot mixed cry bus after
    // panning; do not need to route sound to the owner's hardware speakers.
    public void BeginCapture001()
    {
        if (_bus is null || _recorder is not null) throw new InvalidOperationException("Capture requires a fresh live adapter.");
        int index = AudioServer.GetBusIndex(_bus);
        _recorder = new AudioEffectRecord { Format = AudioStreamWav.FormatEnum.Format16Bits };
        AudioServer.AddBusEffect(index, _recorder); _recorder.SetRecordingActive(true);
    }

    public object FinishCapture001(string wavPath, string receiptPath)
    {
        if (_recorder is null || !_recorder.IsRecordingActive()) throw new InvalidOperationException("No cry capture is active.");
        wavPath = Path.GetFullPath(wavPath); receiptPath = Path.GetFullPath(receiptPath);
        if (System.IO.File.Exists(wavPath) || System.IO.File.Exists(receiptPath)) throw new IOException("Preserve existing audio evidence.");
        _recorder.SetRecordingActive(false);
        var wave = _recorder.GetRecording(); byte[] pcm = wave.Data;
        long sum = 0; int peak = 0, nonzero = 0;
        for (int i = 0; i + 1 < pcm.Length; i += 2)
        {
            short sample = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i, 2));
            int absolute = Math.Abs((int)sample); peak = Math.Max(peak, absolute); if (sample != 0) nonzero++;
            sum += (long)sample * sample;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(wavPath)!); Directory.CreateDirectory(Path.GetDirectoryName(receiptPath)!);
        if (wave.SaveToWav(wavPath) != Error.Ok) throw new IOException("Godot mixed audio capture could not be saved.");
        var report = new
        {
            Status = nonzero > 0 ? "AUDIO_OUTPUT_CAPTURED" : "FAIL_SILENT_OUTPUT", Kind = "PRIVATE_DIRECTED_DIGITAL_BUS_CAPTURE",
            SampleRate = wave.MixRate, wave.Stereo, Bytes = pcm.Length, Peak = peak, NonzeroSamples = nonzero,
            Rms = pcm.Length == 0 ? 0 : Math.Sqrt((double)sum / (pcm.Length / 2)),
            WavSha256 = Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(wavPath))),
            AudibleVerified = false, NativeMPlayParity = false, DomainOrRngOwned = false, Events = Receipts001
        };
        using var file = new FileStream(receiptPath, FileMode.CreateNew, System.IO.FileAccess.Write);
        JsonSerializer.Serialize(file, report, new JsonSerializerOptions { WriteIndented = true }); file.Flush(true);
        return report;
    }

    public override void _ExitTree()
    {
        _voice?.Stop();
        if (_recorder?.IsRecordingActive() == true) _recorder.SetRecordingActive(false);
        if (_bus is not null)
        { int index = AudioServer.GetBusIndex(_bus); if (index >= 0) AudioServer.RemoveBus(index); }
    }
}

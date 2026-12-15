using System.Text.Json;
using Emerald.Application;
using Emerald.Content;
using Emerald.World;
using Godot;

public partial class OriginalCampaignSound005 : Node
{
    internal bool SourceCuesReady002 {get;private set;}
    private readonly Dictionary<string, (AudioStreamWav Stream, AudioStreamPlayer Player)> _cues =
        new(StringComparer.Ordinal);
    private Dictionary<string, CampaignMusicTrack> _tracks = null!;
    private readonly Dictionary<string, InstalledCampaignMusic> _installedTracks = new(StringComparer.Ordinal);
    private readonly Dictionary<string,AudioStreamWav> _preparedMusic102 = new(StringComparer.Ordinal);
    private TraversalSession? _session;
    private string? _map;
    private string? _fieldMusic;
    private string? _activeMusic;
    private SourceSoundService? _soundOwner;
    private SourceFanfareService067? _fanfareOwner;
    private int _seenRequests;
    private long _seenFanfare;
    private AudioStreamPlayer _se1 = null!;
    private AudioStreamPlayer _se2 = null!;
    private AudioStreamPlayer _fanfare = null!;
    private AudioStreamPlayer _music = null!;
    private string? _cueBus;
    private AudioEffectRecord? _cueRecorder;
    private AudioStreamWav? _ownedMusic005;
    private bool _closing005;
    private bool _captureMusicStopped006;
    private bool _captureMusicReady006;
    private bool _levelFanfare013;
    private bool _pokedexOpen002;
    internal bool PokedexOpen002
    {
        get => _pokedexOpen002;
        set
        {
            if (_pokedexOpen002 == value) return;
            _pokedexOpen002 = value;
            if (_music is not null) ApplyMusicGain008();
        }
    }
    internal bool PokedexCryPage002 { get; set; }
    internal bool PokedexBgmPaused002 => _music.StreamPaused;
    public bool CuesBusy005=>_se1.Playing||_se2.Playing||_se3Opening008.Playing||_moveCry008.Playing||_fanfare.Playing;
    internal bool CaptureMusicPlaying006 => _activeMusic == "MUS_CAUGHT" && _music.Playing && !_music.StreamPaused;

    internal bool IsLoopingMusicPlaying005(string id) => _activeMusic == id && _music.Playing && !_music.StreamPaused &&
        _tracks.TryGetValue(id, out var track) && track.Looping &&
        _music.Stream is AudioStreamWav { LoopMode: AudioStreamWav.LoopModeEnum.Forward } wave &&
        wave.MixRate == track.SampleRate && wave.LoopBegin == track.LoopBeginFrame && wave.LoopEnd == track.LoopEndFrame;

    public override void _Ready()
    {
        _se1 = AddPlayer("SourceSE1");
        _se2 = AddPlayer("SourceSE2");
        _fanfare = AddPlayer("SourceFanfare");
        _fanfare.Finished += FinishLevelFanfare013;
        _music = AddPlayer("SourceBGM");
        _outgoingMusic008 = AddPlayer("SourceBGMOutgoing");
        _cueBus = "OriginalCampaignCues005_" + GetInstanceId();
        AudioServer.AddBus();
        int busIndex = AudioServer.BusCount - 1;
        AudioServer.SetBusName(busIndex, _cueBus);
        AudioServer.SetBusSend(busIndex, "Master");
        _se1.Bus = _cueBus;
        _se2.Bus = _cueBus;
        _fanfare.Bus = _cueBus;
        _tracks = CampaignMusicCatalog.ReadBundled(path => Godot.FileAccess.GetFileAsString("res://" + path))
            .ToDictionary(track => track.Id, StringComparer.Ordinal);
        ReadInstalledMusic();
        AddCue("SE_BALL", _se1);
        AddCue("SE_BALL_BOUNCE_1", _se1);
        AddCue("SE_DOOR", _se1);
        AddCue("SE_SLIDING_DOOR", _se1, "DoorAudio102");
        AddCue("SE_PC_ON", _se1);
        AddCue("SE_PC_LOGIN", _se1);
        AddCue("SE_PC_OFF", _se1);
        AddCue("SE_SELECT", _se2);
        AddCue("SE_FAILURE", _se1);
        AddCue("SE_SHOP", _se1);
        AddCue("SE_REPEL", _se1, "FieldItemsOriginal002");
        AddCue("SE_FLEE", _se1, "EscapeOriginal101");
        AddCue("SE_SHINY", _se1, "ShinyOriginal002");
        AddCue("SE_FAINT", _se1, "BattleCriesOriginal002");
        AddCue("SE_BALL_TRAY_ENTER", _se1, "TrainerIntroOriginal002");
        AddCue("SE_BALL_TRAY_BALL", _se1, "TrainerIntroOriginal002");
        AddCue("SE_BALL_TRAY_EXIT", _se2, "TrainerIntroOriginal002");
        foreach (string cue in new[] { "SE_USE_ITEM", "SE_M_STAT_INCREASE", "SE_M_STAT_DECREASE" })
            AddCue(cue, _se1, "StatChangeOriginal002");
        AddCue("SE_WIN_OPEN", _se1);
        AddCue("SE_SAVE", _se1, "BetaFeedback013");
        AddCue("SE_BOO", _se1, "BetaFeedback013");
        foreach (string cue in new[] { "SE_DEX_PAGE", "SE_DEX_SCROLL", "SE_DEX_SEARCH", "SE_SUCCESS" })
            AddCue(cue, _se1, "PokedexOriginal002");
        AddCue("MUS_HEAL", _fanfare);
        AddCue("MUS_OBTAIN_BERRY", _fanfare, "BerryOriginal002");
        AddCue("MUS_OBTAIN_ITEM", _fanfare, "AudioMusicOriginal005");
        AddCue("MUS_LEVEL_UP", _fanfare, "AudioMusicOriginal005");
        foreach (string cue in new[] { "SE_BALL_THROW", "SE_FALL", "SE_BALL_OPEN", "SE_BALL_BOUNCE_2",
            "SE_BALL_BOUNCE_3", "SE_BALL_BOUNCE_4", "SE_RG_BALL_CLICK" })
            AddCue(cue, _se1, "CaptureOriginal006");
        AddCue("MUS_RG_CAUGHT_INTRO", _se2, "CaptureOriginal006");
        AddCue("SE_BALL_TRADE", _se2, "CaptureOriginal006");
        ReadOpeningCues008();
        ReadEvolutionCues105();
        SourceCuesReady002=true;
    }

    private AudioStreamPlayer AddPlayer(string name)
    {
        var player = new AudioStreamPlayer { Name = name, MaxPolyphony = 1 };
        AddChild(player);
        return player;
    }

    private void ReadInstalledMusic()
    {
        string installation = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://")
            : Path.GetDirectoryName(OS.GetExecutablePath())!;
        try
        {
            foreach (var asset in CampaignMusicCatalog.ReadInstalled(installation))
                if (_tracks.TryAdd(asset.Track.Id, asset.Track)) _installedTracks.Add(asset.Track.Id, asset);
        }
        catch (Exception failure) when (failure is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Installed campaign music catalog is unavailable: {failure.Message}");
        }
    }

    private static AudioStreamWav ReadPcm(string id, string directory) =>
        ReadPcm($"res://{directory}/{id.ToLowerInvariant()}.wav");

    private static AudioStreamWav ReadPcm(string resource)
    {
        var stream = GD.Load<AudioStreamWav>(resource)
            ?? throw new InvalidDataException($"Original audio resource missing: {resource}.");
        if (stream.MixRate != 44100 || !stream.Stereo ||
            stream.Format != AudioStreamWav.FormatEnum.Format16Bits ||
            stream.LoopMode != AudioStreamWav.LoopModeEnum.Disabled)
            throw new InvalidDataException($"Original audio resource import changed: {resource}.");
        return stream;
    }

    private void AddCue(string id, AudioStreamPlayer player, string directory = "AudioEffectsOriginal005") =>
        _cues.Add(id, (ReadPcm(id, directory), player));

    public void Observe(TraversalSession session, string? battleMusic)
    {
        if(_closing005)return;
        string map = session.Snapshot.Map;
        bool changedMap = ReferenceEquals(session, _session) && map != _map;
        if (!ReferenceEquals(session, _session) || map != _map)
        {
            _session = session;
            _map = map;
            // Source FLAG_DONT_TRANSITION_MUSIC keeps the current field tune
            // across the scripted escort, while explicit script music still
            // wins below. It does not suppress Battle or a new save session.
            if(!changedMap || !session.WorldSnapshot.Flags.Contains("FLAG_DONT_TRANSITION_MUSIC"))
                _fieldMusic = session.SourceMapMusic;
        }

        var sounds = session.Events?.Sounds;
        var fanfare = session.Events?.Fanfare;
        if (!ReferenceEquals(sounds, _soundOwner))
        {
            if (_soundOwner is not null) _soundOwner.ReadPlayback = null;
            _soundOwner = sounds;
            if (sounds is not null) sounds.ReadPlayback = ReadSourcePlayback008;
            _seenRequests = 0;
            _se1.Stop();
            _se2.Stop();
            _se3Opening008.Stop();
            _moveCry008.Stop();
            _fieldCry008 = null;
            _fieldCryBusy008 = false;
        }
        if (sounds is not null)
        {
            var requests = sounds.Requests;
            for (; _seenRequests < requests.Count; _seenRequests++)
            {
                var request = requests[_seenRequests];
                if (request.Kind == "SE") Play(request.Identity);
                else if (request.Kind == "CRY" && request == sounds.CryRequest)
                {
                    _fieldCry008 = request;
                    _fieldCryBusy008 = true;
                    Play(request.Identity);
                    ApplyMusicGain008();
                }
                else if (request.Kind is "BGM_START" or "BGM_FADE_TO_DEFAULT")
                    _fieldMusic = request.Identity;
            }
            if (_fieldCry008 is not null && _fieldCry008 != sounds.CryRequest)
            {
                _moveCry008.Stop();
                ReleaseFieldCry008();
                _fieldCry008 = null;
            }
        }

        if (!ReferenceEquals(fanfare, _fanfareOwner))
        {
            _fanfareOwner = fanfare;
            _seenFanfare = 0;
            _fanfare.Stop();
        }
        if (battleMusic is null) _captureMusicStopped006 = _captureMusicReady006 = false;
        if (_captureMusicStopped006 && !_se2.Playing) _captureMusicReady006 = true;
        if (session.CurrentEvolution is { } evolution)
        {
            ObserveEvolution105(evolution);
            return;
        }
        bool leavingEvolution = _evolution105 is not null;
        _evolution105 = null;
        SetMusic(_captureMusicReady006 ? "MUS_CAUGHT" : battleMusic ?? _fieldMusic,
            immediate: _captureMusicReady006 || leavingEvolution, mapTransition: changedMap && battleMusic is null);
        var snapshot = fanfare?.Snapshot;
        _outgoingMusic008.StreamPaused = _music.StreamPaused =
            PokedexCryPage002 || snapshot?.TaskActive == true || _levelFanfare013 || _captureMusicStopped006 && !_captureMusicReady006;
        if (snapshot is null) return;
        if (snapshot.Sequence != _seenFanfare)
        {
            _seenFanfare = snapshot.Sequence;
            if (snapshot.TaskActive) Play(snapshot.Identity);
        }
        if (snapshot.LogicalStatus == "CANCELLED") _fanfare.Stop();
    }

    public void PlayCaptureCue006(string cue)
    {
        if (cue == "MUS_RG_CAUGHT_INTRO")
        {
            _captureMusicStopped006 = true;
            _captureMusicReady006 = false;
            _music.StreamPaused = true;
            RetireOutgoingMusic008();
            _se1.Stop();
            _se2.Stop();
        }
        Play(cue);
    }

    private void SetMusic(string? id, bool immediate, bool mapTransition = false)
    {
        if (id == _activeMusic) return;
        string? previous = _activeMusic;
        _activeMusic = id;
        float priorGain = IncomingMusicGain012;
        float priorOutgoingGain = _outgoingVolume008 * (1 - MusicFadeWeight008);
        _musicFadeSeconds008 = mapTransition && id is not (null or "MUS_NONE" or "MUS_DUMMY")
            ? MapMusicFadeSeconds012 : MusicFadeSeconds008;
        if (!immediate && mapTransition && id == _outgoingMusicId012 && _outgoingTrack008 is not null)
        {
            // Crossing the same border again reverses the mix from its current gains.
            (_music, _outgoingMusic008) = (_outgoingMusic008, _music);
            (_ownedMusic005, _outgoingTrack008) = (_outgoingTrack008, _ownedMusic005);
            _outgoingMusicId012 = previous;
            _incomingStartGain012 = priorOutgoingGain;
            _outgoingVolume008 = priorGain;
            _musicFadeElapsed008 = 0;
            ApplyMusicGain008();
            GD.Print($"ORIGINAL_CAMPAIGN_MUSIC_FADE {id} seconds={_musicFadeSeconds008:F2} resumed=True");
            return;
        }
        RetireOutgoingMusic008();
        _incomingStartGain012 = 0;
        if (!immediate && _music.Playing && !_music.StreamPaused)
        {
            (_music, _outgoingMusic008) = (_outgoingMusic008, _music);
            _outgoingTrack008 = _ownedMusic005;
            _outgoingMusicId012 = previous;
            _outgoingVolume008 = priorGain;
        }
        else
        {
            _music.Stop();
            _music.Stream = null;
        }
        _ownedMusic005 = null;
        _musicFadeElapsed008 = _outgoingTrack008 is null ? _musicFadeSeconds008 : 0;
        ApplyMusicGain008();
        if (id is null or "MUS_NONE" or "MUS_DUMMY") return;
        if (!_tracks.TryGetValue(id, out var track))
        {
            GD.Print($"ORIGINAL_CAMPAIGN_MUSIC_UNRESOLVED {id}");
            return;
        }

        // Godot retains decoded PCM for the active track. Loop bounds are
        // derived from consecutive rendered source GOTO boundaries.
        var stream = PrepareMusic102(id,track);
        _ownedMusic005 = stream;
        _music.Stream = stream;
        _music.Play();
        if (_outgoingTrack008 is not null)
            GD.Print($"ORIGINAL_CAMPAIGN_MUSIC_FADE {id} seconds={_musicFadeSeconds008:F2}");
        GD.Print($"ORIGINAL_CAMPAIGN_MUSIC {id} playing={_music.Playing} loop={track.LoopBeginFrame}..{track.LoopEndFrame}");
    }

    internal void PrepareMapMusic102(WorldMapCatalogue maps, bool requireAuthoredMusic)
    {
        foreach(var map in maps.Maps)
        {
            if (map.AuthoredPackageId is not null || map.AdaptedByPackage is not null)
            {
                if (map.AuthoredMusic is { } authored && authored != "MUS_DUMMY")
                {
                    if (_tracks.TryGetValue(authored, out var nativeTrack))
                        PrepareMusic102(authored, nativeTrack);
                    else if (requireAuthoredMusic)
                        throw new InvalidDataException($"Campaign music '{authored}' is unavailable for this Forge package.");
                }
                continue;
            }
            using var header=JsonDocument.Parse(map.OriginalHeaderJson);
            string id=header.RootElement.GetProperty("music").GetString()!;
            if(_tracks.TryGetValue(id,out var track))PrepareMusic102(id,track);
        }
    }

    private AudioStreamWav PrepareMusic102(string id, CampaignMusicTrack track)
    {
        if(_preparedMusic102.TryGetValue(id,out var prepared))return prepared;
        var stream = _installedTracks.TryGetValue(id, out var local)
            ? new AudioStreamWav
            {
                Data = local.ReadPcm().ToArray(), MixRate = track.SampleRate, Stereo = true,
                Format = AudioStreamWav.FormatEnum.Format16Bits
            }
            : (AudioStreamWav)ReadPcm("res://" + CampaignMusicCatalog.BundledWave(track)).Duplicate();
        if (stream.MixRate != track.SampleRate || stream.GetLength() <= 0 ||
            Math.Abs(stream.GetLength() * stream.MixRate - track.Frames) > 0.5)
        {
            stream.Dispose();
            throw new InvalidDataException($"Original music sample count differs: {id}.");
        }
        if (track.Looping)
        {
            stream.LoopBegin = track.LoopBeginFrame;
            stream.LoopEnd = track.LoopEndFrame;
            stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        }
        _preparedMusic102.Add(id,stream);
        return stream;
    }

    public void BeginCueCapture005()
    {
        if (_cueBus is null || _cueRecorder is not null)
            throw new InvalidOperationException("Cue capture requires a fresh source audio bus.");
        _cueRecorder = new() { Format = AudioStreamWav.FormatEnum.Format16Bits };
        AudioServer.AddBusEffect(AudioServer.GetBusIndex(_cueBus), _cueRecorder);
        _cueRecorder.SetRecordingActive(true);
    }

    public void FinishCueCapture005(string evidenceDirectory,string fileName="nurse005-cue-bus.json")
    {
        if(Path.GetFileName(fileName)!=fileName||!fileName.EndsWith(".json",StringComparison.Ordinal))throw new ArgumentException("Use a direct JSON receipt name.",nameof(fileName));
        if (_cueRecorder?.IsRecordingActive() != true)
            throw new InvalidOperationException("No source audio recording is active.");
        _cueRecorder.SetRecordingActive(false);
        using var wave = _cueRecorder.GetRecording();
        byte[] pcm = wave.Data;
        int nonzero = 0;
        for (int i = 0; i + 1 < pcm.Length; i += 2)
            if (pcm[i] != 0 || pcm[i + 1] != 0) nonzero++;
        if (nonzero == 0) throw new InvalidOperationException("Source cue bus produced no digital output.");
        string path = Path.Combine(evidenceDirectory, fileName);
        using var output = new FileStream(path, FileMode.CreateNew, System.IO.FileAccess.Write);
        JsonSerializer.Serialize(output, new
        {
            Status = "AUDIO_OUTPUT_CAPTURED",
            Scope = "Digital Godot cue bus, excludes BGM and send-out cries",
            wave.MixRate,
            wave.Stereo,
            Bytes = pcm.Length,
            NonzeroSamples = nonzero,
            PcmSha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pcm))
        });
        AudioServer.RemoveBusEffect(AudioServer.GetBusIndex(_cueBus!), 0);
        _cueRecorder.Dispose();
        _cueRecorder = null;
    }

    public override void _ExitTree()
    {
        PrepareProcessShutdown005();
    }
    /// <summary>Release owned playback before shutting down an isolated runtime.
    /// The live game also uses this idempotent path when its scene exits.</summary>
    public void PrepareProcessShutdown005()
    {
        if(_closing005)return;
        _closing005=true;
        if (_soundOwner is not null) _soundOwner.ReadPlayback = null;
        RetireOutgoingMusic008();
        if (_cueRecorder?.IsRecordingActive() == true) _cueRecorder.SetRecordingActive(false);
        foreach(var player in new[]{_se1,_se2,_se3Opening008,_moveCry008,_fanfare,_music})
        {
            if(player is null)continue;
            player.Stop();
            player.Stream = null;
        }
        _ownedMusic005 = null;
        foreach(var stream in _preparedMusic102.Values)stream.Dispose();
        _preparedMusic102.Clear();
        foreach(var stream in _cues.Values.Select(cue=>cue.Stream).Distinct())stream.Dispose();
        _cues.Clear();
        RetirePannedBattleBus002();
        RetireSummaryChannels002();
        if (_cueBus is not null)
        {
            int index = AudioServer.GetBusIndex(_cueBus);
            if (index >= 0)
            {
                while(AudioServer.GetBusEffectCount(index)>0)AudioServer.RemoveBusEffect(index,0);
                AudioServer.RemoveBus(index);
            }
        }
        _cueRecorder?.Dispose();
        _cueRecorder = null;
    }

    private void Play(string identity, string? bus = null)
    {
        if (!_cues.TryGetValue(identity, out var cue)) return;
        string route = bus ?? _cueBus!;
        if (cue.Player.Bus != route)
        {
            cue.Player.Stop();
            cue.Player.Bus = route;
        }
        cue.Player.Stream = cue.Stream;
        cue.Player.Play();
        GD.Print($"ORIGINAL_CAMPAIGN_CUE {identity} playing={cue.Player.Playing}");
    }

    internal void PlayUiCue013(string identity) => Play(identity);
    internal void PlayEscapeCue101() => Play("SE_FLEE");
    internal bool LevelFanfarePlaying013 => _levelFanfare013 && _fanfare.Playing;

    private void FinishLevelFanfare013()
    {
        if(!_levelFanfare013) return;
        _levelFanfare013=false;
        _music.StreamPaused=_outgoingMusic008.StreamPaused=
            _fanfareOwner?.Snapshot?.TaskActive==true || _captureMusicStopped006 && !_captureMusicReady006;
    }
}

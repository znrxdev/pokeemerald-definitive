using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class OriginalCampaignSound
{
    private const double MusicFadeSeconds = 0.18;
    private const double MapMusicFadeSeconds = 0.95;
    private double _musicFadeSeconds = MusicFadeSeconds;
    private AudioStreamPlayer _outgoingMusic = null!;
    private AudioStreamWav? _outgoingTrack;
    private string? _outgoingMusicId;
    private float _incomingStartGain;
    private float _outgoingVolume;
    private double _musicFadeElapsed;
    private sealed record OpeningCue(string Id, string Channel, int Frames, int LoopBegin, int LoopEnd);
    private sealed record TimedMoveCue(int Tick, string Id);
    private sealed record OpeningAudio(int Schema, OpeningCue[] Cues, Dictionary<string,TimedMoveCue[]> Moves);
    private sealed record MoveCryAsset(int Frames);
    private sealed record MoveCryAudio(int Schema, Dictionary<string,MoveCryAsset> Assets);
    private sealed record ScriptCryAudio(int Frames, int ReleaseFrame);
    private Dictionary<string,TimedMoveCue[]> _moveCues = null!;
    private AudioStreamPlayer _se3Opening = null!;
    private AudioStreamPlayer _moveCry = null!;
    private SourceSoundRequest? _fieldCry;
    private bool _fieldCryBusy;
    internal OriginalCryAudio? BattleCries { get; set; }
    private float _vigorothReleaseSeconds;
    private float MusicFadeProgress => (float)Math.Clamp(_musicFadeElapsed / _musicFadeSeconds, 0, 1);
    private float MusicFadeWeight
    {
        get
        {
            float progress = MusicFadeProgress;
            return _musicFadeSeconds == MapMusicFadeSeconds
                ? progress * progress * (3 - 2 * progress) : progress;
        }
    }
    private float IncomingMusicGain => _outgoingTrack is null ? 1
        : _incomingStartGain + (1 - _incomingStartGain) * MusicFadeWeight;
    internal float MusicGain => _music.VolumeLinear;
#if DEBUG
    internal object ReviewMusic=>new {Incoming=_activeMusic,Outgoing=_outgoingMusicId,
        IncomingPlaying=_music.Playing,OutgoingPlaying=_outgoingMusic.Playing,
        IncomingGain=_music.VolumeLinear,OutgoingGain=_outgoingMusic.VolumeLinear,
        FadeSeconds=_musicFadeSeconds,Progress=MusicFadeProgress,Prepared=_preparedMusic.Count};
#endif

    public override void _Process(double delta)
    {
        if (_fieldCry is not null)
        {
            if (!_moveCry.Playing || _fieldCry.Identity == "CRY_VIGOROTH" && _moveCry.GetPlaybackPosition() >= _vigorothReleaseSeconds)
                ReleaseFieldCry();
            if (!_moveCry.Playing) _fieldCry = null;
        }
        if (_music.StreamPaused) return;
        _musicFadeElapsed += delta;
        ApplyMusicGain();
        if (_outgoingTrack is not null && MusicFadeProgress >= 1) RetireOutgoingMusic();
    }

    private void ApplyMusicGain()
    {
        float duck = (_fieldCry is null ? _moveCry.Playing : _fieldCryBusy) ? 85f / 256 : 1;
        if (BattleCries?.DucksBattleMusic == true) duck = 85f / 256;
        if (PokedexOpen) duck *= 0.5f;
        float fade = _outgoingTrack is null ? 1 : MusicFadeWeight;
        _music.VolumeLinear = IncomingMusicGain * duck;
        if (_outgoingTrack is not null)
            _outgoingMusic.VolumeLinear = _outgoingVolume * (1 - fade) * duck;
    }

    private SourceSoundPlayback ReadSourcePlayback()
    {
        var sounds = _soundOwner!;
        var requests = sounds.Requests;
        bool pendingEffect = false;
        for (int i = _seenRequests; i < requests.Count; i++)
        {
            var request = requests[i];
            if (request.Kind == "SE" && _cues.TryGetValue(request.Identity, out var cue) &&
                (cue.Player == _se1 || cue.Player == _se2))
            {
                pendingEffect = true;
                break;
            }
        }
        return new(_se1.Playing || _se2.Playing || pendingEffect,
            _fieldCryBusy || sounds.CryRequest?.Sequence > _seenRequests);
    }

    private void ReleaseFieldCry()
    {
        if (!_fieldCryBusy) return;
        _fieldCryBusy = false;
        ApplyMusicGain();
        GD.Print($"ORIGINAL_FIELD_CRY_RELEASE {_fieldCry!.Sequence} playing={_moveCry.Playing} music={_music.VolumeLinear:F6}");
    }

    private void RetireOutgoingMusic()
    {
        if (_outgoingMusic is null) return;
        _outgoingMusic.Stop();
        _outgoingMusic.Stream = null;
        _outgoingMusic.StreamPaused = false;
        _outgoingTrack = null;
        _outgoingMusicId = null;
    }

    private void PlayFieldCry(string identity)
    {
        if (!_cues.ContainsKey(identity))
        {
            int number = SourceSoundService.NormalCryNumber(identity)
                ?? throw new InvalidDataException($"Missing field cry {identity}.");
            var stream = GD.Load<AudioStreamWav>($"res://PokedexOriginal002/cries/{number}.wav");
            if (stream is null || stream.MixRate != 10512 || stream.Stereo ||
                stream.LoopMode != AudioStreamWav.LoopModeEnum.Disabled || stream.Data.Length == 0)
                throw new InvalidDataException($"Invalid integrated normal cry {identity}.");
            // This bus owns and disposes its streams independently of the Pokédex.
            _cues.Add(identity, ((AudioStreamWav)stream.Duplicate(), _moveCry));
        }
        Play(identity);
    }

    private void ReadOpeningCues()
    {
        const string folder = "AudioOpening008";
        var manifest = JsonSerializer.Deserialize<OpeningAudio>(
            Godot.FileAccess.GetFileAsString($"res://{folder}/manifest.json"));
        if (manifest?.Schema != 1) throw new InvalidDataException("Missing opening sound projection.");
        _se3Opening = AddPlayer("SourceSE3");
        _se3Opening.Bus = _cueBus!;
        _moveCry = AddPlayer("SourceMoveCry");
        _moveCry.Bus = _cueBus!;
        var fieldCry = JsonSerializer.Deserialize<ScriptCryAudio>(
            Godot.FileAccess.GetFileAsString($"res://{folder}/cry_vigoroth.json"));
        var fieldPcm = ReadPcm("CRY_VIGOROTH", folder);
        if (fieldCry is null || fieldPcm.Data.Length != fieldCry.Frames * 4 ||
            fieldCry.ReleaseFrame <= 0 || fieldCry.ReleaseFrame >= fieldCry.Frames)
            throw new InvalidDataException("Invalid scripted Vigoroth cry projection.");
        _vigorothReleaseSeconds = (float)fieldCry.ReleaseFrame / fieldPcm.MixRate;
        _cues.Add("CRY_VIGOROTH", (fieldPcm, _moveCry));
        foreach (var cue in manifest.Cues)
        {
            var player = cue.Channel switch { "SE1" => _se1, "SE2" => _se2, "SE3" => _se3Opening,
                _ => throw new InvalidDataException("Unknown source sound channel.") };
            var pcm = ReadPcm(cue.Id, folder, cue.Frames);
            if (cue.LoopEnd != 0)
            {
                if (!(0 < cue.LoopBegin && cue.LoopBegin < cue.LoopEnd && cue.LoopEnd == cue.Frames))
                    throw new InvalidDataException("Unexpected source cue loop.");
                pcm.LoopBegin = cue.LoopBegin;
                pcm.LoopEnd = cue.LoopEnd;
                pcm.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            }
            _cues.Add(cue.Id, (pcm, player));
        }
        _moveCues = manifest.Moves;
        if (_moveCues.Values.SelectMany(cues => cues).Any(cue => !_cues.ContainsKey(cue.Id) || cue.Tick < 0))
            throw new InvalidDataException("Unresolved opening move sound cue.");
        const string cryFolder = "AudioMoveCries008";
        var cries = JsonSerializer.Deserialize<MoveCryAudio>(
            Godot.FileAccess.GetFileAsString($"res://{cryFolder}/manifest.json"));
        if (cries?.Schema != 1) throw new InvalidDataException("Missing move cry projection.");
        foreach (var (id, asset) in cries.Assets)
        {
            var pcm = ReadPcm(id, cryFolder, asset.Frames);
            _cues.Add(id, (pcm, _moveCry));
        }
        ReadBattleFeedback();
        foreach(var cue in new[]{"SE_NOT_EFFECTIVE","SE_SUPER_EFFECTIVE"})
            AddCue(cue,_se1,"TackleFeedbackOriginal104");
        foreach(var id in new[]{"SE_M_TELEPORT","SE_M_SWAGGER","SE_M_MEGA_KICK2"})
            AddCue(id,_se1,"BounceOriginal002");
        AddCue(SourceSurfAttack.Sound, _se1, "SurfOriginal002");
        _moveCues.Add("Surf", [new(SourceSurfAttack.SoundTick, SourceSurfAttack.Sound)]);
    }

    private AudioStreamPlayer _experienceVoice=null!;
    private long _experienceEvent;
    private void ReadBattleFeedback()
    {
        var manifest=JsonSerializer.Deserialize<OpeningAudio>(Godot.FileAccess.GetFileAsString("res://AudioBattleFeedback008/manifest.json"));
        if(manifest?.Schema!=1)throw new InvalidDataException("Missing battle feedback audio.");
        _experienceVoice=AddPlayer("SourceExperience");_experienceVoice.Bus=_cueBus!;
        foreach(var cue in manifest.Cues)
        {
            var pcm = ReadPcm(cue.Id, "AudioBattleFeedback008", cue.Frames);
            _cues.Add(cue.Id,(pcm,cue.Id=="SE_EXP"?_experienceVoice:_se3Opening));
        }
    }
    public void ObserveExperience(BattleVisualSample sample)
    {
        if(sample.Event?.Kind!=BattleVisualKind.Experience)
        {
            if(_experienceEvent!=0){_experienceVoice.Stop();_experienceEvent=0;}
            if(sample is {Tick:0,Event.Kind:BattleVisualKind.LevelFanfare})
            {
                _levelFanfare=true;
                _music.StreamPaused=_outgoingMusic.StreamPaused=true;
                Play("MUS_LEVEL_UP");
            }
            return;
        }
        if(_experienceEvent==sample.Event.Id)return;
        _experienceEvent=sample.Event.Id;Play("SE_EXP");
    }

    internal Action<object>? SendOutCueObserved {get;set;}
    public void ObserveBattleMove(BattleVisualSample sample, int ticks, bool mono = false)
    {
        ObserveAbilityAudio(sample, ticks, mono);
        if(sample.Event is {NativeSendOut:{ } native} release)
            for(int tick=sample.Tick;tick<sample.Tick+ticks;tick++)
                if(native.At(tick+release.NativeSendOutOffset).Ball.Sound is { } cue)
                {
                    Play(cue);
                    SendOutCueObserved?.Invoke(new {Tick=tick+release.NativeSendOutOffset,Identity=cue,
                        Playing=_cues[cue].Player.Playing});
                }
        if (sample.Event?.WallySendOut is { } sendOut)
        {
            for (int tick = sample.Tick; tick < Math.Min(sample.Tick + ticks,sendOut.Duration); tick++)
                if (sendOut.At(tick).Sound is { } cue) Play(cue);
        }
        if(sample.Event is {ShinyStartTick:{} shinyStart} shiny)
        {
            int soundTick=shinyStart+SourceShinyPresentation.FirstSpawn();
            if(sample.Tick<=soundTick&&sample.Tick+ticks>soundTick)PlayShiny(shiny,soundTick,mono);
        }
        if (sample.Event is { Kind: BattleVisualKind.Faint, WallyFaint: false } faint &&
            sample.Tick <= SourceCryBoundary.FaintSoundTick &&
            sample.Tick + ticks > SourceCryBoundary.FaintSoundTick)
            PlayPannedBattleCue(faint.Sound.Cue, faint.Actor, mono);
        if (sample.Event?.WallyRecall == true && sample.Tick == SourceWallyPresentation.RecallSoundTick)
            Play(SourceWallyPresentation.RecallSound);
        if (sample.Event is { Kind: BattleVisualKind.ItemUse } && sample.Tick == 0)
            Play("SE_USE_ITEM");
        if (sample.Event?.StatChange is { } stat && sample.Tick <= SourceStatItemPresentation.SoundTick &&
            sample.Tick + ticks > SourceStatItemPresentation.SoundTick)
            Play(stat.Sound);
        if(sample.Event?.Kind==BattleVisualKind.Impact && sample.Tick==0)Play("SE_EFFECTIVE");
        if(sample.Event is {Kind:BattleVisualKind.HitFeedback} feedback&&sample.Tick==0)
            PlayPannedBattleCue(feedback.Sound.Cue,feedback.Actor,mono);
        if(sample.Event is {NativeTackle:true} tackle)
        {
            if(sample.Tick<=SourceTacklePresentation.SoundTick&&sample.Tick+ticks>SourceTacklePresentation.SoundTick)
                PlayPannedBattleCue(SourceTacklePresentation.Sound,tackle.Actor^1,mono);
            return;
        }
        if (sample.Event is { NativeGust: true } gust)
        {
            int stop = sample.Tick + ticks;
            int pan = gust.Actor == 0 ? 63 : -63;
            if (sample.Tick <= SourceGustPresentation.TornadoStart && stop > SourceGustPresentation.TornadoStart)
                PlayPannedBattleCue(SourceGustPresentation.WindSound, gust.Actor ^ 1, mono, pan);
            if (sample.Tick <= SourceGustPresentation.ImpactStart && stop > SourceGustPresentation.ImpactStart)
                PlayPannedBattleCue(SourceGustPresentation.ImpactSound, gust.Actor ^ 1, mono, pan);
            if (stop >= gust.Duration && _se2.Stream == _cues[SourceGustPresentation.ImpactSound].Stream)
                _se2.Stop();
            return;
        }
        if (sample.Event is { Kind: BattleVisualKind.BideCharge or BattleVisualKind.BideRelease } bide)
        {
            int endBide = Math.Min(sample.Tick + ticks, bide.Duration);
            foreach (int cue in BidePresentation.ChargeCues)
                if (sample.Tick <= cue && cue < endBide)
                    PlayPannedBattleCue(BidePresentation.ChargeSound, bide.Actor, mono);
            if (bide.Kind == BattleVisualKind.BideRelease)
                foreach (var impact in BidePresentation.Impacts)
                    if (sample.Tick <= impact.Tick && impact.Tick < endBide)
                        PlayPannedBattleCue(BidePresentation.ImpactSound, bide.Actor ^ 1, mono);
            return;
        }
        if(sample.Event is {Kind:BattleVisualKind.BounceCharge or BattleVisualKind.BounceStrike} bounce)
        {
            bool charging=bounce.Kind==BattleVisualKind.BounceCharge;
            foreach(var cue in SourceBouncePresentation.SoundCues(charging))
                if(cue.Tick>=sample.Tick&&cue.Tick<Math.Min(sample.Tick+ticks,bounce.Duration))Play(cue.Id);
            return;
        }
        if (sample.Event is not { Kind: BattleVisualKind.Move, Move: {} move } clip) return;
        int end = Math.Min(sample.Tick + ticks, clip.Duration);
        if (clip.AnimatesPursuit && sample.Tick <= PursuitPresentation.ImpactTick && PursuitPresentation.ImpactTick < end)
            PlayPannedBattleCue(PursuitPresentation.ImpactSound, clip.Actor ^ 1, mono);
        if (_moveCues.TryGetValue(move.ToString(), out var cues))
            foreach (var cue in cues)
                if (cue.Tick >= sample.Tick && cue.Tick < end) Play(cue.Id);
        if (move is Emerald.Battle.MoveId.Growl or Emerald.Battle.MoveId.Howl)
        {
            int start = move == Emerald.Battle.MoveId.Growl ? 0 : 27;
            var species = clip.Actor == 0 ? clip.Before.Player : clip.Before.Opponent;
            if (species is not null && start >= sample.Tick && start < end)
                Play($"{move}_{species}".ToUpperInvariant());
        }
    }

    internal bool WaitingForBattleEffectCue(BattleVisualSample sample)
        => sample.Event is { StatChange: not null } or { WallyRecall: true } &&
           sample.Tick == sample.Event.Duration - 1 && _cues.TryGetValue(sample.Event.Sound.Cue, out var cue) &&
           cue.Player.Stream == cue.Stream && cue.Player.Playing;
}

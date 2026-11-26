using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class OriginalCampaignSound005
{
    private const double MusicFadeSeconds008 = 0.18;
    private const double MapMusicFadeSeconds012 = 0.95;
    private double _musicFadeSeconds008 = MusicFadeSeconds008;
    private AudioStreamPlayer _outgoingMusic008 = null!;
    private AudioStreamWav? _outgoingTrack008;
    private string? _outgoingMusicId012;
    private float _incomingStartGain012;
    private float _outgoingVolume008;
    private double _musicFadeElapsed008;
    private sealed record OpeningCue008(string Id, string Channel, int Frames, int LoopBegin, int LoopEnd);
    private sealed record TimedMoveCue008(int Tick, string Id);
    private sealed record OpeningAudio008(int Schema, OpeningCue008[] Cues, Dictionary<string,TimedMoveCue008[]> Moves);
    private sealed record MoveCryAsset008(int Frames);
    private sealed record MoveCryAudio008(int Schema, Dictionary<string,MoveCryAsset008> Assets);
    private sealed record ScriptCryAudio008(int Frames, int ReleaseFrame);
    private Dictionary<string,TimedMoveCue008[]> _moveCues008 = null!;
    private AudioStreamPlayer _se3Opening008 = null!;
    private AudioStreamPlayer _moveCry008 = null!;
    private SourceSoundRequest? _fieldCry008;
    private bool _fieldCryBusy008;
    internal OriginalCryAudio001? BattleCries002 { get; set; }
    private float _fieldCryReleaseSeconds008;
    private float MusicFadeProgress008 => (float)Math.Clamp(_musicFadeElapsed008 / _musicFadeSeconds008, 0, 1);
    private float MusicFadeWeight008
    {
        get
        {
            float progress = MusicFadeProgress008;
            return _musicFadeSeconds008 == MapMusicFadeSeconds012
                ? progress * progress * (3 - 2 * progress) : progress;
        }
    }
    private float IncomingMusicGain012 => _outgoingTrack008 is null ? 1
        : _incomingStartGain012 + (1 - _incomingStartGain012) * MusicFadeWeight008;
    internal float MusicGain008 => _music.VolumeLinear;
#if DEBUG
    internal object ReviewMusic102=>new {Incoming=_activeMusic,Outgoing=_outgoingMusicId012,
        IncomingPlaying=_music.Playing,OutgoingPlaying=_outgoingMusic008.Playing,
        IncomingGain=_music.VolumeLinear,OutgoingGain=_outgoingMusic008.VolumeLinear,
        FadeSeconds=_musicFadeSeconds008,Progress=MusicFadeProgress008,Prepared=_preparedMusic102.Count};
#endif

    public override void _Process(double delta)
    {
        if (_fieldCry008 is not null)
        {
            if (!_moveCry008.Playing || _moveCry008.GetPlaybackPosition() >= _fieldCryReleaseSeconds008)
                ReleaseFieldCry008();
            if (!_moveCry008.Playing) _fieldCry008 = null;
        }
        if (_music.StreamPaused) return;
        _musicFadeElapsed008 += delta;
        ApplyMusicGain008();
        if (_outgoingTrack008 is not null && MusicFadeProgress008 >= 1) RetireOutgoingMusic008();
    }

    private void ApplyMusicGain008()
    {
        float duck = (_fieldCry008 is null ? _moveCry008.Playing : _fieldCryBusy008) ? 85f / 256 : 1;
        if (BattleCries002?.DucksBattleMusic002 == true) duck = 85f / 256;
        if (PokedexOpen002) duck *= 0.5f;
        float fade = _outgoingTrack008 is null ? 1 : MusicFadeWeight008;
        _music.VolumeLinear = IncomingMusicGain012 * duck;
        if (_outgoingTrack008 is not null)
            _outgoingMusic008.VolumeLinear = _outgoingVolume008 * (1 - fade) * duck;
    }

    private SourceSoundPlayback ReadSourcePlayback008()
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
            _fieldCryBusy008 || sounds.CryRequest?.Sequence > _seenRequests);
    }

    private void ReleaseFieldCry008()
    {
        if (!_fieldCryBusy008) return;
        _fieldCryBusy008 = false;
        ApplyMusicGain008();
        GD.Print($"ORIGINAL_FIELD_CRY_RELEASE {_fieldCry008!.Sequence} playing={_moveCry008.Playing} music={_music.VolumeLinear:F6}");
    }

    private void RetireOutgoingMusic008()
    {
        if (_outgoingMusic008 is null) return;
        _outgoingMusic008.Stop();
        _outgoingMusic008.Stream = null;
        _outgoingMusic008.StreamPaused = false;
        _outgoingTrack008 = null;
        _outgoingMusicId012 = null;
    }

    private void ReadOpeningCues008()
    {
        const string folder = "AudioOpening008";
        var manifest = JsonSerializer.Deserialize<OpeningAudio008>(
            Godot.FileAccess.GetFileAsString($"res://{folder}/manifest.json"));
        if (manifest?.Schema != 1) throw new InvalidDataException("Missing opening sound projection.");
        _se3Opening008 = AddPlayer("SourceSE3");
        _se3Opening008.Bus = _cueBus!;
        _moveCry008 = AddPlayer("SourceMoveCry");
        _moveCry008.Bus = _cueBus!;
        var fieldCry = JsonSerializer.Deserialize<ScriptCryAudio008>(
            Godot.FileAccess.GetFileAsString($"res://{folder}/cry_vigoroth.json"));
        var fieldPcm = ReadPcm("CRY_VIGOROTH", folder);
        if (fieldCry is null || fieldPcm.Data.Length != fieldCry.Frames * 4 ||
            fieldCry.ReleaseFrame <= 0 || fieldCry.ReleaseFrame >= fieldCry.Frames)
            throw new InvalidDataException("Invalid scripted Vigoroth cry projection.");
        _fieldCryReleaseSeconds008 = (float)fieldCry.ReleaseFrame / fieldPcm.MixRate;
        _cues.Add("CRY_VIGOROTH", (fieldPcm, _moveCry008));
        foreach (var cue in manifest.Cues)
        {
            var player = cue.Channel switch { "SE1" => _se1, "SE2" => _se2, "SE3" => _se3Opening008,
                _ => throw new InvalidDataException("Unknown source sound channel.") };
            var pcm = ReadPcm(cue.Id, folder);
            if (pcm.Data.Length != cue.Frames * 4) throw new InvalidDataException("Unexpected source cue length.");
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
        _moveCues008 = manifest.Moves;
        if (_moveCues008.Values.SelectMany(cues => cues).Any(cue => !_cues.ContainsKey(cue.Id) || cue.Tick < 0))
            throw new InvalidDataException("Unresolved opening move sound cue.");
        const string cryFolder = "AudioMoveCries008";
        var cries = JsonSerializer.Deserialize<MoveCryAudio008>(
            Godot.FileAccess.GetFileAsString($"res://{cryFolder}/manifest.json"));
        if (cries?.Schema != 1) throw new InvalidDataException("Missing move cry projection.");
        foreach (var (id, asset) in cries.Assets)
        {
            var pcm = ReadPcm(id, cryFolder);
            if (pcm.Data.Length != asset.Frames * 4) throw new InvalidDataException("Unexpected move cry length.");
            _cues.Add(id, (pcm, _moveCry008));
        }
        ReadBattleFeedback008();
        foreach(var cue in new[]{"SE_NOT_EFFECTIVE","SE_SUPER_EFFECTIVE"})
            AddCue(cue,_se1,"TackleFeedbackOriginal104");
        foreach(var id in new[]{"SE_M_TELEPORT","SE_M_SWAGGER","SE_M_MEGA_KICK2"})
            AddCue(id,_se1,"BounceOriginal002");
        AddCue(SourceSurfAttack002.Sound, _se1, "SurfOriginal002");
        _moveCues008.Add("Surf", [new(SourceSurfAttack002.SoundTick, SourceSurfAttack002.Sound)]);
    }

    private AudioStreamPlayer _experienceVoice008=null!;
    private long _experienceEvent008;
    private void ReadBattleFeedback008()
    {
        var manifest=JsonSerializer.Deserialize<OpeningAudio008>(Godot.FileAccess.GetFileAsString("res://AudioBattleFeedback008/manifest.json"));
        if(manifest?.Schema!=1)throw new InvalidDataException("Missing battle feedback audio.");
        _experienceVoice008=AddPlayer("SourceExperience");_experienceVoice008.Bus=_cueBus!;
        foreach(var cue in manifest.Cues)
        {
            var pcm=ReadPcm(cue.Id,"AudioBattleFeedback008");
            if(pcm.Data.Length!=cue.Frames*4)throw new InvalidDataException("Invalid battle feedback PCM.");
            _cues.Add(cue.Id,(pcm,cue.Id=="SE_EXP"?_experienceVoice008:_se3Opening008));
        }
    }
    public void ObserveExperience008(BattleVisualSample003 sample)
    {
        if(sample.Event?.Kind!=BattleVisualKind003.Experience)
        {
            if(_experienceEvent008!=0){_experienceVoice008.Stop();_experienceEvent008=0;}
            if(sample is {Tick:0,Event.Kind:BattleVisualKind003.LevelFanfare})
            {
                _levelFanfare013=true;
                _music.StreamPaused=_outgoingMusic008.StreamPaused=true;
                Play("MUS_LEVEL_UP");
            }
            return;
        }
        if(_experienceEvent008==sample.Event.Id)return;
        _experienceEvent008=sample.Event.Id;Play("SE_EXP");
    }

    internal Action<object>? SendOutCueObserved002 {get;set;}
    public void ObserveBattleMove008(BattleVisualSample003 sample, int ticks, bool mono = false)
    {
        ObserveAbilityAudio106(sample, ticks, mono);
        if(sample.Event is {NativeSendOut002:{ } native} release)
            for(int tick=sample.Tick;tick<sample.Tick+ticks;tick++)
                if(native.At(tick+release.NativeSendOutOffset002).Ball.Sound is { } cue)
                {
                    Play(cue);
                    SendOutCueObserved002?.Invoke(new {Tick=tick+release.NativeSendOutOffset002,Identity=cue,
                        Playing=_cues[cue].Player.Playing});
                }
        if (sample.Event?.WallySendOut002 is { } sendOut)
        {
            for (int tick = sample.Tick; tick < Math.Min(sample.Tick + ticks,sendOut.Duration); tick++)
                if (sendOut.At(tick).Sound is { } cue) Play(cue);
        }
        if(sample.Event is {ShinyStartTick002:{} shinyStart} shiny)
        {
            int soundTick=shinyStart+SourceShinyPresentation002.FirstSpawn();
            if(sample.Tick<=soundTick&&sample.Tick+ticks>soundTick)PlayShiny002(shiny,soundTick,mono);
        }
        if (sample.Event is { Kind: BattleVisualKind003.Faint, WallyFaint002: false } faint &&
            sample.Tick <= SourceCryBoundary001.FaintSoundTick &&
            sample.Tick + ticks > SourceCryBoundary001.FaintSoundTick)
            PlayPannedBattleCue002(faint.Sound.Cue, faint.Actor, mono);
        if (sample.Event?.WallyRecall002 == true && sample.Tick == SourceWallyPresentation002.RecallSoundTick)
            Play(SourceWallyPresentation002.RecallSound);
        if (sample.Event is { Kind: BattleVisualKind003.ItemUse002 } && sample.Tick == 0)
            Play("SE_USE_ITEM");
        if (sample.Event?.StatChange002 is { } stat && sample.Tick <= SourceStatItemPresentation002.SoundTick &&
            sample.Tick + ticks > SourceStatItemPresentation002.SoundTick)
            Play(stat.Sound);
        if(sample.Event?.Kind==BattleVisualKind003.Impact && sample.Tick==0)Play("SE_EFFECTIVE");
        if(sample.Event is {Kind:BattleVisualKind003.HitFeedback104} feedback&&sample.Tick==0)
            PlayPannedBattleCue002(feedback.Sound.Cue,feedback.Actor,mono);
        if(sample.Event is {NativeTackle104:true} tackle)
        {
            if(sample.Tick<=SourceTacklePresentation104.SoundTick&&sample.Tick+ticks>SourceTacklePresentation104.SoundTick)
                PlayPannedBattleCue002(SourceTacklePresentation104.Sound,tackle.Actor^1,mono);
            return;
        }
        if (sample.Event is { NativeGust110: true } gust)
        {
            int stop = sample.Tick + ticks;
            int pan = gust.Actor == 0 ? 63 : -63;
            if (sample.Tick <= SourceGustPresentation110.TornadoStart && stop > SourceGustPresentation110.TornadoStart)
                PlayPannedBattleCue002(SourceGustPresentation110.WindSound, gust.Actor ^ 1, mono, pan);
            if (sample.Tick <= SourceGustPresentation110.ImpactStart && stop > SourceGustPresentation110.ImpactStart)
                PlayPannedBattleCue002(SourceGustPresentation110.ImpactSound, gust.Actor ^ 1, mono, pan);
            if (stop >= gust.Duration && _se2.Stream == _cues[SourceGustPresentation110.ImpactSound].Stream)
                _se2.Stop();
            return;
        }
        if (sample.Event is { Kind: BattleVisualKind003.BideCharge or BattleVisualKind003.BideRelease } bide)
        {
            int endBide = Math.Min(sample.Tick + ticks, bide.Duration);
            foreach (int cue in BidePresentation.ChargeCues)
                if (sample.Tick <= cue && cue < endBide)
                    PlayPannedBattleCue002(BidePresentation.ChargeSound, bide.Actor, mono);
            if (bide.Kind == BattleVisualKind003.BideRelease)
                foreach (var impact in BidePresentation.Impacts)
                    if (sample.Tick <= impact.Tick && impact.Tick < endBide)
                        PlayPannedBattleCue002(BidePresentation.ImpactSound, bide.Actor ^ 1, mono);
            return;
        }
        if(sample.Event is {Kind:BattleVisualKind003.BounceCharge002 or BattleVisualKind003.BounceStrike002} bounce)
        {
            bool charging=bounce.Kind==BattleVisualKind003.BounceCharge002;
            foreach(var cue in SourceBouncePresentation002.SoundCues(charging))
                if(cue.Tick>=sample.Tick&&cue.Tick<Math.Min(sample.Tick+ticks,bounce.Duration))Play(cue.Id);
            return;
        }
        if (sample.Event is not { Kind: BattleVisualKind003.Move, Move: {} move } clip) return;
        int end = Math.Min(sample.Tick + ticks, clip.Duration);
        if (clip.AnimatesPursuit && sample.Tick <= PursuitPresentation.ImpactTick && PursuitPresentation.ImpactTick < end)
            PlayPannedBattleCue002(PursuitPresentation.ImpactSound, clip.Actor ^ 1, mono);
        if (_moveCues008.TryGetValue(move.ToString(), out var cues))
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

    internal bool WaitingForBattleEffectCue002(BattleVisualSample003 sample)
        => sample.Event is { StatChange002: not null } or { WallyRecall002: true } &&
           sample.Tick == sample.Event.Duration - 1 && _cues.TryGetValue(sample.Event.Sound.Cue, out var cue) &&
           cue.Player.Stream == cue.Stream && cue.Player.Playing;
}

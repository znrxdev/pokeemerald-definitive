using Godot;
using System.Text.Json;

public partial class OpeningSequence
{
    private const string Audio = "res://OpeningAudio012/";
    private readonly Dictionary<string, AudioStreamWav> _tracks = [];
    private AudioStreamPlayer _music = null!;
    private AudioStreamPlayer _effect = null!;
    private string? _currentMusic;
    private sealed record AudioTrack(string Id, int Frames, int LoopBegin, int LoopEnd);
    private sealed record AudioManifest(int Schema, AudioTrack[] Tracks);

    public string? CurrentMusic => _currentMusic;
    public bool MusicPlaying => _music.Playing;
    internal bool EffectPlaying => _effect.Playing;

    private void LoadAudio()
    {
        _music = new()
        {
            Name = "OpeningMusic",
            Bus = GameAudioVolume.MusicBus
        };
        _effect = new()
        {
            Name = "OpeningCue",
            Bus = GameAudioVolume.EffectsBus
        };
        AddChild(_music);
        AddChild(_effect);
        var manifest = JsonSerializer.Deserialize<AudioManifest>(Godot.FileAccess.GetFileAsString(Audio + "manifest.json"));
        if (manifest?.Schema != 1)
            throw new InvalidDataException("Original opening audio manifest missing.");
        foreach (var track in manifest.Tracks)
        {
            var stream = (AudioStreamWav)GD.Load<AudioStreamWav>(Audio + track.Id + ".wav").Duplicate();
            if (!stream.Stereo || stream.MixRate != 44100 ||
                stream.Format != AudioStreamWav.FormatEnum.Format16Bits || stream.Data.Length != 4 * track.Frames)
                throw new InvalidDataException("Original opening PCM mismatch: " + track.Id);
            if (track.LoopEnd > 0)
            {
                stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                stream.LoopBegin = track.LoopBegin;
                stream.LoopEnd = track.LoopEnd;
            }
            _tracks.Add(track.Id, stream);
        }
        _tracks.Add("se_ball_open", GD.Load<AudioStreamWav>("res://CaptureOriginal006/se_ball_open.wav"));
        if (!Classic)
            _tracks.Add("cry_rayquaza", GD.Load<AudioStreamWav>("res://PokedexOriginal002/cries/384.wav"));
    }

    public void PlayMusic(string? id)
    {
        if (id == _currentMusic)
            return;
        _music.Stop();
        _currentMusic = id;
        _music.VolumeLinear = 1;
        if (id is null)
            return;
        _music.Stream = _tracks[id];
        _music.Play();
    }

    public void PlayEffect(string id, float gain = 1)
    {
        // Un único canal. La partitura deja terminar cada grito antes del siguiente ataque.
        _effect.Stop();
        _effect.VolumeLinear = gain;
        _effect.Stream = _tracks[id];
        _effect.Play();
    }

    public void FadeMusic(float gain) => _music.VolumeLinear = Mathf.Clamp(gain, 0, 1);
    public void StopEffects() => _effect.Stop();
}

using Emerald.Application;
using Godot;
using System.Text.Json;

public partial class OriginalCampaignSound005
{
    private EvolutionScene105? _evolution105;
    private long _evolutionCue105;

    private void ReadEvolutionCues105()
    {
        using var data = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://EvolutionOriginal105/manifest.json"));
        foreach (var item in data.RootElement.GetProperty("Tracks").EnumerateArray())
        {
            var id = item.GetProperty("Id").GetString()!;
            if (id == "MUS_EVOLUTION")
                _tracks.Add(id, new(id, item.GetProperty("Frames").GetInt32(), 44100, true,
                    item.GetProperty("LoopBeginFrame").GetInt32(), item.GetProperty("LoopEndFrame").GetInt32()));
            else AddCue(id, id.StartsWith("MUS_", StringComparison.Ordinal) ? _se2 : _se1, "EvolutionOriginal105");
        }
    }

    internal EvolutionAudioFeedback105 ObserveEvolution105(EvolutionScene105 scene)
    {
        if (!ReferenceEquals(scene, _evolution105))
        {
            _evolution105 = scene;
            _evolutionCue105 = 0;
        }
        foreach (var cue in scene.Cues.Where(cue => cue.Sequence > _evolutionCue105))
        {
            switch (cue.Kind)
            {
                case "STOP":
                    _levelFanfare013 = false;
                    foreach (var voice in new[] { _se1, _se2, _se3Opening008, _fanfare, _moveCry008, _experienceVoice008 })
                        voice.Stop();
                    SetMusic(null, immediate: true);
                    break;
                case "SE": Play(cue.Identity); break;
                case "BGM": SetMusic(cue.Identity, immediate: true); break;
                case "CRY":
                    _moveCry008.Stop();
                    if (!ResourceLoader.Exists(cue.Identity)) break;
                    _moveCry008.Stream = GD.Load<AudioStreamWav>(cue.Identity);
                    if (_moveCry008.Stream is null) break;
                    _moveCry008.VolumeDb = 0;
                    _moveCry008.Play();
                    GD.Print($"EVOLUTION105_CRY {cue.Species} playing={_moveCry008.Playing}");
                    break;
                case "RESTORE":
                    _moveCry008.Stop();
                    // An ending scene cannot choose the next scene's mix.
                    // During learning, the field song is valid unless recovery is pending.
                    if (!scene.Complete &&
                        _session?.WildBattle?.Outcome != EncounterOutcome.Lost &&
                        _session?.Events?.TrainerBattles?.Phase != TrainerCampaignPhase098.Lost)
                        SetMusic(_fieldMusic, immediate: true);
                    break;
                default: throw new InvalidDataException("Unreviewed evolution audio operation.");
            }
            _evolutionCue105 = cue.Sequence;
            GD.Print($"EVOLUTION105_CUE {cue.Sequence} {cue.Kind} {cue.Identity}");
        }
        return new(_evolutionCue105, _se1.Playing || _se2.Playing || _se3Opening008.Playing ||
            _fanfare.Playing || _experienceVoice008.Playing, _moveCry008.Playing);
    }
}

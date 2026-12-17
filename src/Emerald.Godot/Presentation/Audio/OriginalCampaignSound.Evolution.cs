using Emerald.Application;
using Godot;
using System.Text.Json;

public partial class OriginalCampaignSound
{
    private EvolutionScene? _evolution;
    private long _evolutionCue;

    private void ReadEvolutionCues()
    {
        using var data = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://EvolutionOriginal105/manifest.json"));
        foreach (var item in data.RootElement.GetProperty("Tracks").EnumerateArray())
        {
            var id = item.GetProperty("Id").GetString()!;
            if (id != "MUS_EVOLUTION")
                AddCue(id, id.StartsWith("MUS_", StringComparison.Ordinal) ? _se2 : _se1, "EvolutionOriginal105");
        }
    }

    internal EvolutionAudioFeedback ObserveEvolution(EvolutionScene scene)
    {
        if (!ReferenceEquals(scene, _evolution))
        {
            _evolution = scene;
            _evolutionCue = 0;
        }
        foreach (var cue in scene.Cues.Where(cue => cue.Sequence > _evolutionCue))
        {
            switch (cue.Kind)
            {
                case "STOP":
                    _levelFanfare = false;
                    foreach (var voice in new[] { _se1, _se2, _se3Opening, _fanfare, _moveCry, _experienceVoice })
                        voice.Stop();
                    SetMusic(null, immediate: true);
                    break;
                case "SE": Play(cue.Identity); break;
                case "BGM": SetMusic(cue.Identity, immediate: true); break;
                case "CRY":
                    _moveCry.Stop();
                    if (!ResourceLoader.Exists(cue.Identity)) break;
                    _moveCry.Stream = GD.Load<AudioStreamWav>(cue.Identity);
                    if (_moveCry.Stream is null) break;
                    _moveCry.VolumeDb = 0;
                    _moveCry.Play();
                    GD.Print($"EVOLUTION105_CRY {cue.Species} playing={_moveCry.Playing}");
                    break;
                case "RESTORE":
                    _moveCry.Stop();
                    // An ending scene cannot choose the next scene's mix.
                    // During learning, the field song is valid unless recovery is pending.
                    if (!scene.Complete &&
                        _session?.WildBattle?.Outcome != EncounterOutcome.Lost &&
                        _session?.Events?.TrainerBattles?.Phase != TrainerCampaignPhase.Lost)
                        SetMusic(_fieldMusic, immediate: true);
                    break;
                default: throw new InvalidDataException("Unreviewed evolution audio operation.");
            }
            _evolutionCue = cue.Sequence;
            GD.Print($"EVOLUTION105_CUE {cue.Sequence} {cue.Kind} {cue.Identity}");
        }
        return new(_evolutionCue, _se1.Playing || _se2.Playing || _se3Opening.Playing ||
            _fanfare.Playing || _experienceVoice.Playing, _moveCry.Playing);
    }
}

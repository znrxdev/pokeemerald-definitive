using Godot;

public partial class BootHost
{
    // Solo --startup-validation=opening-film. El mezclador interno registra exclusivamente
    // el bus de salida de este proceso de prueba. Nunca se abre el micrófono.
    private const int CaptureInterval = 2;
    private int _filmTick;
    private int _titleFrames;
    private AudioEffectRecord? _recording;
    private bool _savingFrame;
    private OpeningScene? _lastScene;

    private void RecordOpening(OpeningSequence opening)
    {
        if (_recording is null)
        {
            if (AudioServer.GetDriverName() != "Dummy")
                throw new InvalidOperationException("Film capture requires the isolated Dummy audio driver.");
            Directory.CreateDirectory(_evidence!);
            _recording = new AudioEffectRecord();
            AudioServer.AddBusEffect(0, _recording);
            _recording.SetRecordingActive(true);
        }
        if (_lastScene != opening.Scene)
        {
            _lastScene = opening.Scene;
            GD.Print($"FILM {_filmTick} {opening.Scene} {opening.CurrentMusic} {Time.GetTicksMsec()}");
        }
        if (_filmTick % CaptureInterval == 0 && !_savingFrame)
            SaveOpeningFrame(opening, _filmTick / CaptureInterval);
        _filmTick++;
        if (opening.TitleReady && ++_titleFrames > 230 && !_savingFrame)
        {
            _recording.SetRecordingActive(false);
            using var audio = _recording.GetRecording();
            AudioServer.RemoveBusEffect(0, AudioServer.GetBusEffectCount(0) - 1);
            var result = audio.SaveToWav(Path.Combine(_evidence!, "mix.wav"));
            if (result != Error.Ok)
                throw new IOException(result.ToString());
            FinishStartupProof("FILM", exit: true);
        }
    }

    private async void SaveOpeningFrame(Control opening, int index)
    {
        _savingFrame = true;
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var crop = CaptureFrontendSurface(opening);
            if (crop.SavePng(Path.Combine(_evidence!, $"frame-{index:D4}.png")) != Error.Ok)
                throw new IOException("Recording failed");
        }
        catch (Exception error)
        {
            Fail(error);
        }
        finally
        {
            _savingFrame = false;
        }
    }
}

using System.Text.Json;
using Emerald.Application;
using Godot;
using File = System.IO.File;

public partial class BootHost
{
    private enum StartupStep
    {
        OpenOptions,
        SetTextSpeed,
        SetWindowFrame,
        OpenControls,
        BindConfirm,
        BindStart,
        RejectDuplicateKey,
        BindUp,
        LeaveOptions,
        StartNewGame,
        Introduction
    }

    private const int StartupTickBudget = 6500;
    private const int StartupInputInterval = 6;
    private const int WindowFrameOption = 5;
    private const int TestWindowFrame = 6;
    private readonly HashSet<string> _startupCaptures = [];
    private string? _startupValidation;
    private StartupStep _startupStep;

    private void InitializeStartupValidation(string[] args)
    {
        const string prefix = "--startup-validation=";
        _startupValidation = args.FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
        if (_startupValidation is null)
            return;

        if (_evidence is null || !args.Any(arg => arg.StartsWith("--save-dir=", StringComparison.Ordinal)) ||
            !args.Any(arg => arg.StartsWith("--preferences-dir=", StringComparison.Ordinal)))
            throw new InvalidOperationException("Startup validation requires explicit private saves/config/evidence.");
    }

    private void ProofAction(GameAction001 action) => Send(Enum.Parse<Key>(_bindings.KeyFor(action)));

    private bool CaptureBeforeInput(string name)
    {
        if (_startupCaptures.Contains(name))
            return false;

        CaptureStartup(name);
        return true;
    }

    private Image CaptureFrontendSurface(Control surface)
    {
        // La captura es física. En una ventana redimensionada, las coordenadas
        // lógicas del Control todavía necesitan la transformación del viewport.
        using var screen = GetViewport().GetTexture().GetImage();
        var transform = GetViewport().GetStretchTransform() * surface.GetGlobalTransformWithCanvas();
        var region = new Rect2I((Vector2I)transform.Origin.Round(), (Vector2I)(surface.Size * transform.Scale).Round());
        var crop = screen.GetRegion(region);
        crop.Resize((int)surface.Size.X, (int)surface.Size.Y, Image.Interpolation.Nearest);
        return crop;
    }

    private async void CaptureStartup(string name)
    {
        if (_evidence is null || !_startupCaptures.Add(name))
            return;

        _capturePending = true;
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Directory.CreateDirectory(_evidence);
            Control surface = _opening is { Visible: true } opening ? opening : _canvas;
            using var crop = CaptureFrontendSurface(surface);
            var result = crop.SavePng(Path.Combine(_evidence, "startup-" + name + ".png"));
            if (result != Error.Ok)
                throw new IOException($"Could not save startup capture {name} ({result}).");
        }
        catch (Exception error)
        {
            Fail(error);
        }
        finally
        {
            _capturePending = false;
        }
    }

    private void DriveOpeningPlaytest(OpeningSequence opening, FrontendPhase phase)
    {
        if (_startupValidation == "opening-film")
        {
            RecordOpening(opening);
            return;
        }

        if (TestingOpening)
        {
            DriveOpeningCheck(opening, phase);
            return;
        }
        if (phase == FrontendPhase.Opening)
        {
            if (_startupValidation == "write")
            {
                // Conservamos los nombres de captura que leen los verificadores históricos.
                string? capture = (opening.Scene, opening.SceneTick) switch
                {
                    (OpeningScene.Forest, 296) => "intro-Forest",
                    (OpeningScene.Journey, 436) => "intro-Journey",
                    (OpeningScene.Undertow, 104) => "intro-Reflection",
                    (OpeningScene.Collision, 86) => "intro-Conflict",
                    (OpeningScene.Clouds, 76) => "intro-Storm",
                    (OpeningScene.Kyogre, 78) => "intro-Sea",
                    (OpeningScene.Ride, 250) => "intro-Riders",
                    (OpeningScene.Groudon, 90) => "intro-Legends",
                    (OpeningScene.Rayquaza, 75) => "intro-Rayquaza",
                    _ => null
                };
                if (capture is not null)
                    CaptureStartup(capture);
            }
            else if (opening.CanSkipOpening)
                ProofAction(GameAction001.Start);
            return;
        }

        if (!opening.TitleReady || (_startupValidation is not null && CaptureBeforeInput("title")))
            return;
        ProofAction(GameAction001.Start);
    }

    private void DriveStartupValidation()
    {
        var snapshot = _session.Snapshot;
        if (snapshot.Tick > StartupTickBudget)
            throw new InvalidOperationException($"Startup proof stalled at {snapshot.Phase} during {_startupStep}.");

        // ProcessOpening consume Opening y Title antes de que se llegue a este método.
        if (TestingOpening)
        {
            CheckMenuHandoff(snapshot.Phase);
            return;
        }

        if (_startupValidation == "read")
        {
            if (snapshot.Phase != FrontendPhase.MainMenu)
                return;

            VerifyStartupPreferences();
            if (!CaptureBeforeInput("restored-menu"))
                FinishStartupProof("READ_ONLY_CONFIG_RESTORED", exit: true);
            return;
        }

        if (snapshot.Tick % StartupInputInterval != 0)
            return;

        if (_startupStep == StartupStep.Introduction)
            DriveStartupIntroduction(snapshot);
        else if (_controls)
            DriveStartupBindings();
        else
            DriveStartupOptions(snapshot);
    }

    private void DriveStartupOptions(FrontendSnapshot snapshot)
    {
        switch (_startupStep)
        {
            case StartupStep.OpenOptions:
                if (CaptureBeforeInput("main-menu"))
                    return;
                int optionsRow = _session.CanContinue ? 2 : 1;
                if (snapshot.MenuSelection != optionsRow)
                {
                    ProofAction(GameAction001.Down);
                    return;
                }
                ProofAction(GameAction001.A);
                _startupStep = StartupStep.SetTextSpeed;
                break;

            case StartupStep.SetTextSpeed:
                _session.Options.Validate();
                if (_session.Options.TextSpeed != TextSpeed.Fast)
                    ProofAction(GameAction001.Right);
                else
                    _startupStep = StartupStep.SetWindowFrame;
                break;

            case StartupStep.SetWindowFrame:
                if (_session.OptionSelection != WindowFrameOption)
                    ProofAction(GameAction001.Down);
                else if (_session.Options.WindowFrame != TestWindowFrame)
                    ProofAction(GameAction001.Right);
                else if (!CaptureBeforeInput("options-frame"))
                    _startupStep = StartupStep.OpenControls;
                break;

            case StartupStep.OpenControls:
                if (_session.OptionSelection != FrontendSession.ControlsOptionIndex)
                {
                    ProofAction(GameAction001.Down);
                    return;
                }
                ProofAction(GameAction001.A);
                if (!_controls)
                    throw new InvalidOperationException("The controls editor did not open.");
                _startupStep = StartupStep.BindConfirm;
                break;

            case StartupStep.LeaveOptions:
                ProofAction(GameAction001.B);
                if (_session.Snapshot.Phase != FrontendPhase.MainMenu)
                    throw new InvalidOperationException("Leaving options did not return to the main menu.");
                VerifyStartupPreferences();
                _startupStep = StartupStep.StartNewGame;
                break;

            case StartupStep.StartNewGame:
                int newGameRow = _session.CanContinue ? 1 : 0;
                if (snapshot.MenuSelection != newGameRow)
                {
                    ProofAction(GameAction001.Up);
                    return;
                }
                ProofAction(GameAction001.A);
                _startupStep = StartupStep.Introduction;
                break;
        }
    }

    private void DriveStartupBindings()
    {
        switch (_startupStep)
        {
            case StartupStep.BindConfirm:
                if (_controlSelection != (int)GameAction001.A)
                    ProofAction(GameAction001.Down);
                else if (!CaptureBeforeInput("key-mapping"))
                {
                    RebindStartupKey(Key.K);
                    _startupStep = StartupStep.BindStart;
                }
                break;

            case StartupStep.BindStart:
                if (_bindings.A != "K" || _bindings.Resolve("Z") == GameAction001.A)
                    throw new InvalidOperationException("A remapping did not replace its old key.");
                if (_controlSelection != (int)GameAction001.Start)
                    ProofAction(GameAction001.Down);
                else
                {
                    RebindStartupKey(Key.P);
                    _startupStep = StartupStep.RejectDuplicateKey;
                }
                break;

            case StartupStep.RejectDuplicateKey:
                RebindStartupKey(Key.K);
                if (!_bindingCapture || _bindings.Start != "P")
                    throw new InvalidOperationException("Conflicting key was accepted.");
                Send(Key.Escape);
                CaptureStartup("conflict-rejected");
                _startupStep = StartupStep.BindUp;
                break;

            case StartupStep.BindUp:
                if (_controlSelection != (int)GameAction001.Up)
                    ProofAction(GameAction001.Up);
                else
                {
                    RebindStartupKey(Key.I);
                    ProofAction(GameAction001.B);
                    if (_controls || _session.Snapshot.Phase != FrontendPhase.Options)
                        throw new InvalidOperationException("Leaving key mapping did not return to options.");
                    _startupStep = StartupStep.LeaveOptions;
                }
                break;
        }
    }

    private void RebindStartupKey(Key key)
    {
        ProofAction(GameAction001.A);
        Send(key);
    }

    private void VerifyStartupPreferences()
    {
        if (_bindings.A != "K" || _bindings.Start != "P" || _bindings.Up != "I" ||
            _session.Options.TextSpeed != TextSpeed.Fast || _session.Options.WindowFrame != TestWindowFrame)
            throw new InvalidOperationException("Startup options or bindings differ from the requested values.");
    }

    private void DriveStartupIntroduction(FrontendSnapshot snapshot)
    {
        switch (snapshot.Phase)
        {
            case FrontendPhase.Gender:
                if (CaptureBeforeInput("character-select"))
                    return;
                if (_female && snapshot.Avatar != PlayerAvatar.May)
                {
                    ProofAction(GameAction001.Down);
                    return;
                }
                if (_female && CaptureBeforeInput("character-select-may"))
                    return;
                ProofAction(GameAction001.A);
                break;

            case FrontendPhase.NameEntry:
                if (CaptureBeforeInput("naming"))
                    return;
                if (_naming.Name.Length == 0)
                {
                    foreach (char character in "HOENN")
                        Send((Key)character, character);
                    CaptureStartup("name-filled");
                    return;
                }
                // The naming field accepts a physical Enter even after remapping Start.
                Send(Key.Enter);
                break;

            case FrontendPhase.Dialogue:
            case FrontendPhase.NameConfirmation:
                string capture = snapshot.Phase == FrontendPhase.NameConfirmation ? "name-confirmation" : "birch-text";
                if (!CaptureBeforeInput(capture))
                    ProofAction(GameAction001.A);
                break;
        }
    }

    private void FinishStartupProof(string outcome, bool exit)
    {
        Directory.CreateDirectory(_evidence!);
        string path = Path.Combine(_evidence!, "startup-result.json");
        var report = new
        {
            status = "PASS",
            kind = "DIRECTED_NORMAL_UI_INPUTS_NOT_AUTONOMOUS",
            outcome,
            process = System.Environment.ProcessId,
            _session.Options,
            bindings = _bindings,
            config = _preferencesStore.Path,
            phase = _session.Snapshot,
            trace = _trace,
            inputs = _keys,
            captures = _startupCaptures,
            partyOrRngInjected = false
        };
        File.WriteAllText(path, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print("STARTUP001 PASS " + outcome);
        _startupValidation = null;
        if (exit)
        {
            _finishing = true;
            GetTree().Quit();
        }
    }
}

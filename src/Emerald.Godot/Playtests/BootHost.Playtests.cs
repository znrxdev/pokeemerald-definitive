using System.Text.Json;
using Emerald.Application;
using Godot;
using File = System.IO.File;

public partial class BootHost
{
    private const int ReplayTickBudget = 6000;
    private const string EvidencePrefix = "--evidence-dir=";
    private readonly List<FrontendSnapshot> _trace = [];
    private readonly List<object> _keys = [];
    private string? _evidence;
    private bool _replay;
    private bool _female;
    private bool _genderSelected;
    private bool _nameSent;
    private bool _capturePending;
    private bool IsFrontendReplay => _replay || _startupValidation is not null;

    private static string? ReadEvidenceDirectory(string[] args) =>
        args.FirstOrDefault(arg => arg.StartsWith(EvidencePrefix, StringComparison.Ordinal))?[EvidencePrefix.Length..];

    private bool TryRunStandaloneDiagnostic(string[] args)
    {
        if (CreateDiagnosticNode(args) is { } diagnostic)
        {
            AddChild(diagnostic);
            return true;
        }

        if (!args.Any(IsDirectTraversalArgument))
            return false;

        OpenTraversalScene();
        return true;
    }

    private static bool IsDirectTraversalArgument(string argument) =>
        argument.StartsWith("--build-", StringComparison.Ordinal) ||
        argument.EndsWith("-replay", StringComparison.Ordinal) ||
        argument.StartsWith("--trainer-", StringComparison.Ordinal) ||
        argument.StartsWith("--gamesave-proof", StringComparison.Ordinal) ||
        argument.StartsWith("--breakthrough-proof", StringComparison.Ordinal) ||
        argument.StartsWith("--load-save=", StringComparison.Ordinal) ||
        argument is "--interior-visuals" or "--battle-presentation-proof" or "--startup-art-proof";

    private Node? CreateDiagnosticNode(string[] args)
    {
        if (args.Any(arg => arg.StartsWith("--evolution-save105=", StringComparison.Ordinal)))
            return new EvolutionPersistenceProof105();
        if (args.Contains("--evolution-gallery105"))
            return new EvolutionGallery105();
        if (args.Contains("--ability-gallery106"))
            return new AbilityGallery106();
        if (args.Any(arg => arg.StartsWith("--ability-save106=", StringComparison.Ordinal)))
            return new AbilityPersistenceProof106();

        string OutputDirectory() => _evidence ?? throw new InvalidOperationException("Gallery output requires --evidence-dir=.");

#if DEBUG
        if (args.Contains("--wild-entry-gallery002"))
            return new WildEntranceGallery002 { Output = OutputDirectory(), Water002 = args.Contains("--wild-water002") };
        if (args.Contains("--send-out-gallery002"))
            return new SendOutGallery002
            {
                Output = OutputDirectory(),
                WaterPlanes002 = args.Contains("--water-release002"),
                LaterSendouts002 = args.Contains("--later-sendout002")
            };
        if (args.Contains("--trainer-intro-gallery002"))
            return new TrainerIntroductionGallery002 { Output = OutputDirectory() };
        if (args.Contains("--affine-sampling002"))
            return new AffineSamplingGallery002
            {
                Output = OutputDirectory(),
                CrossMatrices002 = args.Contains("--cross-matrices002")
            };
        if (args.Contains("--knockout-gallery002"))
            return new KnockoutPresentationGallery002
            {
                Output = OutputDirectory(),
                ExtendedBackFamilies002 = args.Contains("--back-families002"),
                TranslationFamilies002 = args.Contains("--translation-families002"),
                AffineFamilies002 = args.Contains("--affine-families002"),
                RemainingBackFamilies002 = args.Contains("--remaining-back-families002"),
                FrontSquishFamilies002 = args.Contains("--front-squish-families002"),
                FrontTranslations002 = args.Contains("--front-translations002"),
                FrontAffineFamilies002 = args.Contains("--front-affine-families002")
            };
        if (args.Contains("--faint-gallery002"))
            return new FaintPresentationGallery002 { Output = OutputDirectory() };
        if (args.Contains("--shiny-gallery002"))
            return new ShinyPresentationGallery002 { Output = OutputDirectory() };
        if (args.Contains("--appearance-gallery002"))
            return new PokemonAppearanceGallery002 { Output = OutputDirectory() };
#endif

        if (args.Contains("--tackle-gallery104"))
            return new TackleGallery104 { Size = Size };
        if (args.Contains("--battle-animation-gallery003"))
            return new BattleAnimationGallery003
            {
                Output = OutputDirectory(),
                WaterMechanics002 = args.Contains("--water-mechanics-gallery002"),
                Size = Size
            };
        return null;
    }

    private void ConfigureFrontendReplay(string[] args)
    {
        bool HasOption(string prefix) => args.Any(arg => arg.StartsWith(prefix, StringComparison.Ordinal));

        _female = args.Contains("--new-game-may");
        _replay = HasOption("--new-game-validation=") || HasOption("--wild-campaign-validation=") ||
            HasOption("--startup-world-validation=") || HasOption("--world-fixes-validation=");

        if (args.Contains("--performance103"))
        {
            if (!HasOption("--save-dir=") || _evidence is null)
                throw new InvalidOperationException("Performance review requires explicit private save and evidence directories.");
            _replay = true;
        }
#if DEBUG
        if (args.Contains("--pokedex-proof002") || HasOption("--follower-playtest=") ||
            HasOption("--running-proof002=") || HasOption("--route102-proof002="))
        {
            if (!HasOption("--save-dir=") || _evidence is null)
                throw new InvalidOperationException("Campaign 002 proof requires private save and evidence directories.");
            _replay = true;
        }
#endif
    }

    private void DriveFrontendPlaytests()
    {
        if (_startupValidation is not null)
        {
            DriveStartupValidation();
            if (_finishing)
                return;
        }
        else if (_replay && _session.Snapshot.Tick % 2 == 0)
            ReplayInput();

        DriveDeveloperFrontendProof();
    }

    private void CheckReplayBudget()
    {
        if (_replay && _session.Snapshot.Tick > ReplayTickBudget)
            throw new InvalidOperationException("Frontend replay exceeded budget.");
    }

    private void Send(Key code, uint unicode = 0)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = code, PhysicalKeycode = code, Unicode = unicode, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = code, PhysicalKeycode = code, Unicode = unicode, Pressed = false });
        Input.FlushBufferedEvents();
    }

    private void ReplayInput()
    {
        if (CaptureWorldFixFrontend001())
            return;

        var phase = _session.Snapshot.Phase;
        if (phase == FrontendPhase.Gender && _female && !_genderSelected)
        {
            _genderSelected = true;
            Send(Enum.Parse<Key>(_bindings.Down));
            return;
        }

        if (phase == FrontendPhase.NameEntry)
        {
            if (!_nameSent)
            {
                _nameSent = true;
                foreach (char character in "HOENN")
                    Send((Key)character, character);
            }
            Send(Key.Enter);
            return;
        }

        Send(Enum.Parse<Key>(_bindings.Start));
    }

    private void RecordReplayInput(long tick, Key code, long unicode)
    {
        _keys.Add(new { tick, key = code.ToString(), unicode, origin = "Godot Input.ParseInputEvent" });
    }

    private void SaveFrontendReplay()
    {
        string output = _evidence ?? throw new InvalidOperationException("Replay evidence required");
        Directory.CreateDirectory(output);
        var report = new
        {
            status = "RUNTIME_VERIFIED",
            scope = "Godot keyboard introduction replay, not autonomous campaign",
            profile = _session.Profile,
            options = _session.Options,
            trace = _trace,
            inputs = _keys
        };
        File.WriteAllText(Path.Combine(output, "frontend-runtime.json"),
            JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print("FRONTEND_REPLAY_PASS " + _session.Profile);
    }
}

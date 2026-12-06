using Godot;
using Emerald.Application;
using System.Text.Json;
using File=System.IO.File;

/// <summary>One product frontend, existing Application owner and original truck handoff.</summary>
public partial class BootHost : Control
{
    private FrontendSession _session=null!;
    private FrontendCanvas001 _canvas=null!;
    private OverworldSessionOwner _overworldOwner=null!;
    private readonly NamingKeyboard001 _naming=new();
    private FrontendPreferencesStore001 _preferencesStore=null!;
    private GameKeyBindings001 _bindings=new();
    private bool _preferencesBlocked,_ready,_replay,_female,_genderSelected,_nameSent,_finishing,_capturePending;
    private bool _controls,_bindingCapture;private int _controlSelection;
    private string _notice="";
    private FrontendPhase? _previous;
    private string? _evidence;
    private readonly List<object> _trace=[];
    private readonly List<object> _keys=[];
    private static bool Legacy(string a)=>a.StartsWith("--build-",StringComparison.Ordinal)||a.EndsWith("-replay",StringComparison.Ordinal)||a=="--interior-visuals"||a.StartsWith("--trainer-",StringComparison.Ordinal)||a.StartsWith("--gamesave-proof",StringComparison.Ordinal)||a.StartsWith("--breakthrough-proof",StringComparison.Ordinal)||a is "--battle-presentation-proof"or"--startup-art-proof"||a.StartsWith("--load-save=",StringComparison.Ordinal);
    public override void _Ready()
    {
        try
        {
            var args=OS.GetCmdlineUserArgs();
            if (ForgeLaunch.Requested(args))
            {
                _evidence = args.FirstOrDefault(argument => argument.StartsWith("--evidence-dir=", StringComparison.Ordinal))?[15..];
                var forge = ForgeLaunch.Open(args, ProjectSettings.GlobalizePath("user://"));
                _overworldOwner = OverworldSessionOwner.ForTree(GetTree());
                _overworldOwner.InitializeDeveloperAccess(commandLineOptIn: true);
                _overworldOwner.Forge = forge;
                var forgePreferences = LoadFrontendPreferences(new(forge.Storage.PreferencesDirectory), out _);
                _overworldOwner.Options = forgePreferences.EffectiveOptions;
                _overworldOwner.Bindings = forgePreferences.EffectiveBindings;
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://TraversalHost.tscn");
                return;
            }
            if (args.Any(arg => arg.StartsWith("--evolution-save105=")))
            { AddChild(new EvolutionPersistenceProof105()); return; }
            if (args.Contains("--evolution-gallery105")) { AddChild(new EvolutionGallery105()); return; }
            if (args.Contains("--ability-gallery106")) { AddChild(new AbilityGallery106()); return; }
            if (args.Any(arg => arg.StartsWith("--ability-save106="))) { AddChild(new AbilityPersistenceProof106()); return; }
#if DEBUG
            if(args.Contains("--wild-entry-gallery002"))
            {AddChild(new WildEntranceGallery002{Output=args.First(a=>a.StartsWith("--evidence-dir="))[15..],Water002=args.Contains("--wild-water002")});return;}
            if(args.Contains("--send-out-gallery002"))
            { AddChild(new SendOutGallery002 { Output=args.First(a=>a.StartsWith("--evidence-dir="))[15..],
                WaterPlanes002=args.Contains("--water-release002"),LaterSendouts002=args.Contains("--later-sendout002") });return; }
            if(args.Contains("--trainer-intro-gallery002"))
            { AddChild(new TrainerIntroductionGallery002 { Output=args.First(a=>a.StartsWith("--evidence-dir="))[15..] });return; }
            if(args.Contains("--affine-sampling002"))
            { AddChild(new AffineSamplingGallery002{Output=args.First(a=>a.StartsWith("--evidence-dir="))[15..],CrossMatrices002=args.Contains("--cross-matrices002")});return; }
            if(args.Contains("--knockout-gallery002"))
            {
                AddChild(new KnockoutPresentationGallery002
                {
                    Output = args.First(a => a.StartsWith("--evidence-dir="))[15..],
                    ExtendedBackFamilies002 = args.Contains("--back-families002"),
                    TranslationFamilies002 = args.Contains("--translation-families002"),
                    AffineFamilies002 = args.Contains("--affine-families002"),
                    RemainingBackFamilies002 = args.Contains("--remaining-back-families002"),
                    FrontSquishFamilies002 = args.Contains("--front-squish-families002"),
                    FrontTranslations002 = args.Contains("--front-translations002"),
                    FrontAffineFamilies002 = args.Contains("--front-affine-families002")
                });
                return;
            }
            if(args.Contains("--faint-gallery002"))
            { AddChild(new FaintPresentationGallery002{Output=args.First(a=>a.StartsWith("--evidence-dir="))[15..]});return; }
            if(args.Contains("--shiny-gallery002"))
            { AddChild(new ShinyPresentationGallery002{Output=args.First(a=>a.StartsWith("--evidence-dir="))[15..]});return; }
            if(args.Contains("--appearance-gallery002"))
            { AddChild(new PokemonAppearanceGallery002{Output=args.First(a=>a.StartsWith("--evidence-dir="))[15..]});return; }
#endif
            if(args.Contains("--tackle-gallery104")){AddChild(new TackleGallery104{Size=Size});return;}
            if(args.Contains("--battle-animation-gallery003")){AddChild(new BattleAnimationGallery003{WaterMechanics002=args.Contains("--water-mechanics-gallery002"),Output=args.First(a=>a.StartsWith("--evidence-dir="))[15..],Size=Size});return;}
            if(args.Any(Legacy)){GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile,"res://TraversalHost.tscn");return;}
            _replay=args.Any(a=>a.StartsWith("--new-game-validation=")||a.StartsWith("--wild-campaign-validation=")||a.StartsWith("--startup-world-validation=")||a.StartsWith("--world-fixes-validation="));_female=args.Contains("--new-game-may");
            if(args.Contains("--performance103"))
            {
                if(!args.Any(a=>a.StartsWith("--save-dir="))||!args.Any(a=>a.StartsWith("--evidence-dir=")))
                    throw new InvalidOperationException("Performance review requires explicit private save and evidence directories.");
                _replay=true;
            }
#if DEBUG
            if (args.Contains("--pokedex-proof002") || args.Any(a => a.StartsWith("--follower-playtest=", StringComparison.Ordinal)) || args.Any(a =>
                a.StartsWith("--running-proof002=", StringComparison.Ordinal) ||
                a.StartsWith("--route102-proof002=", StringComparison.Ordinal)))
            {
                if (!args.Any(a => a.StartsWith("--save-dir=", StringComparison.Ordinal)) ||
                    !args.Any(a => a.StartsWith("--evidence-dir=", StringComparison.Ordinal)))
                    throw new InvalidOperationException("Campaign 002 proof requires private save and evidence directories.");
                _replay = true;
            }
#endif
            _evidence=args.FirstOrDefault(a=>a.StartsWith("--evidence-dir="))?[15..];
            _overworldOwner = OverworldSessionOwner.ForTree(GetTree());
            _overworldOwner.InitializeDeveloperAccess(args.Contains("--developer-mode", StringComparer.Ordinal));
            _overworldOwner.ResolveNativeCampaign();
            string? nativeProof = NativeCampaignPlaytest.Read(args, _overworldOwner.NativeCampaign);
            _replay |= nativeProof is not null;
            bool returnToPersonalMenu = _overworldOwner.TakePersonalMenuRequest();
            var storage = GameLaunchStorage.Resolve(ProjectSettings.GlobalizePath("user://"), args,
                enterDeveloperMode: _overworldOwner.DeveloperLauncherFrontend);
            var summary = storage.DeveloperMode ? null : new GameSaveStore(storage.SaveDirectory).ReadSummary(storage.SaveSlot);
            if (nativeProof is not null && summary is null)
                throw new InvalidOperationException("Complete the ordinary private starter sequence before running the native campaign proof.");
            _preferencesStore = new(storage.PreferencesDirectory);
            var preferences = LoadFrontendPreferences(_preferencesStore, out _preferencesBlocked);
            if (_preferencesBlocked) _notice = "CONFIG INVALID; KEPT";
            _bindings=preferences.EffectiveBindings;
            _session=new(JsonSerializer.Deserialize<FrontendContent>(Godot.FileAccess.GetFileAsString("res://Frontend/content.json"))!,
                preferences.EffectiveOptions,summary is not null,playOpening:!returnToPersonalMenu,developerLauncher:storage.DeveloperMode,
                readDeveloperAccess: () => _overworldOwner.DeveloperAccessEnabled);
            if (returnToPersonalMenu) _session.Confirm();
            _canvas=new(){Session=_session,Naming=_naming,Bindings=_bindings,SaveSummary=summary};AddChild(_canvas);Resized+=Layout;Layout();
            InitializeStartupValidation(args);
            InitializeOriginalOpening012();
            InitializeDeveloperFrontend(args);
            DeveloperUnlockPlaytest.Attach(GetTree(), args);
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus,_replay||_startupValidation is not null);
            _ready=true;Render();GD.Print("FRONTEND_READY native pixel UI; source text; independent configuration; fixed60Hz");
        }
        catch(Exception ex){Fail(ex);}
    }
    private void Layout(){_originalOpening012?.Resize(Size);if(_canvas is null)return;var logical=FrontendCanvas001.LogicalSize;_canvas.Scale=Size/logical;_canvas.Position=Vector2.Zero;}
    private static FrontendPreferences001 LoadFrontendPreferences(FrontendPreferencesStore001 store, out bool blocked)
    {
        blocked = false;
        try { return store.Load(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
            or JsonException or NotSupportedException)
        {
            blocked = true;
            GD.Print("FRONTEND_CONFIG_REJECTED " + ex.Message);
            return new();
        }
    }

    private void SavePreferences()
    {
        if(_preferencesBlocked)return;
        _preferencesStore.Save(_preferencesStore.Load() with { Options = _session.Options, Bindings = _bindings });
    }
    public override void _Input(InputEvent input)
    {
        if(!_ready||_finishing||input is not InputEventKey key)return;
        if(ProductControls001.HandleWindowShortcut(key)){GetViewport().SetInputAsHandled();return;}
        if (_codeDialog is { Visible: true } dialog) { dialog.HandleEscape(key); return; }
        if(!key.Pressed||key.Echo&&_session.Snapshot.Phase!=FrontendPhase.NameEntry)return;
        try
        {
            Key code=key.PhysicalKeycode!=Key.None?key.PhysicalKeycode:key.Keycode;
            _keys.Add(new{tick=_session.Snapshot.Tick,key=code.ToString(),unicode=key.Unicode,origin=_replay||_startupValidation is not null?"Godot Input.ParseInputEvent":"keyboard"});
            if(_session.Snapshot.Phase==FrontendPhase.NameEntry)
            {
                if(code==Key.Backspace)_naming.Backspace();
                else if(code==Key.Enter){if(_naming.Submit())_session.SubmitName(_naming.Name);else _notice="PLEASE TYPE YOUR NAME";}
                else if(!key.CtrlPressed&&!key.AltPressed&&!key.MetaPressed&&key.Unicode<=char.MaxValue&&char.IsLetterOrDigit((char)key.Unicode))
                {if(!_naming.Type((char)key.Unicode))_notice="MAXIMUM 7 CHARACTERS";else _notice="";}
                Render();GetViewport().SetInputAsHandled();return;
            }
            if(_bindingCapture)
            {
                if(code==Key.Escape){_bindingCapture=false;_notice="CANCELLED";}
                else try{_bindings=_bindings.Rebind((GameAction001)_controlSelection,code.ToString());_bindingCapture=false;_notice="KEY UPDATED";}catch(InvalidDataException){_notice="KEY IN USE / RESERVED";}
                Render();GetViewport().SetInputAsHandled();return;
            }
            var action=_bindings.Resolve(code.ToString());
            if(action==GameAction001.L&&_session.Options.ButtonMode==ButtonMode001.LEqualsA)action=GameAction001.A;
            else if(_session.Options.ButtonMode==ButtonMode001.LR&&_session.Snapshot.Phase is FrontendPhase.Options or FrontendPhase.NameEntry)
            {if(action==GameAction001.L)action=GameAction001.Left;else if(action==GameAction001.R)action=GameAction001.Right;}
            if (HandleDeveloperFrontend(action)) { GetViewport().SetInputAsHandled(); return; }
            if(HandleOriginalOpeningInput012(action)){GetViewport().SetInputAsHandled();Render();return;}
            if(_controls)
            {
                if(action==GameAction001.Up)_controlSelection=(_controlSelection+9)%10;
                else if(action==GameAction001.Down)_controlSelection=(_controlSelection+1)%10;
                else if(action is GameAction001.A or GameAction001.Start){_bindingCapture=true;_notice="";}
                else if(action==GameAction001.B){_controls=false;SavePreferences();}
            }
            else if(_session.Snapshot.Phase==FrontendPhase.Options)
            {
                if(action==GameAction001.Up)_session.MoveOption(-1);
                else if(action==GameAction001.Down)_session.MoveOption(1);
                else if(action==GameAction001.Left)_session.ChangeOption(-1);
                else if(action==GameAction001.Right)_session.ChangeOption(1);
                else if(action is GameAction001.A or GameAction001.Start)
                {
                    if(_session.OptionSelection==FrontendSession.ControlsOptionIndex){_controls=true;_controlSelection=0;_notice="";}
                    else if(_session.EnterCodeSelected)OpenDeveloperCode();
                    else if(_session.OptionSelection==FrontendSession.SaveOptionIndex){_session.Cancel();SavePreferences();}
                    else _session.ChangeOption(1);
                }
                else if(action==GameAction001.B){_session.Cancel();SavePreferences();}
            }
            else
            {
                if(action is GameAction001.Up or GameAction001.Left)_session.Navigate(-1);
                else if(action is GameAction001.Down or GameAction001.Right)_session.Navigate(1);
                else if(action is GameAction001.A or GameAction001.Start)_session.Confirm();
                else if(action==GameAction001.B)_session.Cancel();
            }
            GetViewport().SetInputAsHandled();Render();
        }
        catch(Exception ex){Fail(ex);}
    }
    public override void _PhysicsProcess(double delta)
    {
        if(!_ready||_finishing||_capturePending)return;
        try
        {
            if(ProcessOriginalOpening012())return;
            if(_startupValidation is not null){DriveStartupValidation();if(_finishing)return;}
            else if(_replay&&_session.Snapshot.Tick%2==0)ReplayInput();
            DriveDeveloperFrontendProof();
            _session.Tick();Render();
            if(_replay&&_session.Snapshot.Tick>6000)throw new InvalidOperationException("Frontend replay exceeded budget.");
            if(_session.Snapshot.Phase==FrontendPhase.ContinueRequested)
            {
                if(_capturePending)return;
                _finishing=true;StartContinue();return;
            }
            if(_session.Snapshot.Phase!=FrontendPhase.ReadyForTruck)return;
            if(_canvas.BirchInputLocked012)return;
            if(_startupValidation is not null)FinishStartupProof("READY_FOR_EXISTING_TRUCK",exit:false);
            _finishing=true;SavePreferences();
            if(_replay)
            {
                Directory.CreateDirectory(_evidence??throw new InvalidOperationException("Replay evidence required"));
                File.WriteAllText(Path.Combine(_evidence,"frontend-runtime.json"),JsonSerializer.Serialize(new{status="RUNTIME_VERIFIED",scope="Godot keyboard introduction replay, not autonomous campaign",profile=_session.Profile,options=_session.Options,trace=_trace,inputs=_keys},new JsonSerializerOptions{WriteIndented=true}));
                GD.Print("FRONTEND_REPLAY_PASS "+_session.Profile);
            }
            StartCampaign(_session.Profile,_session.Options);
        }
        catch(Exception ex){Fail(ex);}
    }
    private void Send(Key code,uint unicode=0)
    {
        Input.ParseInputEvent(new InputEventKey{Keycode=code,PhysicalKeycode=code,Unicode=unicode,Pressed=true});
        Input.ParseInputEvent(new InputEventKey{Keycode=code,PhysicalKeycode=code,Unicode=unicode,Pressed=false});Input.FlushBufferedEvents();
    }
    private void ReplayInput()
    {
        if(CaptureWorldFixFrontend001())return;
        var phase=_session.Snapshot.Phase;
        if(phase==FrontendPhase.Gender&&_female&&!_genderSelected){_genderSelected=true;Send(Enum.Parse<Key>(_bindings.Down));return;}
        if(phase==FrontendPhase.NameEntry)
        {
            if(!_nameSent){_nameSent=true;foreach(char c in "HOENN")Send((Key)char.ToUpperInvariant(c),c);}
            Send(Key.Enter);return;
        }
        Send(Enum.Parse<Key>(_bindings.Start));
    }
    private void Render()
    {
        var s=_session.Snapshot;
        bool phaseChanged=_previous!=s.Phase;
        if(_previous!=s.Phase)
        {
            if(s.Phase==FrontendPhase.NameEntry){_naming.Reset(s.Name);_notice="";}
            _trace.Add(s);_previous=s.Phase;
        }
        _canvas.Controls=_controls;_canvas.ControlSelection=_controlSelection;_canvas.CapturingBinding=_bindingCapture;_canvas.Bindings=_bindings;_canvas.Notice=_notice;_canvas.QueueRedraw();
        _canvas.Visible=s.Phase is not(FrontendPhase.Opening or FrontendPhase.Title);
        RenderOriginalOpening012(s,phaseChanged);
        if (phaseChanged && s.Phase == FrontendPhase.DeveloperScenarios) ShowDeveloperScenarios();
    }
    private void StartCampaign(PlayerProfile profile,GameOptions options)
    {
        _overworldOwner.NewGameProfile=profile;_overworldOwner.Options=options;_overworldOwner.Bindings=_bindings;_overworldOwner.RequestedContinue=false;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile,"res://TraversalHost.tscn");
    }
    private void StartContinue()
    {
        _overworldOwner.RequestedContinue=true;_overworldOwner.Options=_session.Options;_overworldOwner.Bindings=_bindings;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile,"res://TraversalHost.tscn");
    }
    private void Fail(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
}

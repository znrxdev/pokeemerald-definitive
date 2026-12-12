using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;
using File = System.IO.File;

public partial class DeveloperUnlockPlaytest : Node
{
    private const string ProofNodeName = "DeveloperUnlockPlaytest";
    private GameLaunchStorage _personal = null!, _developer = null!;
    private string _mode = "", _evidence = "", _saveHash = "";
    private FrontendPreferencesStore001 PersonalPreferences => new(_personal.PreferencesDirectory);
    private OverworldSessionOwner SessionOwner => GetTree().Root.GetNode<OverworldSessionOwner>("OverworldSessionOwner");

    internal static void Attach(SceneTree tree, string[] args)
    {
        const string prefix = "--developer-unlock-playtest=";
        var argument = args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal));
        if (argument is null || tree.Root.HasNode(ProofNodeName)) return;
        string mode = argument[prefix.Length..];
        string user = ProjectSettings.GlobalizePath("user://");
        var personal = GameLaunchStorage.Resolve(user, args, enterDeveloperMode: false);
        var root = new DirectoryInfo(Path.GetTempPath()).Parent;
        string? evidence = args.FirstOrDefault(a => a.StartsWith("--evidence-dir=", StringComparison.Ordinal))?[15..];
        if (mode is not ("write" or "read" or "cli" or "recovery") || (mode == "cli") != args.Contains("--developer-mode", StringComparer.Ordinal) ||
            personal.SaveSlot != "gamesave-v1.json" || root is null ||
            !root.Name.StartsWith("EmeraldTesting-", StringComparison.Ordinal) ||
            !string.Equals(personal.SaveDirectory, Path.Combine(root.FullName, "saves"), StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(personal.PreferencesDirectory, Path.Combine(root.FullName, "preferences"), StringComparison.OrdinalIgnoreCase) ||
            evidence is null || !Path.GetFullPath(evidence).StartsWith(root.FullName + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Developer unlock proof requires the private Godot launcher.");

        tree.Root.CallDeferred(Node.MethodName.AddChild, new DeveloperUnlockPlaytest
        {
            Name = ProofNodeName,
            _mode = mode,
            _personal = personal,
            _developer = GameLaunchStorage.Resolve(user, args, enterDeveloperMode: true),
            _evidence = evidence
        });
    }

    public override async void _Ready()
    {
        try
        {
            Directory.CreateDirectory(_evidence);
            _saveHash = PersonalSaveHash();
            var boot = await Scene<BootHost>();
            var title = Find<FrontendCanvas001>(boot).First().Session;
            for (int attempt = 0; title.Snapshot.Phase != FrontendPhase.MainMenu && attempt < 200; attempt++)
            {
                await Press(Key.Enter);
                for (int frame = 0; frame < 5; frame++) await NextFrame();
            }
            Require(title.Snapshot.Phase == FrontendPhase.MainMenu, "Title did not become ready.");
            if (_mode == "cli")
                await VerifyCommandLineAccess(boot, title);
            else
                await VerifyPersonalAccess(boot, title);

            Require(PersonalSaveHash() == _saveHash, "The personal save changed.");
            File.WriteAllText(Path.Combine(_evidence, "result.txt"),
                $"DEVELOPER_UNLOCK_PASS {_mode}{System.Environment.NewLine}Personal save SHA256 {_saveHash}");
            GD.Print("DEVELOPER_UNLOCK_PASS " + _mode);
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task VerifyPersonalAccess(BootHost boot, FrontendSession title)
    {
        Require(title.CanContinue && !title.DeveloperOptionsAvailable && !SessionOwner.DeveloperAccessEnabled,
            "The ordinary title inherited developer access.");
        if (_mode == "write")
        {
            using var legacy = JsonDocument.Parse(File.ReadAllText(PersonalPreferences.Path));
            Require(legacy.RootElement.GetProperty("DeveloperModeUnlocked").GetBoolean(),
                "The write fixture must contain the obsolete true preference.");
            await RejectAndCancelFromTitle(boot, title);
        }

        await Press(Key.Enter);
        var field = await Scene<TraversalHost>();
        var personalSession = SessionOwner.Session!;
        await AssertLockedField(field);
        if (_mode == "read")
        {
            await Capture("locked-after-restart");
            return;
        }

        var personalSettings = PersonalPreferences.Load();
        await UnlockFromField(field);
        await Press(Key.X);
        if (_mode == "recovery")
        {
            await VerifyUnreadableScenario(personalSession);
            Require(PersonalPreferences.Load() == personalSettings, "Recovery changed personal preferences.");
            Require(personalSession.EffectiveOptions008 == personalSettings.EffectiveOptions,
                "Recovery did not restore the personal runtime options.");
            return;
        }

        string normalState = PersistentState(personalSession);
        await Press(Key.Enter);
        await ChooseFieldEntry(DeveloperText.DevOptions);
        Require(ReferenceEquals(SessionOwner.Session, personalSession) && SessionOwner.DeveloperScenario is null &&
            ReferenceEquals(GetTree().CurrentScene, field) && PersistentState(personalSession) == normalState,
            "Opening DEV OPTIONS replaced or mutated the active personal session.");
        await Capture("personal-dev-options");
        await Press(Key.Escape);
        if (FieldMenus().IsOpen) await Press(Key.X);

        await VerifyPersonalPokemonEditor(field, personalSession);
        await MoveOneTile(personalSession);
        Require(PersistentState(personalSession) != normalState, "No unsaved state was produced.");
        await OpenScenarioSelection();
        var selector = await Scene<BootHost>();
        await ChooseListEntry(selector, DeveloperText.ReturnToPersonalPlay);
        field = await Scene<TraversalHost>();
        Require(ReferenceEquals(SessionOwner.Session, personalSession), "Returning from the selector recreated the personal session.");

        string unsaved = PersistentState(personalSession);
        await OpenScenarioSelection();
        selector = await Scene<BootHost>();
        var scenario = await StartScenario(selector);
        Require(!ReferenceEquals(SessionOwner.Session, personalSession) && SessionOwner.HasParkedPersonalSession &&
            SessionOwner.Session!.EffectiveOptions008 != personalSettings.EffectiveOptions &&
            PersonalSaveHash() == _saveHash && PersistentState(personalSession) == unsaved,
            "Scenario entry did not isolate the development state.");

        await Press(Key.Enter);
        await ChooseFieldEntry(DeveloperText.DevOptions);
        await ChooseListEntry(scenario, DeveloperText.Scenario);
        await ChooseListEntry(scenario, DeveloperText.ReturnToPersonalPlay);
        field = await ConfirmReturnToPersonalPlay(scenario, DeveloperText.ReturnToPersonalPlay, personalSession, unsaved);
        Require(personalSession.EffectiveOptions008 == personalSettings.EffectiveOptions,
            "The resumed session did not restore its runtime options.");
        Require(PersonalPreferences.Load() == personalSettings, "The scenario changed personal preferences on disk.");
        await Capture("resumed-unsaved-play");

        await Press(Key.F10);
        await ChooseListEntry(field, DeveloperText.System);
        await HighlightListEntry(field, DeveloperText.DisableDeveloperMode);
        string beforeDisable = PersistentState(personalSession);
        Tap(Key.Enter);
        Require(!SessionOwner.DeveloperAccessEnabled, "Disable Developer Mode did not revoke access.");
        Require(ReferenceEquals(SessionOwner.Session, personalSession) && PersistentState(personalSession) == beforeDisable,
            "Disabling tools replaced or changed the active personal session.");
        await NextFrame();
        await AssertLockedField(field);
        await Capture("disabled-pause");
        await UnlockFromField(field);
        Require(SessionOwner.DeveloperAccessEnabled, "The process should remain enabled until exit in this proof.");
        await Press(Key.X);
        await Press(Key.F9);
        Require(SessionOwner.DeveloperAccessEnabled && !ReferenceEquals(SessionOwner.Session, personalSession),
            "Loading a save lost temporary developer access.");
        await Press(Key.Enter);
        Require(FieldMenus().Snapshot.Entries.Contains(DeveloperText.DevOptions), "DEV OPTIONS disappeared after loading.");
    }

    // Reutiliza el escenario privado creado por la fase write. El selector debe poder leer
    // su resumen antes de simular un error de apertura sin tocar el contenido del archivo.
    private async Task VerifyUnreadableScenario(TraversalSession personal)
    {
        var scenario = DeveloperScenario.All[0];
        string path = Path.Combine(_developer.SaveDirectory, scenario.SaveSlot);
        Require(File.Exists(path), "Run the write phase in this private test session first.");
        byte[] before = File.ReadAllBytes(path);

        await MoveOneTile(personal);
        await OpenScenarioSelection();
        var selector = await Scene<BootHost>();
        Require(SessionOwner.HasParkedPersonalSession, "The personal session was not parked.");
        string unsaved = PersistentState(personal);
        await ChooseListEntry(selector, scenario.Name);
        TraversalHost resumed;
        using (File.Open(path, FileMode.Open, System.IO.FileAccess.Read, FileShare.None))
        {
            resumed = await ConfirmReturnToPersonalPlay(selector, DeveloperText.ContinueScenario, personal, unsaved);
        }

        Require(before.SequenceEqual(File.ReadAllBytes(path)), "Recovery changed the scenario save.");
        Require(SessionOwner.DeveloperAccessEnabled, "Recovery revoked developer access.");
        Require(Find<Label>(resumed).Any(label => label.IsVisibleInTree() && label.Text == DeveloperText.ScenarioOpenFailed),
            "Personal play resumed without a visible recovery notice.");
        await Capture("scenario-load-recovery");
        await MoveOneTile(personal);
        await Press(Key.F10);
        Require(VisibleList(resumed).ItemCount > 0, "Developer tools did not reopen after recovery.");
    }

    private async Task<TraversalHost> ConfirmReturnToPersonalPlay(
        Node menu, string action, TraversalSession personal, string unsaved)
    {
        var tree = GetTree();
        string? restored = null;
        TraversalHost? resumed = null;

        // Después de _Ready y antes del siguiente paso de los NPC, incluso en un fotograma lento.
        void CaptureRestoredField()
        {
            // El primer cambio de escena puede corresponder al escenario que falló.
            if (tree.CurrentScene is TraversalHost field && !SessionOwner.ScenarioOpenFailed
                && ReferenceEquals(SessionOwner.Session, personal) && personal.SaveBlockedReason is null)
            {
                restored = PersistentState(personal);
                resumed = field;
            }
        }

        tree.SceneChanged += CaptureRestoredField;
        try
        {
            await ChooseListEntry(menu, action);
            for (int frame = 0; frame < 360 && resumed is null; frame++)
                await NextFrame();
            Require(ReferenceEquals(SessionOwner.Session, personal) && SessionOwner.DeveloperScenario is null &&
                !SessionOwner.HasParkedPersonalSession, "The scenario did not return ownership to personal play.");
            if (resumed is null)
                throw new InvalidOperationException("Personal play was not ready at the scene change.");
            Require(restored == unsaved, "Unsaved progress differed at the return to personal play.");
            return resumed;
        }
        finally
        {
            tree.SceneChanged -= CaptureRestoredField;
        }
    }

    private async Task VerifyPersonalPokemonEditor(TraversalHost field, TraversalSession personal)
    {
        int originalCount = personal.Party.Count;
        int originalPc = personal.GameState.CampaignServices005!.Storage.Count;
        var before = personal.Snapshot;
        await Press(Key.F10);
        await ChooseListEntry(field, DeveloperText.Pokemon);
        await ChooseListEntry(field, DeveloperText.AddPokemon);
        await Filter(field, "treecko");
        await ChooseListEntry(field, "Treecko");
        await ChooseListEntry(field, DeveloperText.Value(DeveloperText.LevelLabel, 15));
        await Type("23");
        await Press(Key.Enter);
        await ChooseListEntry(field, DeveloperText.Value(DeveloperText.Moves, 1));
        await ChooseListEntry(field, "Tackle");
        await Filter(field, "quick attack");
        await ChooseListEntry(field, "Quick Attack");
        await Press(Key.X);
        await ChooseListEntry(field, DeveloperText.Value(DeveloperText.Ability, DeveloperText.DefaultAbility));
        await ChooseListEntry(field, "Overgrow");
        await Capture("personal-pokemon-editor");
        await ChooseListEntry(field, DeveloperText.AddToPartyOrPc);

        Require(ReferenceEquals(SessionOwner.Session, personal) && personal.Snapshot.Map == before.Map &&
            personal.Snapshot.X == before.X && personal.Snapshot.Y == before.Y, "Preparing a Pokémon moved the personal campaign.");
        if (originalCount < PartyState.MaxPartySize)
        {
            var prepared = personal.Party.Slots.OfType<PartyPokemon>().Single(member =>
                member.Pokemon.Species == SpeciesId.Treecko && member.Pokemon.Level == 23);
            Require(personal.Party.Count == originalCount + 1 && prepared.Pokemon.AbilityId == 65 &&
                prepared.Moves.Single().MoveId == (int)MoveId.QuickAttack, "The active party did not retain the configured Pokémon.");
        }
        else Require(personal.GameState.CampaignServices005.Storage.Count == originalPc + 1,
            "Party overflow did not go to the active PC.");
        await Press(Key.Escape);
        await Press(Key.Escape);
        await Press(Key.Escape);
        if (originalCount < PartyState.MaxPartySize)
            await VerifyPersonalBattle(field, personal);
    }

    private async Task VerifyPersonalBattle(TraversalHost field, TraversalSession personal)
    {
        await Press(Key.F10);
        await ChooseListEntry(field, DeveloperText.Team);
        await ChooseListEntry(field, DeveloperText.ChooseLead);
        await ChooseListEntry(field, DeveloperText.AtLevel("Treecko", 23));
        var prepared = personal.Party.Active!;
        await Press(Key.X);
        await Press(Key.X);
        await Press(Key.Enter);
        await ChooseFieldEntry(DeveloperText.DevOptions);
        await ChooseListEntry(field, DeveloperText.Battle);
        await ChooseListEntry(field, DeveloperText.BattleSetup);
        await Filter(field, "zigzagoon");
        await ChooseListEntry(field, "Zigzagoon");
        await ChooseListEntry(field, DeveloperText.Value(DeveloperText.LevelLabel, 15));
        await Type("3");
        await Press(Key.Enter);
        await ChooseListEntry(field, DeveloperText.BeginBattle);
        Require(personal.WildMenu?.Snapshot is { Opponent: SpeciesId.Zigzagoon, OpponentLevel: 3 } &&
            ReferenceEquals(GetTree().CurrentScene, field), "The configured battle did not use the live personal campaign.");
        await field.PlayDeveloperBattleToField("personal-configured", "Won", MoveId.QuickAttack);
        Require(ReferenceEquals(SessionOwner.Session, personal) && SessionOwner.DeveloperAccessEnabled &&
            personal.Party.Active!.Pokemon.Experience > prepared.Pokemon.Experience,
            "A full personal developer battle did not restore the session, access and earned EXP.");
    }

    private async Task Filter(TraversalHost field, string query)
    {
        await Press(Key.Slash);
        await Type(query);
        var focused = Find<LineEdit>(field).Single(edit => edit.HasFocus());
        Require(focused.Text == query, "Search did not capture the typed query.");
        await Press(Key.Enter);
        Require(!focused.HasFocus() && VisibleList(field).ItemCount > 0, "Search did not return focus to matching results.");
    }

    private async Task VerifyCommandLineAccess(BootHost boot, FrontendSession title)
    {
        Require(title.DeveloperLauncher && title.DeveloperOptionsAvailable && SessionOwner.DeveloperAccessEnabled,
            "The launcher did not opt in for this process.");
        await Press(Key.Enter);
        var field = await StartScenario(boot);
        var scenario = SessionOwner.Session!;
        await Press(Key.F10);
        await ChooseListEntry(field, DeveloperText.System);
        await ChooseListEntry(field, DeveloperText.DisableDeveloperMode);
        Require(ReferenceEquals(SessionOwner.Session, scenario), "Disabling launcher access replaced its scenario.");
        SessionOwner.InitializeDeveloperAccess(commandLineOptIn: true);
        await AssertLockedField(field);
        await Capture("cli-disabled-pause");
        await UnlockFromField(field);
        Require(ReferenceEquals(SessionOwner.Session, scenario), "Re-enabling tools replaced the launcher scenario.");
    }

    private async Task AssertLockedField(TraversalHost field)
    {
        await Press(Key.F10);
        Require(!SessionOwner.DeveloperAccessEnabled && !Find<ItemList>(field).Any(list => list.IsVisibleInTree()),
            "F10 exposed tools while developer access was disabled.");
        if (!FieldMenus().IsOpen) await Press(Key.Enter);
        Require(FieldMenus().Page == "Pause" && !FieldMenus().Snapshot.Entries.Contains(DeveloperText.DevOptions),
            "A locked pause menu exposed DEV OPTIONS.");
    }

    private async Task RejectAndCancelFromTitle(BootHost boot, FrontendSession title)
    {
        await Press(Key.Up);
        await Press(Key.Enter);
        Require(title.Snapshot.Phase == FrontendPhase.Options, "Locked title must still offer ordinary Options.");
        await Press(Key.Up);
        await Press(Key.Up);
        await Capture("title-options");
        await Press(Key.Z);
        await Type("wrong");
        await Press(Key.Enter);
        var feedback = Find<Label>(boot).Single(label => label.Name == "DeveloperCodeFeedback");
        Require(feedback.IsVisibleInTree() && feedback.Text == DeveloperText.InvalidCode, "Wrong code did not show validation feedback.");
        Require(!SessionOwner.DeveloperAccessEnabled, "Wrong code unlocked Developer Mode.");
        await Capture("invalid-code");
        await Press(Key.Escape);
        Require(!feedback.IsVisibleInTree() && title.Snapshot.Phase == FrontendPhase.Options, "Escape did not cancel code entry.");
        await Press(Key.X);
        await Press(Key.Down);
    }

    private async Task UnlockFromField(TraversalHost field)
    {
        var preferences = new FrontendPreferencesStore001(_mode == "cli" ? _developer.PreferencesDirectory : _personal.PreferencesDirectory);
        string? before = File.Exists(preferences.Path) ? File.ReadAllText(preferences.Path) : null;
        await ChooseFieldEntry("OPTION");
        await Press(Key.Up);
        await Press(Key.Up);
        await Press(Key.Z);
        var input = Find<LineEdit>(field).Single(edit => edit.Name == "DeveloperCodeInput");
        await Type("devmodx");
        Require(input.Text == "devmodx" && input.HasFocus(), "Code field did not receive keyboard text.");
        await Press(Key.Left);
        await Press(Key.Delete);
        await Type("e");
        Require(input.Text == "devmode", "Code field did not support caret editing.");
        await Capture("field-code-edited");
        await Press(Key.Enter);
        Require(!input.IsVisibleInTree() && SessionOwner.DeveloperAccessEnabled, "Code was not accepted in the current process.");
        Require((File.Exists(preferences.Path) ? File.ReadAllText(preferences.Path) : null) == before,
            "Submitting a code changed the preferences file.");
        await Press(Key.X);
        Require(!File.ReadAllText(preferences.Path).Contains("DeveloperModeUnlocked", StringComparison.Ordinal),
            "The unlock was written to preferences.");
        var entries = FieldMenus().Snapshot.Entries.ToArray();
        Require(Array.IndexOf(entries, DeveloperText.DevOptions) == Array.IndexOf(entries, "OPTION") + 1,
            "DEV OPTIONS was not adjacent to OPTION after unlocking.");
        await Capture("unlocked-pause");
    }

    private async Task OpenScenarioSelection()
    {
        var field = (TraversalHost)GetTree().CurrentScene;
        await Press(Key.Enter);
        await ChooseFieldEntry(DeveloperText.DevOptions);
        await ChooseListEntry(field, DeveloperText.Scenario);
        await ChooseListEntry(field, DeveloperText.SelectScenario);
        Require(Selected(VisibleList(field)) == DeveloperText.Cancel, "Scenario confirmation did not start on Cancel.");
        await ChooseListEntry(field, DeveloperText.OpenIsolatedScenario);
    }

    private async Task<TraversalHost> StartScenario(BootHost selector)
    {
        await ChooseListEntry(selector, DeveloperScenario.All[0].Name);
        string save = Path.Combine(_developer.SaveDirectory, DeveloperScenario.All[0].SaveSlot);
        await ChooseListEntry(selector, File.Exists(save) ? DeveloperText.ContinueScenario : DeveloperText.StartScenario);
        var scenario = await Scene<TraversalHost>();
        Require(SessionOwner.DeveloperScenario == DeveloperScenario.All[0] && File.Exists(save),
            "The selected scenario did not open in the development save directory.");
        return scenario;
    }

    private async Task MoveOneTile(TraversalSession session)
    {
        var initial = session.Snapshot;
        foreach (var (key, dx, dy) in new[] { (Key.Right, 1, 0), (Key.Left, -1, 0), (Key.Up, 0, -1), (Key.Down, 0, 1) })
        {
            int x = initial.X + dx, y = initial.Y + dy;
            if (x < 0 || y < 0 || session.EffectiveCell(x, y) is not { Collision: 0 } cell ||
                !Emerald.World.TerrainRules.SupportedWalkBehavior(cell.Behavior) ||
                session.Actors.Any(actor => actor.X == x && actor.Y == y))
                continue;
            KeyEvent(key, pressed: true);
            for (int frame = 0; frame < 40 && session.Snapshot.CompletedSteps == initial.CompletedSteps; frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            KeyEvent(key, pressed: false);
            for (int frame = 0; frame < 90 && session.SaveBlockedReason is not null; frame++) await NextFrame();
            if (session.Snapshot.CompletedSteps > initial.CompletedSteps)
                return;
        }
        throw new InvalidOperationException("No ordinary unsaved movement was possible in the QA save.");
    }

    private CampaignMenuSession001 FieldMenus() => SessionOwner.Session!.Events!.Menus001!;

    private async Task ChooseFieldEntry(string label)
    {
        var menu = FieldMenus();
        Require(menu.Page == "Pause" && menu.Snapshot.Entries.Contains(label), "Pause entry missing: " + label);
        for (int step = 0; menu.Snapshot.Entries[menu.Snapshot.Selection] != label && step < menu.Snapshot.Entries.Count; step++)
            await Press(Key.Down);
        Require(menu.Snapshot.Entries[menu.Snapshot.Selection] == label, "Could not select pause entry: " + label);
        await Press(Key.Z);
    }

    private async Task ChooseListEntry(Node scene, string label)
    {
        await HighlightListEntry(scene, label);
        await Press(Key.Enter);
    }

    private async Task HighlightListEntry(Node scene, string label)
    {
        var list = VisibleList(scene);
        for (int step = 0; Selected(list) != label && step < list.ItemCount; step++)
            await Press(Key.Down);
        Require(Selected(list) == label, "Developer menu entry missing: " + label);
    }

    private static string Selected(ItemList list) => list.GetItemText(list.GetSelectedItems()[0]);
    private static ItemList VisibleList(Node scene) => Find<ItemList>(scene).Single(list => list.IsVisibleInTree());
    private static IEnumerable<T> Find<T>(Node parent) where T : Node
    {
        foreach (var child in parent.GetChildren())
        {
            if (child is T node) yield return node;
            foreach (var descendant in Find<T>(child)) yield return descendant;
        }
    }

    private async Task<T> Scene<T>(Node? previous = null) where T : Node
    {
        for (int frame = 0; frame < 360; frame++)
        {
            await NextFrame();
            if (GetTree().CurrentScene is T scene && !ReferenceEquals(scene, previous)) return scene;
        }
        throw new InvalidOperationException("Scene not reached: " + typeof(T).Name);
    }

    private async Task Type(string text)
    {
        foreach (char character in text) await Press((Key)char.ToUpperInvariant(character), character);
    }

    private async Task Press(Key key, uint unicode = 0)
    {
        Tap(key, unicode);
        await NextFrame();
    }

    private static void Tap(Key key, uint unicode = 0)
    {
        KeyEvent(key, pressed: true, unicode);
        KeyEvent(key, pressed: false, unicode);
    }

    private static void KeyEvent(Key key, bool pressed, uint unicode = 0)
    {
        using var input = new InputEventKey { Keycode = key, PhysicalKeycode = key, Unicode = unicode, Pressed = pressed };
        Input.ParseInputEvent(input);
        Input.FlushBufferedEvents();
    }

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task Capture(string filename)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var frame = GetViewport().GetTexture().GetImage();
        Require(frame.SavePng(Path.Combine(_evidence, filename + ".png")) == Error.Ok,
            "Viewport capture failed: " + filename);
    }

    private string PersonalSaveHash() => Convert.ToHexString(SHA256.HashData(
        File.ReadAllBytes(Path.Combine(_personal.SaveDirectory, _personal.SaveSlot))));
    private static string PersistentState(TraversalSession session) => JsonSerializer.Serialize(session.CaptureGameSave());

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

#if DEBUG
using System.Security.Cryptography;
using Emerald.Application;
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
        var personal = GameLaunchStorage.Resolve(user, args);
        var root = new DirectoryInfo(Path.GetTempPath()).Parent;
        string? evidence = args.FirstOrDefault(a => a.StartsWith("--evidence-dir=", StringComparison.Ordinal))?[15..];
        if (mode is not ("write" or "read") || personal.DeveloperMode || personal.SaveSlot != "gamesave-v1.json" || root is null ||
            !root.Name.StartsWith("EmeraldTesting-", StringComparison.Ordinal) ||
            !string.Equals(personal.SaveDirectory, Path.Combine(root.FullName, "saves"), StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(personal.PreferencesDirectory, Path.Combine(root.FullName, "preferences"), StringComparison.OrdinalIgnoreCase) ||
            evidence is null || !Path.GetFullPath(evidence).StartsWith(root.FullName + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Developer unlock proof requires the private Godot launcher and the regular title.");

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
            Require(title.Snapshot.Phase == FrontendPhase.MainMenu && title.CanContinue, "Normal title and QA save required.");
            Require(title.DeveloperModeUnlocked == (_mode == "read"), "Title unlock did not match the existing preferences.");
            if (_mode == "write") await RejectAndCancelFromTitle(boot, title);

            await Press(Key.Enter);
            var field = await Scene<TraversalHost>();
            var personalSession = SessionOwner.Session!;
            await Press(Key.Enter);
            var menus = FieldMenus();
            Require(menus.Page == "Pause", "The normal Continue action did not open a playable field.");
            Require(menus.Snapshot.Entries.Contains(DeveloperText.DevOptions) == (_mode == "read"), "Pause visibility did not match the preferences.");

            if (_mode == "write")
            {
                await UnlockFromField(field);
                await OpenAndReturnFromScenario(field, personalSession);
            }
            else
            {
                await Capture("reloaded-pause");
            }

            Require(PersonalSaveHash() == _saveHash, "The personal save changed.");
            Require(PersonalPreferences.Load().DeveloperModeUnlocked, "Unlock did not survive reopening the store.");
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
        Require(!PersonalPreferences.Load().DeveloperModeUnlocked, "Wrong code unlocked Developer Mode.");
        await Capture("invalid-code");
        await Press(Key.Escape);
        Require(!feedback.IsVisibleInTree() && title.Snapshot.Phase == FrontendPhase.Options, "Escape did not cancel code entry.");
        await Press(Key.X);
        await Press(Key.Down);
    }

    private async Task UnlockFromField(TraversalHost field)
    {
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
        Require(!input.IsVisibleInTree() && PersonalPreferences.Load().DeveloperModeUnlocked, "Code was not accepted and persisted.");
        await Press(Key.X);
        var entries = FieldMenus().Snapshot.Entries.ToArray();
        Require(Array.IndexOf(entries, DeveloperText.DevOptions) == Array.IndexOf(entries, "OPTION") + 1,
            "DEV OPTIONS was not adjacent to OPTION after unlocking.");
        await Capture("unlocked-pause");
    }

    private async Task OpenAndReturnFromScenario(TraversalHost field, TraversalSession personalSession)
    {
        await ChooseFieldEntry(DeveloperText.DevOptions);
        Require(Selected(VisibleList(field)) == DeveloperText.Cancel, "Leaving personal play must default to Cancel.");
        await Capture("leave-confirmation");
        await Press(Key.Down);
        await Press(Key.Escape);
        Require(ReferenceEquals(SessionOwner.Session, personalSession) && FieldMenus().Page == "Pause", "Cancel replaced the active personal session.");

        await ChooseFieldEntry(DeveloperText.DevOptions);
        Require(Selected(VisibleList(field)) == DeveloperText.Cancel, "Reopening confirmation must reset the selection to Cancel.");
        await ChooseListEntry(field, DeveloperText.LeaveForScenarios);
        var selector = await Scene<BootHost>();
        await ChooseListEntry(selector, DeveloperScenario.All[0].Name);
        await ChooseListEntry(selector, DeveloperText.StartScenario);
        var scenario = await Scene<TraversalHost>();
        Require(SessionOwner.DeveloperScenario == DeveloperScenario.All[0] &&
            File.Exists(Path.Combine(_developer.SaveDirectory, DeveloperScenario.All[0].SaveSlot)) &&
            !new FrontendPreferencesStore001(_developer.PreferencesDirectory).Load().DeveloperModeUnlocked,
            "The scenario did not open with separate saves and preferences.");
        Require(PersonalSaveHash() == _saveHash, "Entering the scenario wrote to the personal save.");

        await Press(Key.Enter);
        await ChooseFieldEntry(DeveloperText.DevOptions);
        await ChooseListEntry(scenario, DeveloperText.Scenario);
        await ChooseListEntry(scenario, DeveloperText.SelectScenario);
        await ChooseListEntry(scenario, DeveloperText.LeaveScenario);
        selector = await Scene<BootHost>();
        await ChooseListEntry(selector, DeveloperText.ReturnToPersonalPlay);
        await Press(Key.Enter);
        await Scene<TraversalHost>();
        Require(SessionOwner.DeveloperScenario is null && SessionOwner.Session!.Snapshot.Map == personalSession.Snapshot.Map,
            "Continue after leaving the scenario did not reopen the personal campaign.");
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
        var list = VisibleList(scene);
        for (int step = 0; Selected(list) != label && step < list.ItemCount; step++) await Press(Key.Down);
        Require(Selected(list) == label, "Developer menu entry missing: " + label);
        await Press(Key.Enter);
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

    private async Task<T> Scene<T>() where T : Node
    {
        for (int frame = 0; frame < 360; frame++)
        {
            await NextFrame();
            if (GetTree().CurrentScene is T scene) return scene;
        }
        throw new InvalidOperationException("Scene not reached: " + typeof(T).Name);
    }

    private async Task Type(string text)
    {
        foreach (char character in text) await Press((Key)char.ToUpperInvariant(character), character);
    }

    private async Task Press(Key key, uint unicode = 0)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Unicode = unicode, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Unicode = unicode, Pressed = false });
        Input.FlushBufferedEvents();
        await NextFrame();
    }

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task Capture(string filename)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Require(GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_evidence, filename + ".png")) == Error.Ok,
            "Viewport capture failed: " + filename);
    }

    private string PersonalSaveHash() => Convert.ToHexString(SHA256.HashData(
        File.ReadAllBytes(Path.Combine(_personal.SaveDirectory, _personal.SaveSlot))));

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif

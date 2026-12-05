using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private bool _developerFieldProofStarted;

    private async void DriveDeveloperFieldProof()
    {
        if (_developerFieldProof is null or "mega" || _developerFieldProofStarted) return;
        _developerFieldProofStarted = true;
        try
        {
            if (_developerScenario is null || _evidence is null ||
                !Path.GetFileName(_saveDirectory).Equals("developer", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Expected the isolated developer scenario.");
            await WaitDeveloperFrame(() => _session.SaveBlockedReason is null, "scenario ready");
            if (_developerFieldProof == "battle") await VerifyDeveloperBattlePreset();
            else if (_developerFieldProof == "rematch") await VerifyDeveloperRematch();
            else await VerifyDeveloperEvolutionSave();

            GD.Print("DEVELOPER_MODE PASS " + _developerFieldProof);
            GetTree().Quit();
        }
        catch (Exception error) { Fail(error); }
    }

    private async Task VerifyDeveloperBattlePreset()
    {
        if (_developerScenario?.Id != DeveloperScenarioId.Battle || _session.Party.Active?.Pokemon.Species != SpeciesId.Ralts)
            throw new InvalidOperationException("Expected the prepared Ralts and singles scenario.");
        OpenDeveloperTool(2);
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => !_battleVisual003.Busy && _session.WildMenu?.Phase == "Actions", "select a move", 1500);
        TrainerProofKey(Key.Z);
        await CaptureDeveloperViewport("developer-battle-moves");
        TrainerProofKey(Key.Z);
        if (LastTurn003()?.Player is not { Executed: true, Move: MoveId.Hypnosis })
            throw new InvalidOperationException("The first prepared move did not execute: " +
                (_session.WildMenu?.Diagnostic ?? _session.WildMenu?.Snapshot.Message));
    }

    private async Task VerifyDeveloperRematch()
    {
        if (_developerScenario?.Id != DeveloperScenarioId.SurveyRematch || _session.Snapshot.Map != "MAP_SURVEY_CAMP")
            throw new InvalidOperationException("Expected the prepared Survey Camp scenario.");
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => _session.Events?.Choice is not null, "Noa offers the rematch");
        await CaptureDeveloperViewport("developer-rematch");
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => _session.Events?.TrainerBattles?.Request?.TrainerSymbol == "TRAINER_PROJECT_SURVEY_NOA_REMATCH",
            "start Noa's rematch");
    }

    private async Task VerifyDeveloperEvolutionSave()
    {
        if (_developerScenario?.Id != DeveloperScenarioId.Evolution)
            throw new InvalidOperationException("Expected the evolution scenario.");
        bool restoredProgress = _developerFieldProof == "read";
        var expectedSpecies = restoredProgress ? SpeciesId.Grovyle : SpeciesId.Treecko;
        int expectedLevel = restoredProgress ? 16 : 15;
        if (_session.Party.Active?.Pokemon.Species != expectedSpecies || _session.Party.Active?.Pokemon.Level != expectedLevel ||
            _session.Snapshot.Map != (restoredProgress ? "MAP_ROUTE102" : "MAP_PETALBURG_CITY") ||
            _session.GameState.Wallet.Money < 200_000 || _session.GameState.CampaignServices005?.Storage.Count < 1)
            throw new InvalidOperationException("The scenario did not load its expected saved state.");

        if (_developerFieldProof != "write") return;
        VerifyDeveloperFieldPreferences();
        uint personality = _session.Party.Active!.Personality;
        OpenDeveloperTool(3);
        await CaptureDeveloperViewport("developer-tools");
        TrainerProofKey(Key.Z);
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => _session.Evolution105 is not null, "open real evolution");
        await CaptureDeveloperViewport("developer-evolution");
        await WaitDeveloperFrame(() => !_session.EvolutionOwnsInput105, "finish real evolution", 1800);
        if (_session.Party.Active?.Pokemon.Species != SpeciesId.Grovyle || _session.Party.Active.Personality != personality)
            throw new InvalidOperationException("The candy did not commit the actual evolution by identity.");

        var destinations = _session.DeveloperDestinations();
        int route = destinations.ToList().FindIndex(destination => destination.Position.Map == "MAP_ROUTE102");
        if (route < 0) throw new InvalidOperationException("Route 102 is missing from the travel menu.");
        OpenDeveloperTool(4);
        for (int i = 0; i < route; i++) TrainerProofKey(Key.Down);
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => _session.Snapshot.Map == "MAP_ROUTE102" && _session.SaveBlockedReason is null,
            "travel through the integrated world");
        OpenDeveloperTool(2);
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => !_battleVisual003.Busy && _session.WildMenu?.Snapshot.Phase == "Actions",
            "open real battle", 1500);
        await CaptureDeveloperViewport("developer-battle");
        TrainerProofKey(Key.Down);
        TrainerProofKey(Key.Right);
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => _session.SaveBlockedReason is null && !_battleVisual003.Busy, "return from battle", 1200);
        OpenDeveloperTool(6);
        TrainerProofKey(Key.F10);
        if (_saveStore.Load(_saveSlot, _session).Candidate?.Party.Active?.Pokemon.Species != SpeciesId.Grovyle)
            throw new InvalidOperationException("The development save did not persist the evolution.");
    }

    private void VerifyDeveloperFieldPreferences()
    {
        var arguments = OS.GetCmdlineUserArgs();
        var profile = ProjectSettings.GlobalizePath("user://");
        var developer = GameLaunchStorage.Resolve(profile, arguments);
        var normal = GameLaunchStorage.Resolve(profile, arguments.Where(argument => argument != "--developer-mode").ToArray());
        var developerStore = new FrontendPreferencesStore001(developer.PreferencesDirectory);
        var normalStore = new FrontendPreferencesStore001(normal.PreferencesDirectory);
        byte[] ReadNormal() => System.IO.File.Exists(normalStore.Path) ? System.IO.File.ReadAllBytes(normalStore.Path) : [];
        var normalBefore = ReadNormal();
        var speed = _session.EffectiveOptions008.TextSpeed;

        TrainerProofKey(Key.Enter);
        var menu = _session.Events!.Menus001!;
        int remaining = menu.Snapshot.Entries.Count;
        while (remaining-- > 0 && menu.Snapshot.Entries[menu.Snapshot.Selection] != "OPTION") TrainerProofKey(Key.Down);
        TrainerProofKey(Key.Z);
        if (_fieldOptions008 is null) throw new InvalidOperationException("The ordinary field options did not open.");
        TrainerProofKey(Key.Right);
        TrainerProofKey(Key.X);
        TrainerProofKey(Key.X);
        if (developerStore.Load().EffectiveOptions.TextSpeed == speed || !normalBefore.SequenceEqual(ReadNormal()) || _productPause)
            throw new InvalidOperationException("The development options did not save in their own profile.");
    }

    private void OpenDeveloperTool(int index)
    {
        TrainerProofKey(Key.F10);
        if (_developerFieldMenu?.Visible != true) throw new InvalidOperationException("F10 did not open the development tools.");
        for (int i = 0; i < index; i++) TrainerProofKey(Key.Down);
        if (index == 3) return; // Capture the main tool menu before opening the candy targets.
        TrainerProofKey(Key.Z);
    }

    private async Task WaitDeveloperFrame(Func<bool> ready, string stage, int frames = 240)
    {
        for (int i = 0; i < frames; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (ready()) return;
            if (_battleVisual003.WaitingForConfirmation || _session.Evolution105?.WaitingForConfirmation == true ||
                (!_battleVisual003.Busy && _session.WildMenu?.Phase is "Message" or "Result"))
                TrainerProofKey(Key.Z);
        }
        throw new InvalidOperationException("Development playtest timed out: " + stage);
    }

    private async Task CaptureDeveloperViewport(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Directory.CreateDirectory(_evidence!);
        using var image = GetViewport().GetTexture().GetImage();
        if (image.SavePng(Path.Combine(_evidence!, name + ".png")) != Error.Ok)
            throw new IOException("No se pudo capturar el modo de desarrollo.");
    }
}

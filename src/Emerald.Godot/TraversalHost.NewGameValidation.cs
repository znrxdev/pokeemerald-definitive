using Godot;
using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using System.Security.Cryptography;
using System.Text.Json;
using File = System.IO.File;

public partial class TraversalHost
{
    private StoryReplay066? _newGamePath;
    private readonly List<object> _newGameObservations = [];
    private bool _newGameProbeStarted, _newGameSaved, _newGameEnding;
    private string? _newGameProbe;
    private string? _newGameInitialLoadedFingerprint;
    private uint? _newGamePid;
    private bool _typedStarterNickname;
    private static string LegalFingerprint(TraversalSession session)
    {
        var save = session.CaptureGameSave();
        var payload = new
        {
            save.World,
            save.Party,
            save.Inventory,
            save.Money,
            save.WorldRandom,
            identity = session.GameState.PlayerIdentity,
            campaign = session.CaptureCampaignState()
        };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload)));
    }

    private void DriveNewGameValidation(long tick)
    {
        if (_newGameProbe is null || _newGameEnding)
            return;
        if (!_normalCampaign || _evidence is null || !OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--save-dir=")))
            throw new InvalidOperationException("Validation needs ordinary menu and private output/save directories.");
        if (tick > 18000)
            throw new InvalidOperationException("Normal UI story control budget exceeded: " + JsonSerializer.Serialize(_session.Snapshot));
        if (!_newGameProbeStarted)
        {
            _newGameProbeStarted = true;
            _newGameObservations.Add(new
            {
                kind = "SessionPublished",
                world = _session.Snapshot,
                identity = _session.GameState.PlayerIdentity,
                origin = _session.GameState.IdentityOrigin,
                random = _session.GameState.RandomState,
                trace = _session.GameState.NewGameTrace,
                party = _session.Party.Snapshot()
            });
            if (_newGameProbe == "opening")
            {
                if (_session.Party.Count != 0 || _session.GameState.IdentityOrigin != PlayerIdentityOrigin001.NewGameBoundary || _session.Snapshot.Map != "MAP_INSIDE_OF_TRUCK")
                    throw new InvalidOperationException("Normal NewGame origin/party incorrect.");
            }
            else
            {
                if (_session.GameState.IdentityOrigin != PlayerIdentityOrigin001.RestoredV2 || !_session.IsCampaign)
                    throw new InvalidOperationException("Continue did not load a campaign V2.");
                _newGameInitialLoadedFingerprint = LegalFingerprint(_session);
            }
            _newGamePath = new((PlayerAvatar)_session.PlayerGender, rescue: true, battle: true, starter: OS.GetCmdlineUserArgs().Contains("--new-game-treecko") ? 0 : 2, nickname: OS.GetCmdlineUserArgs().Contains("--new-game-nickname"));
        }
        if (_newGameProbe == "opening")
        {
            Inject(null);
            if (_session.SaveBlockedReason is not null)
                return;
            if (_session.Party.Count != 0)
                throw new InvalidOperationException("A Pokemon appeared before the source starter event.");
            Capture("new-game-truck");
            FinishNewGameValidation();
            return;
        }
        if (_newGameProbe == "loaded-starter")
        {
            if (_session.Party.Count != 1 || _session.Party.Active?.OriginalTrainerId != _session.GameState.PlayerIdentity!.OriginalTrainerId)
                throw new InvalidOperationException("Starter duplicated or lost original trainer ownership.");
            if (_session.SaveBlockedReason is not null)
                return;
            if (!_newGameSaved)
            {
                _newGameSaved = true;
                ReloadPlaytestSave();
                if (LegalFingerprint(_session) != _newGameInitialLoadedFingerprint)
                    throw new InvalidOperationException("F9 changed the loaded state.");
                _newGameObservations.Add(new
                {
                    kind = "F9ReloadStable",
                    fingerprint = LegalFingerprint(_session)
                });
            }
            Capture("new-game-loaded-starter");
            FinishNewGameValidation();
            return;
        }
        if (_newGameProbe != "story")
            throw new ArgumentException("Unknown normal NewGame validation phase.");
        if (_newGamePath!.Complete(_session) && _session.SaveBlockedReason is null)
        {
            if (_session.Party.Count != 1 || _session.Party.Active?.OriginalTrainerId != _session.GameState.PlayerIdentity!.OriginalTrainerId)
                throw new InvalidOperationException("Source starter missing ownership or duplicated.");
            Capture("new-game-first-battle-return");
            FinishNewGameValidation();
            return;
        }
        if (_session.Events!.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal) || _session.Lifecycle?.Phase == "Blocked")
            throw new InvalidOperationException("Source scene failed: " + JsonSerializer.Serialize(_session.Events.Snapshot));
        var decision = _newGamePath.Decide(_session);
        // Drive held direction every physics tick, but key confirmations only on a bounded cadence.
        Inject(decision.Direction?.ToString());
        if (tick % 6 == 0)
        {
            if (decision.SourceAnswer is { } answer && _session.Events.Choice is { } choice)
            {
                TrainerProofKey(choice.Yes == answer ? Key.Z : Key.Down);
            }
            else if (decision.CancelNickname)
            {
                if (!OS.GetCmdlineUserArgs().Contains("--new-game-nickname"))
                    TrainerProofKey(Key.Escape);
                else if (!_typedStarterNickname)
                {
                    _typedStarterNickname = true;
                    foreach (char letter in "HOJA")
                    {
                        Input.ParseInputEvent(new InputEventKey { Keycode = (Key)letter, PhysicalKeycode = (Key)letter, Unicode = letter, Pressed = true });
                        Input.ParseInputEvent(new InputEventKey { Keycode = (Key)letter, PhysicalKeycode = (Key)letter, Pressed = false });
                    }
                    Input.FlushBufferedEvents();
                }
                else
                    TrainerProofKey(Key.Enter);
            }
            else if (decision.BattleCommand is { } command)
            {
                var view = _session.Events.StarterBattle!.Snapshot!;
                _newGameObservations.Add(new
                {
                    kind = "BattleCommand",
                    tick,
                    before = _session.GameState.RandomState,
                    party = _session.Party.Snapshot(),
                    view,
                    command
                });
                PressBattleCommand(command);
                if (_session.Party.Active is { } member && _newGamePid is null)
                {
                    _newGamePid = member.Personality;
                    Capture("new-game-starter-battle");
                }
            }
            else if (decision.Confirm || decision.Interact)
                TrainerProofKey(Key.Z);
        }
        if (tick % 30 == 0)
            _newGameObservations.Add(new
            {
                kind = "Story",
                tick,
                decision.Stage,
                world = _session.Snapshot,
                events = _session.Events.Snapshot.EventId,
                dialogue = _session.Events.Snapshot.Dialogue?.MessageId,
                partyCount = _session.Party.Count,
                random = _session.GameState.RandomState
            });
    }
    private async void FinishNewGameValidation()
    {
        _newGameEnding = true;
        Inject(null);
        try
        {
            if (_newGameProbe is "opening" or "story")
            {
                TrainerProofKey(Key.F5);
                if (!File.Exists(SaveFile))
                    throw new InvalidOperationException("F5 did not publish a save.");
            }
            _finishing = true;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Directory.CreateDirectory(_evidence!);
            using (var image = _viewport.GetTexture().GetImage())
                image.SavePng(Path.Combine(_evidence!, "new-game-final.png"));
            File.WriteAllText(Path.Combine(_evidence!, "new-game-result.json"), JsonSerializer.Serialize(new
            {
                status = "PASS",
                kind = "NORMAL_UI_PROGRAMMED_INPUTS_NOT_AUTONOMOUS_GAMEPLAY",
                phase = _newGameProbe,
                process = System.Environment.ProcessId,
                maxFps = Engine.MaxFps,
                identity = _session.GameState.PlayerIdentity,
                origin = _session.GameState.IdentityOrigin,
                state = _session.CaptureGameSave(),
                campaign = _session.CaptureCampaignState(),
                rng = _session.GameState.RandomState,
                daily = _session.GameState.DailyState002,
                partyOwners = _session.Party.Slots.Select(p => p?.OriginalTrainerId),
                television = _session.GameState.Television002,
                loadedFingerprint = _newGameInitialLoadedFingerprint,
                fingerprint = LegalFingerprint(_session),
                save = SaveFile,
                saveSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))),
                turns = _session.Events?.StarterBattle?.Turns,
                observations = _newGameObservations,
                inputEvents = _inputEvents
            }, new JsonSerializerOptions { WriteIndented = true }));
            WriteWorldFixes001();
            _sourceSounds005?.PrepareProcessShutdown005();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GD.Print("LEGAL_NEW_GAME001 PASS " + _newGameProbe);
            GetTree().Quit();
        }
        catch (Exception ex) { Fail(ex); }
    }
}

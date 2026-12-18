using Godot;
using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using System.Text.Json;
using System.Security.Cryptography;
using File = System.IO.File;

public partial class TraversalHost
{
    private string? _wildProbe;
    private StoryReplay? _wildOpening;
    private bool _wildRight, _wildFinishing, _wildSeen, _wildCaptured;
    private readonly List<object> _wildProof = [];
    private bool _wildProbeInitialized;
    private readonly PostRivalLabReplay _labReplay = new();
    private Route103Replay? _routePlan;
    private bool _rivalCaptured;

    private void DriveWildCampaignValidation(long tick)
    {
        if (_wildProbe is null || _wildFinishing)
            return;
        if (!_normalCampaign || _evidence is null)
            throw new InvalidOperationException("Wild validation requires normal frontend and private evidence.");
        if (tick > 80000)
            throw new InvalidOperationException("Wild control budget exceeded: " + JsonSerializer.Serialize(_session.Snapshot));
        if (!_wildProbeInitialized)
        {
            _wildProbeInitialized = true;
            _wildProof.Add(new
            {
                kind = "SessionPublished",
                _session.GameState.NewGameTrace,
                _session.GameState.PlayerIdentity,
                _session.GameState.RandomState,
                party = _session.Party.Snapshot(),
                _session.Snapshot
            });
        }
        if (_wildProbe == "loaded")
        {
            if (_session.SaveBlockedReason is not null)
            {
                Inject(null);
                return;
            }
            if (_session.GameState.IdentityOrigin != PlayerIdentityOrigin.RestoredV2 || _session.Party.Count == 0)
                throw new InvalidOperationException("Expected a disk campaign, without identity/party injection.");
            FinishWildValidation();
            return;
        }
        if (_wildProbe == "lab")
        {
            if (_labReplay.Complete(_session))
            {
                if (_session.GameState.Inventory.Count(ItemId.PokeBall) != 5 ||
                    _session.GameState.CampaignServices?.Acquisition?.Pokedex?.Obtained != true)
                    throw new InvalidOperationException("Missing laboratory rewards.");
                FinishWildValidation();
                return;
            }
            var step = _labReplay.Decide(_session);
            Inject(step.Direction?.ToString());
            if (tick % 6 == 0)
            {
                if (step.BattleCommand is { } move) PressBattleCommand(move);
                else if (step.Confirm || step.Interact) TrainerProofKey(Key.Z);
            }
            return;
        }
        if (_wildProbe == "route103")
        {
            DriveRoute103Controls(tick);
            return;
        }
        _wildOpening ??= new((PlayerAvatar)_session.PlayerGender, true, true, starter: 2);
        if (!_wildOpening.Complete(_session) && _session.WorldSnapshot.Vars.GetValueOrDefault("VAR_BIRCH_LAB_STATE") < 3)
        {
            var d = _wildOpening.Decide(_session);
            Inject(d.Direction?.ToString());
            if (tick % 6 == 0)
            {
                if (d.SourceAnswer is { } answer && _session.Events!.Choice is { } c)
                    TrainerProofKey(c.Yes == answer ? Key.Z : Key.Down);
                else if (d.CancelNickname)
                    TrainerProofKey(Key.Escape);
                else if (d.BattleCommand is { } command)
                    PressBattleCommand(command);
                else if (d.Confirm || d.Interact)
                    TrainerProofKey(Key.Z);
            }
            return;
        }
        if (_session.WildFailure is { } failure)
            throw new InvalidOperationException(failure);
        if (_session.WildMenu is { } menu)
        {
            Inject(null);
            _wildSeen = true;
            var view = menu.Snapshot;
            var results = _session.Signals.Count(s => s.Kind == "WildBattleReturned");
            bool run = results >= 1;
            if (!_wildCaptured)
            {
                Capture("ordinary-wild-battle");
                _wildCaptured = true;
            }
            if (tick % 6 != 0)
                return;
            var command = Route103Replay.ControlWild(view, run);
            _wildProof.Add(new
            {
                kind = "WildInput",
                tick,
                view,
                command,
                before = _session.GameState.RandomState
            });
            PressBattleCommand(command);
            return;
        }
        if (_wildSeen && _session.Signals.Count(s => s.Kind == "WildBattleReturned") >= 2 && _session.SaveBlockedReason is null)
        {
            Inject(null);
            FinishWildValidation();
            return;
        }
        if (_session.Events!.Snapshot.Dialogue is not null)
        {
            Inject(null);
            if (tick % 6 == 0)
                TrainerProofKey(Key.Z);
            return;
        }
        if (_session.Snapshot.Phase != "Idle" || _session.Events.IsActive || _session.Events.RequiresNeutralInput || _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput || _session.Lifecycle?.InputLocked == true)
        {
            Inject(null);
            return;
        }
        var s = _session.Snapshot;
        Facing? direction = s.Map switch
        {
            "MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB" => StoryReplay.Toward(_session, 6, 12),
            "MAP_LITTLEROOT_TOWN" => s.Y == 0 && s.X == 11 ? Facing.Up : StoryReplay.Toward(_session, 11, 0),
            "MAP_ROUTE101" => StoryReplay.Toward(_session, _wildRight ? 15 : 14, 12),
            _ => throw new NotSupportedException("Unexpected campaign map " + s.Map)
        };
        if (s.Map == "MAP_ROUTE101" && s.X == (_wildRight ? 15 : 14) && s.Y == 12)
        {
            _wildRight = !_wildRight;
            direction = _wildRight ? Facing.Right : Facing.Left;
        }
        Inject(direction?.ToString());
    }

    private void DriveRoute103Controls(long tick)
    {
        _routePlan ??= new((PlayerAvatar)_session.PlayerGender);
        if (_routePlan.Complete(_session))
        {
            FinishWildValidation();
            return;
        }
        if (_session.WildFailure is { } failure)
            throw new InvalidOperationException(failure);
        if (_session.Events!.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal) || _session.Lifecycle?.Phase == "Blocked")
            throw new InvalidOperationException("Campaign source failed: " + _session.Events.Snapshot.LastResult);
        var d = _routePlan.Decide(_session, _trainerMenu?.Snapshot);
        Inject(d.Direction?.ToString());
        if (tick % 300 == 0)
        {
            _wildProof.Add(new
            {
                kind = "CampaignProgress",
                tick,
                d.Stage,
                world = _session.Snapshot,
                party = _session.Party.Snapshot(),
                money = _session.GameState.Wallet.Money,
                rng = _session.GameState.RandomState
            });
            Directory.CreateDirectory(_evidence!);
            File.AppendAllText(Path.Combine(_evidence!, "progress.jsonl"), JsonSerializer.Serialize(new
            {
                tick,
                d.Stage,
                world = _session.Snapshot,
                party = _session.Party.Snapshot(),
                rng = _session.GameState.RandomState,
                whiteout = _session.Whiteout,
                trainerPhase = _session.Events.TrainerBattles?.Phase.ToString()
            }) + "\n");
            GD.Print("ROUTE103_PROGRESS " + tick + " " + d.Stage + " " + _session.Snapshot.Map + " L" + _session.Party.Active?.Pokemon.Level);
        }
        if (_trainerMenu?.Snapshot is { } rival && !_rivalCaptured)
        {
            _rivalCaptured = true;
            Capture("source-route103-rival");
        }
        if (tick % 6 != 0)
            return;
        if (d.SourceAnswer is { } answer && _session.Events.Choice is { } choice)
            TrainerProofKey(choice.Yes == answer ? Key.Z : Key.Down);
        else if (d.CancelNickname)
            TrainerProofKey(Key.Escape);
        else if (d.BattleCommand is { } command)
        {
            _wildProof.Add(new
            {
                kind = _session.WildMenu is not null ? "WildInput" : _trainerMenu?.Snapshot is not null ? "RivalInput" : "StarterInput",
                tick,
                view = _session.WildMenu?.Snapshot ?? _trainerMenu?.Snapshot ?? _session.Events.StarterBattle?.Snapshot,
                command,
                before = _session.GameState.RandomState
            });
            PressBattleCommand(command);
        }
        else if (d.Confirm || d.Interact)
            TrainerProofKey(Key.Z);
    }

    private async void FinishWildValidation()
    {
        _wildFinishing = true;
        Inject(null);
        try
        {
            string? loadedFingerprint = _wildProbe == "loaded" ? CampaignFingerprint(_session) : null;
            if (loadedFingerprint is not null)
            {
                ReloadPlaytestSave();
                if (CampaignFingerprint(_session) != loadedFingerprint)
                    throw new InvalidOperationException("F9 changed the state restored by Continue.");
            }
            else
            {
                TrainerProofKey(Key.F5);
                var saved = _saveStore.Load(_saveSlot, _session);
                if (!saved.Success || saved.Candidate is not { } candidate)
                    throw new InvalidOperationException(saved.Reason);
                if (CampaignFingerprint(candidate) != CampaignFingerprint(_session))
                    throw new InvalidOperationException("The saved campaign does not match the completed playtest.");
                if (_wildProbe == "route103" && (!_rivalCaptured || !_routePlan!.Complete(candidate)))
                    throw new InvalidOperationException("The rival victory did not persist.");
            }
            _finishing = true;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Directory.CreateDirectory(_evidence!);
            using (var image = _viewport.GetTexture().GetImage())
                image.SavePng(Path.Combine(_evidence!, "wild-final.png"));
            var timeline = _session.CaptureCampaignTimeline();
            var clock = timeline.Clock;
            // Keep the verifier's local clock reading alongside the full indexed scene.
            var campaign = new
            {
                timeline.RngContract,
                timeline.Scene,
                Clock = new LocalClockReading(clock.Configured, (int)((clock.AbsoluteSeconds % 86400 + 86400) % 86400 / 60)),
                timeline.PcItems,
                timeline.PartyOriginalTrainerIds
            };
            File.WriteAllText(Path.Combine(_evidence!, "wild-result.json"), JsonSerializer.Serialize(new
            {
                status = "PASS",
                kind = "NORMAL_UI_DIRECTED_INPUTS_NOT_AUTONOMOUS",
                phase = _wildProbe,
                process = System.Environment.ProcessId,
                maxFps = Engine.MaxFps,
                identity = _session.GameState.PlayerIdentity,
                state = _session.CaptureGameSave(),
                campaign,
                clock,
                rng = _session.GameState.RandomState,
                loadedFingerprint,
                fingerprint = CampaignFingerprint(_session),
                save = SaveFile,
                saveSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))),
                encounters = _session.WildObservations,
                lastActions = _session.LastWildResults,
                signals = _session.Signals,
                trainerRequest = _session.Events?.TrainerBattles?.Request,
                trainerGeneration = _session.Events?.TrainerBattles?.GenerationTrace,
                trainerPhase = _session.Events?.TrainerBattles?.Phase.ToString(),
                trainerParty = _session.Events?.TrainerBattles?.ActiveSession?.TrainerParty.Snapshot(),
                whiteout = _session.Whiteout,
                observations = _wildProof,
                inputEvents = _inputEvents
            }, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print("WILD_CAMPAIGN001 PASS " + _wildProbe);
            GetTree().Quit();
        }
        catch (Exception ex) { Fail(ex); }
    }
}

#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private BattleTransition? _surfEncounterTransition;
    private CampaignBattleSnapshot? _surfEncounterEntry;
    private string? _surfEncounterInputSha;
    private bool _surfEncounterSaved;

    private void DriveSurfEncounterProof()
    {
        var view = _session.Snapshot;
        var events = _session.Events!;
        bool press = _route102ProofFrames % 8 == 0;
        if (!_session.IsSurfing || view.Map != "MAP_ROUTE102" || view.Y != 2 || view.X is not (40 or 41))
            throw new InvalidOperationException("The prepared encounter proof must stay in the Route 102 pond.");
        _surfEncounterInputSha ??= ProfileProofSaveHash();

        if (_route102ProofMode == "surf-encounter-read")
        {
            Inject(null);
            if (_session.SaveBlockedReason is null) FinishSurfEncounterProof(read: true);
            return;
        }

        if (_session.WildMenu is { } battle)
        {
            Inject(null);
            var raw = battle.Snapshot;
            _surfEncounterEntry ??= raw;
            if (_session.SaveBlockedReason is null || raw.Terrain != CampaignBattleTerrain.Pond)
                throw new InvalidOperationException("A pond encounter must own input, save and its native terrain.");
            var visual = _battleVisual.Sample;
            if (visual.Event?.Kind == BattleVisualKind.Transition)
            {
                _surfEncounterTransition = visual.Transition;
                if (visual.Tick >= 60) CaptureSurf("surf-world-transition");
            }
            if (!press) return;
            if (_battleVisual.Busy)
            {
                if (_battleVisual.WaitingForConfirmation) TrainerProofKey(Key.Z);
                return;
            }
            if (raw.Phase == "Actions" && !battle.Results.Any(result => result.Turn is not null))
            {
                if (!_surfProofFrames.Contains("surf-battle-actions"))
                {
                    CaptureSurf("surf-battle-actions");
                    return;
                }
                TrainerProofKey(Key.Z);
                return;
            }
            if (raw.Phase == "Moves")
            {
                int damageSlot = Enumerable.Range(0, raw.Moves.Count).First(i => raw.Moves[i].Pp > 0 &&
                    (_route102ProofMode == "surf-attack" ? raw.Moves[i].Id == MoveId.Surf : MoveCatalog.Get(raw.Moves[i].Id).Power > 0));
                TrainerProofKey(raw.MoveSelection == damageSlot ? Key.Z :
                    BattleMenuGrid.Toward(raw.MoveSelection, damageSlot) switch
                    {
                        CampaignBattleCommand.Up => Key.Up, CampaignBattleCommand.Down => Key.Down,
                        CampaignBattleCommand.Left => Key.Left, _ => Key.Right
                    });
                return;
            }
            if (raw.Phase == "Actions" && raw.ActionSelection != 3)
                TrainerProofKey(raw.ActionSelection < 2 ? Key.Down : Key.Right);
            else TrainerProofKey(Key.Z);
            return;
        }

        if (_battleVisual.Busy || _session.WildRequiresNeutralInput || events.RequiresNeutralInput ||
            _session.Lifecycle?.InputLocked == true || view.RemainingTicks != 0)
        { Inject(null); return; }
        if (_surfEncounterEntry is null)
        {
            Inject((view.X == 41 ? Facing.Left : Facing.Right).ToString());
            return;
        }

        Inject(null);
        if (_surfEncounterSaved)
        {
            if (_sourceSave == SourceSavePhase.Closed && _session.SaveBlockedReason is null)
                FinishSurfEncounterProof(read: false);
            return;
        }
        if (!press) return;
        if (events.Menus is { IsOpen: true } menu)
        {
            var pause = menu.Snapshot;
            int slot = Array.IndexOf(pause.Entries.ToArray(), "SAVE");
            if (pause.Page != "Pause" || slot < 0)
                throw new InvalidOperationException("The normal pause menu must expose SAVE.");
            TrainerProofKey(pause.Selection == slot ? Key.Z : pause.Selection < slot ? Key.Down : Key.Up);
            return;
        }
        switch (_sourceSave)
        {
            case SourceSavePhase.Closed:
                if (_session.SaveBlockedReason is not null) break;
                if (!_surfProofFrames.Contains("surf-field-return"))
                {
                    CaptureSurf("surf-field-return");
                    break;
                }
                TrainerProofKey(Key.Enter);
                break;
            case SourceSavePhase.Confirm:
            case SourceSavePhase.Overwrite: TrainerProofKey(Key.Z); break;
            case SourceSavePhase.Success:
                CaptureSurf("surf-source-save");
                if (_sourceSounds?.CuesBusy == true) break;
                _surfEncounterSaved = true;
                TrainerProofKey(Key.Z);
                break;
            case SourceSavePhase.Writing: break;
            default: throw new InvalidOperationException("Unexpected Surf save phase " + _sourceSave);
        }
    }

    private void FinishSurfEncounterProof(bool read)
    {
        var result = _session.LastWildResults;
        var encounter = _session.WildObservations.LastOrDefault(row => row.Result.Status == WildStepStatus.Encountered);
        var world = _session.Snapshot;
        if (!read && (encounter is null || _surfEncounterTransition is not (BattleTransition.Wave or BattleTransition.Ripple)
            || !result.Any(row => row.Turn is not null) || !result.Any(row => row.Escape is { Success: true })
            || !_surfProofFrames.Contains("surf-world-transition") || !_surfProofFrames.Contains("surf-source-save")
            || (world.Map, world.X, world.Y) != (encounter.Map, encounter.X, encounter.Y)))
            throw new InvalidOperationException("The Surf encounter must play a turn, run and save at its original water cell.");
        if (read && (_session.WildObservations.Count != 0 || result.Count != 0 || ProfileProofSaveHash() != _surfEncounterInputSha))
            throw new InvalidOperationException("Loading the stable water cell initiated another encounter or changed the save.");
        if (_session.SourceMapMusic != "MUS_SURF")
            throw new InvalidOperationException("World did not resume Surf music.");
        var path = Path.Combine(_evidence!, "surf-encounter002.json");
        using var output = System.IO.File.Open(path, FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            Status = "PASS_DIRECTED_PREPARED_SURF", Read = read, Process = System.Environment.ProcessId,
            CappedFps = Engine.MaxFps, world.Map, world.X, world.Y, world.Elevation, _session.IsSurfing,
            _session.SourceMapMusic, _session.GameState.PlayerIdentity, _session.GameState.RandomState,
            Party = _session.Party.Snapshot(), Fingerprint = PersistentFingerprint(_session),
            InputSHA256 = _surfEncounterInputSha, SaveSHA256 = ProfileProofSaveHash(),
            Transition = _surfEncounterTransition?.ToString(), Entry = _surfEncounterEntry, Encounter = encounter,
            CompletedChecks = _session.WildObservations.Count,
            ImmunityChecks = _session.WildObservations.Count(row => row.Result.Status == WildStepStatus.Immunity),
            Actions = result, Captures = _surfProofFrames.Order().ToArray()
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("SURF_ENCOUNTER002 PASS " + _route102ProofMode);
        FinishPokedexProcess();
    }
}
#endif

#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private bool _ownerCaptureRecorded101;
    private object? _surfResolutionInitial002;
    private readonly List<string> _surfResolutionPhases002 = [];
    private readonly List<object> _surfDefeatReactionBoundaries002 = [];
    private readonly HashSet<(long Sequence, int Tick)> _surfDefeatReactionSamples002 = [];
    private int _surfResolutionCaptureWait002;

    private object SurfResolutionState002() => new
    {
        _session.GameState.PlayerIdentity, _session.GameState.RandomState,
        Party = _session.Party.Snapshot(), Bag = _session.GameState.Inventory.StackSnapshot008(),
        Money = _session.GameState.Wallet.Money, _session.Respawn,
        Acquisition = _session.GameState.CampaignServices005!.Acquisition006!.Capture(),
        Storage = _session.GameState.CampaignServices005.Storage.Snapshot()
    };

    private void DriveSurfResolutionProof002()
    {
        var events = _session.Events!;
        var world = _session.Snapshot;
        bool press = _route102ProofFrames % 8 == 0;
        bool read = _route102ProofMode == "surf-resolution-read";
        bool land = _route102ProofMode == "land-defeat";
        bool defeat = land || _route102ProofMode == "surf-defeat";
        _surfEncounterInputSha002 ??= ProfileProofSaveHash002();
        _surfResolutionInitial002 ??= SurfResolutionState002();
        Inject(null);
        if (_surfResolutionCaptureWait002 > 0) { _surfResolutionCaptureWait002--; return; }
        if (read)
        {
            if (_session.SaveBlockedReason is null) FinishSurfResolutionProof002(read: true);
            return;
        }

        if (_session.WildMenu is { } battle)
        {
            var raw = battle.Snapshot;
            _surfEncounterEntry002 ??= raw;
            if (raw.Terrain002 != (land ? CampaignBattleTerrain002.Grass : CampaignBattleTerrain002.Pond) ||
                _session.SaveBlockedReason is null)
                throw new InvalidOperationException("Battle must own input and preserve the encounter terrain.");
            if (!_surfResolutionPhases002.Contains(raw.Phase))
            {
                _surfResolutionPhases002.Add(raw.Phase);
                if (raw.Phase is "Bag" or "CaptureDex" or "CaptureNameQuestion" or "Forced")
                    CaptureSurf002("surf-resolution-" + raw.Phase);
            }
            var visual = _battleVisual003.Sample;
            if (defeat && visual.Knockout002 is { } reactions)
                foreach (var reaction in reactions)
                {
                    bool boundary = land ? reaction.Tick is 66 or 106 or 119 or 120 or 130 or 131 or 132
                        : reaction.Tick is 66 or 116 or 125 or 126 or 146 or 147 or 148;
                    if (reaction.Reaction.Actor != 1 || !boundary)
                        continue;
                    if (!_surfDefeatReactionSamples002.Add((reaction.Reaction.Sequence, reaction.Tick)))
                        continue;
                    _surfDefeatReactionBoundaries002.Add(new
                    {
                        reaction.Reaction.Sequence, reaction.Reaction.Species, reaction.Reaction.Family, reaction.Tick,
                        Frame = reaction.Reaction.GraphicFrameAt(reaction.Tick),
                        GraphicEnded = reaction.Reaction.GraphicEndedAt(reaction.Tick),
                        Matrix = reaction.Reaction.AffineAt(reaction.Tick),
                        Pose = reaction.Reaction.WaitCompleteTick is null ? (SourceKnockoutReaction002.Pose?)null
                            : reaction.Reaction.At(reaction.Tick),
                        WaitActive = visual.Event?.WaitForKnockout002 == reaction.Reaction.Sequence,
                        RandomState = _session.GameState.RandomState
                    });
                }
            if (visual.Event?.Kind == BattleVisualKind003.Transition)
            {
                _surfEncounterTransition002 = visual.Transition;
                if (visual.Tick >= 60) CaptureSurf002("surf-resolution-transition");
            }
            if (visual.Event?.Capture006 is { } capture)
            {
                var frame = capture.Frames[Math.Min(visual.Tick, capture.Frames.Count - 1)];
                string phase = frame.Phase;
                if (!_ownerCaptureRecorded101 && phase == "Captured" &&
                    OS.GetCmdlineUserArgs().Contains("--owner-capture101"))
                {
                    _ownerCaptureRecorded101 = true;
                    CaptureOwnerFrame101("capture-ball-centered", frame);
                    return;
                }
                if (phase is "Throw" or "Bounce" or "NextShake" or "Caught")
                    CaptureSurf002("surf-resolution-capture-" + phase);
            }
            if (visual.Event?.Kind == BattleVisualKind003.Faint && visual.Tick >= 16)
                CaptureSurf002("surf-resolution-faint-" + raw.PlayerIdentity003);
            if (_battleVisual003.Busy)
            {
                if (press && _battleVisual003.WaitingForConfirmation) TrainerProofKey(Key.Z);
                return;
            }
            string stableFrame = "surf-resolution-source-" + raw.Phase;
            if (raw.Phase is "CaptureDex" or "CaptureNameQuestion" or "CapturePlacement" or "Forced" &&
                !_surfProofFrames002.Contains(stableFrame))
            {
                CaptureSurf002(stableFrame);
                _surfResolutionCaptureWait002 = 2;
                return;
            }
            if (!press) return;
            if (raw.Phase is "Actions" or "LockedMove")
            {
                bool fight = defeat;
                int action = fight ? 0 : 1;
                TrainerProofKey(raw.ActionSelection == action ? Key.Z :
                    SurfProofNavigation002(raw.ActionSelection, action));
                return;
            }
            if (raw.Phase == "Moves")
            {
                int slot = Enumerable.Range(0, raw.Moves.Count).First(index => raw.Moves[index].Pp > 0 &&
                    (land ? raw.Moves[index].Id == MoveId.Leer : raw.Moves[index].Id != MoveId.Surf));
                TrainerProofKey(raw.MoveSelection == slot ? Key.Z : SurfProofNavigation002(raw.MoveSelection, slot));
                return;
            }
            if (raw.Phase == "Bag")
            {
                var bag = raw.Bag005 ?? throw new InvalidOperationException("Source Battle Bag missing.");
                if (bag.Page == "BattleBagAction")
                {
                    if (bag.Entries[bag.Selection] != "USE")
                        throw new InvalidOperationException("The actual Poké Ball must expose USE.");
                    TrainerProofKey(Key.Z);
                }
                else if (bag.Pocket != 1) TrainerProofKey(Key.Right);
                else
                {
                    int slot = Array.FindIndex(bag.Items.ToArray(), item => item.Id == ItemId.PokeBall);
                    if (slot < 0) throw new InvalidOperationException("The original story balls were exhausted.");
                    TrainerProofKey(bag.BagSelection == slot ? Key.Z : bag.BagSelection < slot ? Key.Down : Key.Up);
                }
                return;
            }
            if (raw.Phase == "Forced")
            {
                var party = raw.Party005 ?? throw new InvalidOperationException("The forced source Party menu is missing.");
                if (party.Page == "Party")
                {
                    int target = party.Party.ToList().FindIndex(member => member.Hp > 0);
                    if (target < 0) throw new InvalidOperationException("Forced switch has no usable member.");
                    TrainerProofKey(party.PartySelection == target ? Key.Z : Key.Down);
                }
                else TrainerProofKey(Key.Z);
                return;
            }
            if (raw.Phase is "CaptureNameQuestion" or "CapturePlacement" or "Learn") TrainerProofKey(Key.X);
            else TrainerProofKey(Key.Z);
            return;
        }

        if (_battleVisual003.Busy)
        {
            if (press && _battleVisual003.WaitingForConfirmation) TrainerProofKey(Key.Z);
            return;
        }
        if (events.Snapshot.Dialogue is not null || events.Choice is not null)
        {
            if (press) TrainerProofKey(Key.Z);
            return;
        }
        if (events.IsActive || events.RequiresNeutralInput || _session.RecoveryOwnsInput ||
            _session.WildRequiresNeutralInput || _session.Lifecycle?.InputLocked == true ||
            _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput || world.RemainingTicks > 0)
            return;
        if (_surfEncounterEntry002 is null)
        {
            if (land)
            {
                if (_session.IsSurfing002 || world is not { Map: "MAP_ROUTE102", Y: 5, X: 38 or 39 })
                    throw new InvalidOperationException("The land proof left its two source grass tiles.");
                Inject((world.X == 39 ? Facing.Left : Facing.Right).ToString());
                return;
            }
            if (!_session.IsSurfing002 || world is not { Map: "MAP_ROUTE102", Y: 2, X: 40 or 41 })
                throw new InvalidOperationException("Prepared water entry has left its ordinary source pond.");
            Inject((world.X == 41 ? Facing.Left : Facing.Right).ToString());
            return;
        }
        if (_surfEncounterSaved002)
        {
            if (_sourceSave008 == SourceSavePhase.Closed && _session.SaveBlockedReason is null)
                FinishSurfResolutionProof002(read: false);
            return;
        }
        if (!press) return;
        if (events.Menus001 is { IsOpen: true } menu)
        {
            var pause = menu.Snapshot;
            int slot = Array.IndexOf(pause.Entries.ToArray(), "SAVE");
            if (pause.Page != "Pause" || slot < 0) throw new InvalidOperationException("Normal pause SAVE unavailable.");
            TrainerProofKey(pause.Selection == slot ? Key.Z : pause.Selection < slot ? Key.Down : Key.Up);
            return;
        }
        switch (_sourceSave008)
        {
            case SourceSavePhase.Closed:
                CaptureSurf002("surf-resolution-field-return");
                TrainerProofKey(Key.Enter);
                break;
            case SourceSavePhase.Success:
                CaptureSurf002("surf-resolution-saved");
                if (_sourceSounds005?.CuesBusy005 == true) break;
                _surfEncounterSaved002 = true;
                TrainerProofKey(Key.Z);
                break;
            case SourceSavePhase.Error: throw new InvalidOperationException("Water resolution save failed.");
            case SourceSavePhase.Writing: break;
            default: TrainerProofKey(Key.Z); break;
        }
    }

    private static Key SurfProofNavigation002(int from, int to) => BattleMenuGrid001.Toward(from, to) switch
    {
        CampaignBattleCommand.Up => Key.Up, CampaignBattleCommand.Down => Key.Down,
        CampaignBattleCommand.Left => Key.Left, _ => Key.Right
    };

    private void FinishSurfResolutionProof002(bool read)
    {
        var results = _session.LastWildResults;
        bool land = _route102ProofMode == "land-defeat";
        bool defeat = land || _route102ProofMode == "surf-defeat";
        if (!read && (defeat ? _session.Whiteout is not { Phase: "Completed" } || _session.IsSurfing002 :
            !results.Any(row => row.Capture is { Success: true }) || !_session.IsSurfing002))
            throw new InvalidOperationException("Expected a real capture or complete shared whiteout.");
        if (read && (results.Count != 0 || _session.WildObservations.Count != 0 ||
                     ProfileProofSaveHash002() != _surfEncounterInputSha002))
            throw new InvalidOperationException("A stable load changed water resolution state.");
        var world = _session.Snapshot;
        using var output = System.IO.File.Open(Path.Combine(_evidence!, "surf-resolution002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            Status = land ? "PASS_DIRECTED_PREPARED_LAND" : "PASS_DIRECTED_PREPARED_SURF",
            Read = read, Mode = _route102ProofMode,
            Process = System.Environment.ProcessId, CappedFps = Engine.MaxFps,
            world.Map, world.X, world.Y, world.Elevation, _session.IsSurfing002, _session.SourceMapMusic005,
            Initial = _surfResolutionInitial002, Final = SurfResolutionState002(),
            Fingerprint = PersistentFingerprint(_session), InputSHA256 = _surfEncounterInputSha002,
            SaveSHA256 = ProfileProofSaveHash002(), _session.Whiteout,
            Encounter = _session.WildObservations.LastOrDefault(row => row.Result.Status == WildStepStatus.Encountered),
            Transition = _surfEncounterTransition002?.ToString(), Entry = _surfEncounterEntry002,
            Phases = _surfResolutionPhases002, Actions = results, Captures = _surfProofFrames002.Order().ToArray(),
            CryEvents = _cries001?.Receipts001, SurvivorReactionBoundaries = _surfDefeatReactionBoundaries002,
            OwnerSamples101 = _ownerFrames101
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("SURF_RESOLUTION002 PASS " + _route102ProofMode);
        FinishPokedexProcess002();
    }
}
#endif

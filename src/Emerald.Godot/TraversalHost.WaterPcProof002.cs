#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private const uint WaterCaughtPid002 = 68608314;
    private int _waterPcPhase002, _waterPcWait002;
    private bool _waterPcSaved002;
    private string? _waterPcIdentity002, _waterPcInputHash002;
    private uint _waterPcDepositPid002;
    private object? _waterPcInitial002;
    private Sfc32State? _waterPcStationRandom002;
    private readonly HashSet<int> _waterPcSummaryPages002 = [];

    private bool WaterPcPhoto002(string label)
    {
        if (_surfProofFrames002.Contains(label)) return false;
        CaptureSurf002(label);
        _waterPcWait002 = 2;
        return true;
    }

    private void DriveWaterPcProof002()
    {
        var events = _session.Events!;
        var world = _session.Snapshot;
        var services = _session.GameState.CampaignServices005!;
        _waterPcInputHash002 ??= ProfileProofSaveHash002();
        _waterPcInitial002 ??= SurfResolutionState002();
        Inject(null);
        if (_waterPcWait002 > 0) { _waterPcWait002--; return; }
        if (_route102ProofMode == "surf-pc-read")
        {
            if (_session.SaveBlockedReason is null) FinishWaterPcProof002(read: true);
            return;
        }
        _waterPcIdentity002 ??= PcIdentity002(services.Storage.Snapshot().Members
            .Single(row => row.Member.Personality == WaterCaughtPid002).Member);
        if (_waterPcDepositPid002 == 0) _waterPcDepositPid002 = _session.Party.Slots[5]!.Personality;
        bool press = _route102ProofFrames % 8 == 0;
        if (_waterPcStationRandom002 is { } stable && stable != _session.GameState.RandomState)
            throw new InvalidDataException("The PC, Summary or Pokédex consumed the shared RNG.");
        if (_battleVisual003.Busy)
        {
            if (press && _battleVisual003.WaitingForConfirmation) TrainerProofKey(Key.Z);
            return;
        }
        if (_session.WildMenu is { } wild)
        {
            if (press)
            {
                var raw = wild.Snapshot;
                TrainerProofKey(raw.Phase == "Actions" && raw.ActionSelection != 3
                    ? raw.ActionSelection < 2 ? Key.Down : Key.Right : Key.Z);
            }
            return;
        }
        if (events.Menus001 is { IsOpen: true } menu)
        {
            if (_servicesOverlay001?.PcScreenBusy005 == true || _pcConfirmAfterMosaic005 is not null) return;
            if (!press) return;
            if (_waterPcPhase002 is 1 or 3)
            {
                _waterPcStationRandom002 ??= _session.GameState.RandomState;
                if (_sharedPcOperation002 > 0) { _waterPcPhase002++; return; }
                DriveSharedPcMenu002(menu);
            }
            else if (_waterPcPhase002 is 2 or 4 or 6 or 8) CloseWaterPcMenu002(menu);
            else if (_waterPcPhase002 == 5) DriveWaterSummary002(menu);
            else if (_waterPcPhase002 == 7) DriveWaterDex002(menu);
            else if (_waterPcPhase002 == 9) ChooseWaterPauseEntry002(menu, "SAVE");
            return;
        }
        if (events.Snapshot.Dialogue is not null)
        { if (press) TrainerProofKey(Key.Z); return; }
        if (events.IsActive || events.RequiresNeutralInput || _session.WildRequiresNeutralInput ||
            _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput ||
            _session.Lifecycle?.InputLocked == true || world.RemainingTicks != 0) return;
        if (_waterPcPhase002 == 0)
        {
            if (_session.IsSurfing002)
            {
                if (world.Map != "MAP_ROUTE102" || world.Y != 2 || world.X is not (40 or 41))
                    throw new InvalidOperationException("Expected the saved water capture cell.");
                Inject("Left");
                return;
            }
            if (world is { Map: "MAP_OLDALE_TOWN_POKEMON_CENTER_1F", X: 10, Y: 2 })
            {
                if (world.Facing != Emerald.World.Facing.Up) { Inject("Up"); return; }
                _waterPcPhase002 = 1;
                _sharedPcStage002 = 2;
                _sharedPcOperation002 = 0;
                _sharedPcSecond002 = _waterPcDepositPid002;
                if (press) TrainerProofKey(Key.Z);
                return;
            }
            var direction = world.Map switch
            {
                "MAP_ROUTE102" => world.X == _session.Catalogue.Find(world.Map)!.Width - 1 && world.Y == 10
                    ? Emerald.World.Facing.Right : StoryReplay066.Toward(_session, _session.Catalogue.Find(world.Map)!.Width - 1, 10),
                "MAP_OLDALE_TOWN" => StoryReplay066.Toward(_session, 6, 16),
                "MAP_OLDALE_TOWN_POKEMON_CENTER_1F" => StoryReplay066.Toward(_session, 10, 2),
                _ => throw new InvalidOperationException("Unexpected water-to-PC map " + world.Map)
            };
            Inject(direction?.ToString());
            return;
        }
        if (_waterPcPhase002 is 1 or 3)
        { if (press) TrainerProofKey(Key.Z); return; }
        if (_waterPcPhase002 == 2)
        {
            _waterPcPhase002 = 3;
            _sharedPcStage002 = 6;
            _sharedPcOperation002 = 0;
            _sharedPcFirst002 = WaterCaughtPid002;
            _sharedPcCloseStorage002 = false;
            return;
        }
        if (_waterPcPhase002 is 4 or 6 or 8) { _waterPcPhase002++; return; }
        if (_waterPcPhase002 is 5 or 7)
        { if (press) TrainerProofKey(Key.Enter); return; }
        if (_waterPcSaved002)
        {
            if (_sourceSave008 == SourceSavePhase.Closed && _session.SaveBlockedReason is null)
                FinishWaterPcProof002(read: false);
            return;
        }
        if (!press) return;
        switch (_sourceSave008)
        {
            case SourceSavePhase.Closed: TrainerProofKey(Key.Enter); break;
            case SourceSavePhase.Success:
                if (_sourceSounds005?.CuesBusy005 == true) break;
                _waterPcSaved002 = true;
                TrainerProofKey(Key.Z);
                break;
            case SourceSavePhase.Error: throw new InvalidOperationException("Water PC save failed.");
            case SourceSavePhase.Writing: break;
            default: TrainerProofKey(Key.Z); break;
        }
    }

    private void ChooseWaterPauseEntry002(CampaignMenuSession001 menu, string entry)
    {
        var view = menu.Snapshot;
        int target = Array.IndexOf(view.Entries.ToArray(), entry);
        if (view.Page != "Pause" || target < 0) throw new InvalidDataException("Expected source pause entry " + entry);
        TrainerProofKey(view.Selection == target ? Key.Z : view.Selection < target ? Key.Down : Key.Up);
    }

    private void CloseWaterPcMenu002(CampaignMenuSession001 menu)
    {
        if (menu.Snapshot.Storage?.ExitPrompt is { } prompt)
        {
            bool yes = !prompt.ContinueQuestion;
            TrainerProofKey(prompt.Yes == yes ? Key.Z : yes ? Key.Up : Key.Down);
        }
        else TrainerProofKey(Key.X);
    }

    private void DriveWaterSummary002(CampaignMenuSession001 menu)
    {
        var view = menu.Snapshot;
        if (view.Page == "Pause") ChooseWaterPauseEntry002(menu, "POKéMON");
        else if (view.Page == "Party")
        {
            int target = Array.FindIndex(view.Party.ToArray(), mon => mon.Personality == WaterCaughtPid002);
            if (target < 0) throw new InvalidDataException("The caught Marill was not withdrawn into the actual party.");
            TrainerProofKey(view.PartySelection == target ? Key.Z : Key.Down);
        }
        else if (view.Page == "PartyAction")
            TrainerProofKey(view.Entries[view.Selection] == "SUMMARY" ? Key.Z : Key.Down);
        else if (view.Summary is { } summary)
        {
            if (summary.Member.Personality != WaterCaughtPid002) throw new InvalidDataException("Summary has the wrong owner.");
            _waterPcSummaryPages002.Add(summary.Page);
            if (WaterPcPhoto002("water-pc-summary-" + summary.Page)) return;
            if (summary.Page < 3) TrainerProofKey(Key.Right);
            else _waterPcPhase002 = 6;
        }
        else throw new InvalidOperationException("Unexpected source Summary page " + view.Page);
    }

    private void DriveWaterDex002(CampaignMenuSession001 menu)
    {
        var view = menu.Snapshot;
        if (view.PokedexFieldTransition002 is not null) return;
        if (view.Page == "Pause") { ChooseWaterPauseEntry002(menu, "POKéDEX"); return; }
        var dex = view.Pokedex ?? throw new InvalidDataException("Original Pokédex missing.");
        if (dex.Page == PokedexPage002.List)
        {
            int target = Array.FindIndex(dex.Rows.ToArray(), row => row.SpeciesId == 183);
            if (target < 0) throw new InvalidDataException("Marill absent from source Pokédex.");
            TrainerProofKey(dex.Selection == target ? Key.Z : dex.Selection < target ? Key.Down : Key.Up);
        }
        else if (dex.Page == PokedexPage002.Info)
        {
            if (dex.Info is not { SpeciesId: 183, Caught: true, Name: "Marill" })
                throw new InvalidDataException("Pokédex did not use the actual captured history.");
            WaterPcPhoto002("water-pc-pokedex-marill");
            _waterPcPhase002 = 8;
        }
        else throw new InvalidOperationException("Unexpected source Pokédex page " + dex.Page);
    }

    private void FinishWaterPcProof002(bool read)
    {
        var caught = _session.Party.Slots.SingleOrDefault(mon => mon?.Personality == WaterCaughtPid002);
        if (caught is null || _session.Party.Count != 6 || _session.GameState.CampaignServices005!.Storage.Count != 1 ||
            _session.IsSurfing002 || _session.Snapshot.Map != "MAP_OLDALE_TOWN_POKEMON_CENTER_1F")
            throw new InvalidDataException("The actual capture/PC roundtrip did not settle.");
        if (!read && (PcIdentity002(caught) != _waterPcIdentity002 || !_waterPcSummaryPages002.SetEquals(new[] { 0, 1, 2, 3 }) ||
            !_surfProofFrames002.Contains("water-pc-pokedex-marill")))
            throw new InvalidDataException("Missing identity, Summary or Pokédex verification.");
        if (read && ProfileProofSaveHash002() != _waterPcInputHash002) throw new InvalidDataException("Read changed save bytes.");
        using var output = System.IO.File.Open(Path.Combine(_evidence!, "water-pc002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            Status = "PASS_DIRECTED_PREPARED_FULL_PARTY", Read = read, Process = System.Environment.ProcessId,
            CappedFps = Engine.MaxFps, Initial = _waterPcInitial002, Final = SurfResolutionState002(),
            World = _session.WorldSnapshot.Position, Fingerprint = PersistentFingerprint(_session),
            InputSHA256 = _waterPcInputHash002, SaveSHA256 = ProfileProofSaveHash002(),
            CapturedIdentity = PcIdentity002(caught), PcRng = _waterPcStationRandom002,
            PcOperations = _sharedPcReceipts002, SummaryPages = _waterPcSummaryPages002.Order().ToArray(),
            Captures = _surfProofFrames002.Order().ToArray(), WildEncountersOnJourney = _session.WildObservations.Count,
            OriginalCaptureVerifiedInPriorProcess = true, AutonomousGameplay = "NOT_TESTED"
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("WATER_PC002 PASS " + _route102ProofMode);
        FinishPokedexProcess002();
    }
}
#endif

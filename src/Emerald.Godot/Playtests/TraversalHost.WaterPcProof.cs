#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private const uint WaterCaughtPid = 68608314;
    private int _waterPcPhase, _waterPcWait;
    private bool _waterPcSaved;
    private string? _waterPcIdentity, _waterPcInputHash;
    private uint _waterPcDepositPid;
    private object? _waterPcInitial;
    private Sfc32State? _waterPcStationRandom;
    private readonly HashSet<int> _waterPcSummaryPages = [];

    private bool WaterPcPhoto(string label)
    {
        if (_surfProofFrames.Contains(label)) return false;
        CaptureSurf(label);
        _waterPcWait = 2;
        return true;
    }

    private void DriveWaterPcProof()
    {
        var events = _session.Events!;
        var world = _session.Snapshot;
        var services = _session.GameState.CampaignServices!;
        _waterPcInputHash ??= ProfileProofSaveHash();
        _waterPcInitial ??= SurfResolutionState();
        Inject(null);
        if (_waterPcWait > 0) { _waterPcWait--; return; }
        if (_route102ProofMode == "surf-pc-read")
        {
            if (_session.SaveBlockedReason is null) FinishWaterPcProof(read: true);
            return;
        }
        _waterPcIdentity ??= PcIdentity(services.Storage.Snapshot().Members
            .Single(row => row.Member.Personality == WaterCaughtPid).Member);
        if (_waterPcDepositPid == 0) _waterPcDepositPid = _session.Party.Slots[5]!.Personality;
        bool press = _route102ProofFrames % 8 == 0;
        if (_waterPcStationRandom is { } stable && stable != _session.GameState.RandomState)
            throw new InvalidDataException("The PC, Summary or Pokédex consumed the shared RNG.");
        if (_battleVisual.Busy)
        {
            if (press && _battleVisual.WaitingForConfirmation) TrainerProofKey(Key.Z);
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
        if (events.Menus is { IsOpen: true } menu)
        {
            if (_servicesOverlay?.PcScreenBusy == true || _pcConfirmAfterMosaic is not null) return;
            if (!press) return;
            if (_waterPcPhase is 1 or 3)
            {
                _waterPcStationRandom ??= _session.GameState.RandomState;
                if (_sharedPcOperation > 0) { _waterPcPhase++; return; }
                DriveSharedPcMenu(menu);
            }
            else if (_waterPcPhase is 2 or 4 or 6 or 8) CloseWaterPcMenu(menu);
            else if (_waterPcPhase == 5) DriveWaterSummary(menu);
            else if (_waterPcPhase == 7) DriveWaterDex(menu);
            else if (_waterPcPhase == 9) ChooseWaterPauseEntry(menu, "SAVE");
            return;
        }
        if (events.Snapshot.Dialogue is not null)
        { if (press) TrainerProofKey(Key.Z); return; }
        if (events.IsActive || events.RequiresNeutralInput || _session.WildRequiresNeutralInput ||
            _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput ||
            _session.Lifecycle?.InputLocked == true || world.RemainingTicks != 0) return;
        if (_waterPcPhase == 0)
        {
            if (_session.IsSurfing)
            {
                if (world.Map != "MAP_ROUTE102" || world.Y != 2 || world.X is not (40 or 41))
                    throw new InvalidOperationException("Expected the saved water capture cell.");
                Inject("Left");
                return;
            }
            if (world is { Map: "MAP_OLDALE_TOWN_POKEMON_CENTER_1F", X: 10, Y: 2 })
            {
                if (world.Facing != Emerald.World.Facing.Up) { Inject("Up"); return; }
                _waterPcPhase = 1;
                _sharedPcStage = 2;
                _sharedPcOperation = 0;
                _sharedPcSecond = _waterPcDepositPid;
                if (press) TrainerProofKey(Key.Z);
                return;
            }
            var direction = world.Map switch
            {
                "MAP_ROUTE102" => world.X == _session.Catalogue.Find(world.Map)!.Width - 1 && world.Y == 10
                    ? Emerald.World.Facing.Right : StoryReplay.Toward(_session, _session.Catalogue.Find(world.Map)!.Width - 1, 10),
                "MAP_OLDALE_TOWN" => StoryReplay.Toward(_session, 6, 16),
                "MAP_OLDALE_TOWN_POKEMON_CENTER_1F" => StoryReplay.Toward(_session, 10, 2),
                _ => throw new InvalidOperationException("Unexpected water-to-PC map " + world.Map)
            };
            Inject(direction?.ToString());
            return;
        }
        if (_waterPcPhase is 1 or 3)
        { if (press) TrainerProofKey(Key.Z); return; }
        if (_waterPcPhase == 2)
        {
            _waterPcPhase = 3;
            _sharedPcStage = 6;
            _sharedPcOperation = 0;
            _sharedPcFirst = WaterCaughtPid;
            _sharedPcCloseStorage = false;
            return;
        }
        if (_waterPcPhase is 4 or 6 or 8) { _waterPcPhase++; return; }
        if (_waterPcPhase is 5 or 7)
        { if (press) TrainerProofKey(Key.Enter); return; }
        if (_waterPcSaved)
        {
            if (_sourceSave == SourceSavePhase.Closed && _session.SaveBlockedReason is null)
                FinishWaterPcProof(read: false);
            return;
        }
        if (!press) return;
        switch (_sourceSave)
        {
            case SourceSavePhase.Closed: TrainerProofKey(Key.Enter); break;
            case SourceSavePhase.Success:
                if (_sourceSounds?.CuesBusy == true) break;
                _waterPcSaved = true;
                TrainerProofKey(Key.Z);
                break;
            case SourceSavePhase.Error: throw new InvalidOperationException("Water PC save failed.");
            case SourceSavePhase.Writing: break;
            default: TrainerProofKey(Key.Z); break;
        }
    }

    private void ChooseWaterPauseEntry(CampaignMenuSession menu, string entry)
    {
        var view = menu.Snapshot;
        int target = Array.IndexOf(view.Entries.ToArray(), entry);
        if (view.Page != "Pause" || target < 0) throw new InvalidDataException("Expected source pause entry " + entry);
        TrainerProofKey(view.Selection == target ? Key.Z : view.Selection < target ? Key.Down : Key.Up);
    }

    private void CloseWaterPcMenu(CampaignMenuSession menu)
    {
        if (menu.Snapshot.Storage?.ExitPrompt is { } prompt)
        {
            bool yes = !prompt.ContinueQuestion;
            TrainerProofKey(prompt.Yes == yes ? Key.Z : yes ? Key.Up : Key.Down);
        }
        else TrainerProofKey(Key.X);
    }

    private void DriveWaterSummary(CampaignMenuSession menu)
    {
        var view = menu.Snapshot;
        if (view.Page == "Pause") ChooseWaterPauseEntry(menu, "POKéMON");
        else if (view.Page == "Party")
        {
            int target = Array.FindIndex(view.Party.ToArray(), mon => mon.Personality == WaterCaughtPid);
            if (target < 0) throw new InvalidDataException("The caught Marill was not withdrawn into the actual party.");
            TrainerProofKey(view.PartySelection == target ? Key.Z : Key.Down);
        }
        else if (view.Page == "PartyAction")
            TrainerProofKey(view.Entries[view.Selection] == "SUMMARY" ? Key.Z : Key.Down);
        else if (view.Summary is { } summary)
        {
            if (summary.Member.Personality != WaterCaughtPid) throw new InvalidDataException("Summary has the wrong owner.");
            _waterPcSummaryPages.Add(summary.Page);
            if (WaterPcPhoto("water-pc-summary-" + summary.Page)) return;
            if (summary.Page < 3) TrainerProofKey(Key.Right);
            else _waterPcPhase = 6;
        }
        else throw new InvalidOperationException("Unexpected source Summary page " + view.Page);
    }

    private void DriveWaterDex(CampaignMenuSession menu)
    {
        var view = menu.Snapshot;
        if (view.PokedexFieldTransition is not null) return;
        if (view.Page == "Pause") { ChooseWaterPauseEntry(menu, "POKéDEX"); return; }
        var dex = view.Pokedex ?? throw new InvalidDataException("Original Pokédex missing.");
        if (dex.Page == PokedexPage.List)
        {
            int target = Array.FindIndex(dex.Rows.ToArray(), row => row.SpeciesId == 183);
            if (target < 0) throw new InvalidDataException("Marill absent from source Pokédex.");
            TrainerProofKey(dex.Selection == target ? Key.Z : dex.Selection < target ? Key.Down : Key.Up);
        }
        else if (dex.Page == PokedexPage.Info)
        {
            if (dex.Info is not { SpeciesId: 183, Caught: true, Name: "Marill" })
                throw new InvalidDataException("Pokédex did not use the actual captured history.");
            WaterPcPhoto("water-pc-pokedex-marill");
            _waterPcPhase = 8;
        }
        else throw new InvalidOperationException("Unexpected source Pokédex page " + dex.Page);
    }

    private void FinishWaterPcProof(bool read)
    {
        var caught = _session.Party.Slots.SingleOrDefault(mon => mon?.Personality == WaterCaughtPid);
        if (caught is null || _session.Party.Count != 6 || _session.GameState.CampaignServices!.Storage.Count != 1 ||
            _session.IsSurfing || _session.Snapshot.Map != "MAP_OLDALE_TOWN_POKEMON_CENTER_1F")
            throw new InvalidDataException("The actual capture/PC roundtrip did not settle.");
        if (!read && (PcIdentity(caught) != _waterPcIdentity || !_waterPcSummaryPages.SetEquals(new[] { 0, 1, 2, 3 }) ||
            !_surfProofFrames.Contains("water-pc-pokedex-marill")))
            throw new InvalidDataException("Missing identity, Summary or Pokédex verification.");
        if (read && ProfileProofSaveHash() != _waterPcInputHash) throw new InvalidDataException("Read changed save bytes.");
        using var output = System.IO.File.Open(Path.Combine(_evidence!, "water-pc002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            Status = "PASS_DIRECTED_PREPARED_FULL_PARTY", Read = read, Process = System.Environment.ProcessId,
            CappedFps = Engine.MaxFps, Initial = _waterPcInitial, Final = SurfResolutionState(),
            World = _session.WorldSnapshot.Position, Fingerprint = PersistentFingerprint(_session),
            InputSHA256 = _waterPcInputHash, SaveSHA256 = ProfileProofSaveHash(),
            CapturedIdentity = PcIdentity(caught), PcRng = _waterPcStationRandom,
            PcOperations = _sharedPcReceipts, SummaryPages = _waterPcSummaryPages.Order().ToArray(),
            Captures = _surfProofFrames.Order().ToArray(), WildEncountersOnJourney = _session.WildObservations.Count,
            OriginalCaptureVerifiedInPriorProcess = true, AutonomousGameplay = "NOT_TESTED"
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("WATER_PC002 PASS " + _route102ProofMode);
        FinishPokedexProcess();
    }
}
#endif

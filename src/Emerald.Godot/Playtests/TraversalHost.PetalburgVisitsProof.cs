#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private sealed record PetalburgVisit(string Map, string Script, int? X = null, int? Y = null,
        string? DefeatFlag = null, Facing? RequiredFacing = null, bool StepTrigger = false);
    private static readonly PetalburgVisit[] PetalburgVisits =
    [
        new("MAP_PETALBURG_CITY_HOUSE1", "PetalburgCity_House1_EventScript_Man"),
        new("MAP_PETALBURG_CITY_HOUSE1", "PetalburgCity_House1_EventScript_Woman"),
        new("MAP_PETALBURG_CITY_HOUSE2", "PetalburgCity_House2_EventScript_Woman"),
        new("MAP_PETALBURG_CITY_HOUSE2", "PetalburgCity_House2_EventScript_SchoolKid"),
        new("MAP_PETALBURG_CITY_MART", "PetalburgCity_Mart_EventScript_Man"),
        new("MAP_PETALBURG_CITY_MART", "PetalburgCity_Mart_EventScript_Boy"),
        new("MAP_PETALBURG_CITY_MART", "PetalburgCity_Mart_EventScript_Woman"),
        new("MAP_PETALBURG_CITY_POKEMON_CENTER_1F", "PetalburgCity_PokemonCenter_1F_EventScript_FatMan"),
        new("MAP_PETALBURG_CITY_POKEMON_CENTER_1F", "PetalburgCity_PokemonCenter_1F_EventScript_Youngster"),
        new("MAP_PETALBURG_CITY_POKEMON_CENTER_1F", "PetalburgCity_PokemonCenter_1F_EventScript_Woman"),
        new("MAP_PETALBURG_CITY", "PetalburgCity_EventScript_Gentleman")
    ];
    private static readonly PetalburgVisit[] PetalburgExteriorVisits =
    [
        new("MAP_PETALBURG_CITY", "PetalburgCity_EventScript_WallysMom"),
        new("MAP_PETALBURG_CITY", "PetalburgCity_EventScript_Boy"),
        new("MAP_PETALBURG_CITY", "PetalburgCity_EventScript_ShowGymToPlayer2", 8, 12, StepTrigger: true)
    ];
    private static readonly PetalburgVisit[] PetalburgExteriorPostVisits =
    [
        new("MAP_PETALBURG_CITY", "PetalburgCity_EventScript_GymBoy"),
        new("MAP_PETALBURG_CITY", "PetalburgCity_EventScript_GymSign", 17, 10),
        new("MAP_PETALBURG_CITY", "PetalburgCity_EventScript_CitySign", 17, 16),
        new("MAP_PETALBURG_CITY", "PetalburgCity_EventScript_WallyHouseSign", 8, 9),
        new("MAP_PETALBURG_CITY", "Common_EventScript_ShowPokemonCenterSign", 21, 16, RequiredFacing: Facing.Up),
        new("MAP_PETALBURG_CITY", "Common_EventScript_ShowPokemonCenterSign", 22, 16, RequiredFacing: Facing.Up),
        new("MAP_PETALBURG_CITY", "Common_EventScript_ShowPokemartSign", 26, 12, RequiredFacing: Facing.Up),
        new("MAP_PETALBURG_CITY", "Common_EventScript_ShowPokemartSign", 27, 12, RequiredFacing: Facing.Up)
    ];
    private static readonly PetalburgVisit[] Route102Visits =
    [
        new("MAP_ROUTE102", "Route102_EventScript_LittleBoy"),
        new("MAP_ROUTE102", "Route102_EventScript_Boy"),
        new("MAP_ROUTE102", "Route102_EventScript_RouteSignOldale", 40, 9),
        new("MAP_ROUTE102", "Route102_EventScript_RouteSignPetalburg", 17, 2),
        new("MAP_ROUTE102", "Route102_EventScript_Calvin", DefeatFlag: "FLAG_NATIVE_BIT_1598"),
        new("MAP_ROUTE102", "Route102_EventScript_Rick", DefeatFlag: "FLAG_NATIVE_BIT_1895"),
        new("MAP_ROUTE102", "Route102_EventScript_Allen", DefeatFlag: "FLAG_NATIVE_BIT_1613"),
        new("MAP_ROUTE102", "Route102_EventScript_Tiana", DefeatFlag: "FLAG_NATIVE_BIT_1883")
    ];
    private static readonly PetalburgVisit[] Route102ItemVisits =
        [new("MAP_ROUTE102", "Common_EventScript_FindItem")];
    private static readonly PetalburgVisit[] FurnitureVisits =
    [
        new("MAP_PETALBURG_CITY_HOUSE2", "EventScript_PictureBookShelf", 1, 1),
        new("MAP_PETALBURG_CITY_HOUSE2", "EventScript_BookShelf", 8, 1),
        new("MAP_PETALBURG_CITY_HOUSE2", "EventScript_BookShelf", 9, 1)
    ];
    private static readonly PetalburgVisit[] TelevisionVisits =
    [
        new("MAP_PETALBURG_CITY_WALLYS_HOUSE", "EventScript_TV", 2, 1, RequiredFacing: Facing.Up),
        new("MAP_PETALBURG_CITY_WALLYS_HOUSE", "EventScript_TV", 2, 1, RequiredFacing: Facing.Up)
    ];
    private static readonly PetalburgVisit[] CityFurnitureVisits =
    [
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 3, 1),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 4, 1),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 5, 1),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 6, 1),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 7, 1),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 8, 1),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 9, 1),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 6, 4),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 7, 4),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 7, 5),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 10, 5),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 6, 6),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 7, 6),
        new("MAP_PETALBURG_CITY_MART", "EventScript_ShopShelf", 10, 6),
        new("MAP_PETALBURG_CITY_POKEMON_CENTER_1F", "EventScript_PokemonCenterBookShelf", 2, 1),
        new("MAP_PETALBURG_CITY_POKEMON_CENTER_1F", "EventScript_PokemonCenterBookShelf", 3, 1),
        new("MAP_PETALBURG_CITY_POKEMON_CENTER_1F", "EventScript_PC", 10, 1, RequiredFacing: Facing.Up),
        new("MAP_PETALBURG_CITY_POKEMON_CENTER_1F", "EventScript_RegionMap", 12, 1, RequiredFacing: Facing.Up)
    ];
    private static readonly PetalburgVisit[] GymVisits =
    [
        new("MAP_PETALBURG_CITY_GYM", "PetalburgCity_Gym_EventScript_LeftGymStatue", 1, 110, RequiredFacing: Facing.Up),
        new("MAP_PETALBURG_CITY_GYM", "PetalburgCity_Gym_EventScript_RightGymStatue", 7, 110, RequiredFacing: Facing.Up),
        new("MAP_PETALBURG_CITY_GYM", "PetalburgCity_Gym_EventScript_SpeedRoomDoor", 1, 105),
        new("MAP_PETALBURG_CITY_GYM", "PetalburgCity_Gym_EventScript_AccuracyRoomDoor", 7, 105)
    ];
    private bool GymVisitScope => _route102ProofMode is "petalburg-gym-visits" or "petalburg-gym-visits-read";
    private bool Route102ItemScope => _route102ProofMode is "route102-item" or "route102-item-read";
    private bool Route102VisitScope => Route102ItemScope || _route102ProofMode?.StartsWith("route102-visits", StringComparison.Ordinal) == true;
    private PetalburgVisit[]? _petalburgExteriorBranchVisits;
    private PetalburgVisit[] ExteriorBranchVisits()
    {
        if (_petalburgExteriorBranchVisits is not null) return _petalburgExteriorBranchVisits;
        string? value = OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith("--petalburg-guide-row002=", StringComparison.Ordinal))?.Split('=',2)[1];
        int row = value is null ? 2 : int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        if (row is < 0 or > 3) throw new InvalidDataException("Unreviewed gym guide branch.");
        return _petalburgExteriorBranchVisits = [.. PetalburgExteriorVisits.Select(target => target.StepTrigger
            ? target with { Script = "PetalburgCity_EventScript_ShowGymToPlayer" + row, Y = 10 + row } : target)];
    }
    private PetalburgVisit[] CurrentVisits => _route102ProofMode switch
    {
        "petalburg-exterior" or "petalburg-exterior-read" => ExteriorBranchVisits(),
        "petalburg-exterior-post" or "petalburg-exterior-post-read" => PetalburgExteriorPostVisits,
        "petalburg-gym-visits" or "petalburg-gym-visits-read" => GymVisits,
        "petalburg-furniture" or "petalburg-furniture-read" => FurnitureVisits,
        "petalburg-tv" or "petalburg-tv-read" => TelevisionVisits,
        "petalburg-furniture-all" or "petalburg-furniture-all-read" => CityFurnitureVisits,
        "route102-item" or "route102-item-read" => Route102ItemVisits,
        "route102-visits" or "route102-visits-read" => Route102Visits,
        _ => PetalburgVisits
    };
    private bool _route102VisitBattle;
    private Emerald.Core.Sfc32State? _visitRandomBeforeInteraction;
    private int _petalburgVisitIndex, _petalburgVisitWait;
    private bool _petalburgVisitStarted, _petalburgVisitsSaved;
    private object? _petalburgVisitsInitial;
    private string? _petalburgVisitsInputHash;
    private readonly List<object> _petalburgVisitReceipts = [];
    private readonly Dictionary<string, object> _petalburgVisitTexts = [];
    private readonly Dictionary<string, object> _petalburgVisitWidgets = [];
    private readonly HashSet<(int Visit, string Page)> _petalburgVisitPhotos = [];
    private readonly HashSet<string> _petalburgVisitAncillary = [];

    private void DrivePetalburgVisitsProof()
    {
        var events = _session.Events!;
        var world = _session.Snapshot;
        bool press = _route102ProofFrames % 8 == 0;
        _petalburgVisitsInputHash ??= ProfileProofSaveHash();
        _petalburgVisitsInitial ??= SurfResolutionState();
        Inject(null);
        if (_petalburgVisitWait > 0) { _petalburgVisitWait--; return; }
        if (_route102ProofMode is "petalburg-visits-read" or "route102-visits-read" or "route102-item-read" or
            "petalburg-gym-visits-read" or "petalburg-furniture-read" or "petalburg-tv-read" or
            "petalburg-exterior-read" or "petalburg-exterior-post-read" or "petalburg-furniture-all-read")
        {
            if (_session.SaveBlockedReason is null) FinishPetalburgVisitsProof(read: true);
            return;
        }
        if (Route102VisitScope)
        {
            if (events.IsActive && !_petalburgVisitStarted && Route102Visits.Any(target =>
                    target.Script == events.Snapshot.EventId && target.DefeatFlag is { } flag &&
                    !_session.WorldSnapshot.Flags.Contains(flag)))
                _route102VisitBattle = true;
            if (_route102VisitBattle && !events.IsActive && !_battleVisual.Busy && !_session.RecoveryOwnsInput)
                _route102VisitBattle = false;
            if (_route102VisitBattle || _session.WildOwnsInput || _battleVisual.Busy)
            { DrivePetalburgProof(); return; }
        }
        else if (_session.WildOwnsInput || _trainerMenu?.Snapshot is not null)
            throw new InvalidOperationException("The Petalburg visit must stay in the accepted city.");
        if (events.IsActive && events.Snapshot.EventId == "EventScript_SprayWoreOff")
        {
            if (events.Snapshot.Dialogue is { TextComplete: true } expired)
                _petalburgVisitAncillary.Add(expired.MessageId);
            if (press)
                TrainerProofKey(events.Choice is { Yes: true } ? Key.Down : Key.Z);
            return;
        }
        if (!_petalburgVisitStarted && _petalburgVisitIndex < CurrentVisits.Length &&
            CurrentVisits[_petalburgVisitIndex] is { StepTrigger: true } stepVisit &&
            events.IsActive && events.Snapshot.EventId == stepVisit.Script)
            _petalburgVisitStarted = true;
        if (_petalburgVisitStarted && events.FieldRegionMap is { } region)
        {
            if (CurrentVisits[_petalburgVisitIndex].Script != "EventScript_RegionMap")
                throw new InvalidOperationException("Unexpected region map during visit.");
            if (region.Phase == "Ready")
            {
                if (_petalburgVisitWidgets.TryAdd("RegionMap", region))
                { Capture("visit-" + _petalburgVisitIndex + "-region-map"); _petalburgVisitWait = 2; return; }
                if (press) TrainerProofKey(Key.X);
            }
            return;
        }
        if (_petalburgVisitStarted && events.Menus is { IsOpen: true } pc &&
            CurrentVisits[_petalburgVisitIndex].Script == "EventScript_PC")
        {
            if (pc.Snapshot.Page == "PCMain")
            {
                if (_petalburgVisitWidgets.TryAdd("PCMain", pc.Snapshot))
                { Capture("visit-" + _petalburgVisitIndex + "-pc-main"); _petalburgVisitWait = 2; return; }
                if (press) TrainerProofKey(Key.X);
            }
            else if (press) TrainerProofKey(Key.Z);
            return;
        }
        if (events.Snapshot.Dialogue is { } text)
        {
            if (!_petalburgVisitStarted || events.Snapshot.EventId != CurrentVisits[_petalburgVisitIndex].Script)
                throw new InvalidOperationException("Unexpected event during an ordinary NPC visit " + events.Snapshot.EventId);
            if (text.TextComplete)
            {
                string key = text.MessageId + ":" + text.Page;
                _petalburgVisitTexts.TryAdd(key, new { text.MessageId, text.Page, text.PageCount, text.VisibleText,
                    Random = _session.GameState.RandomState });
                if (_petalburgVisitPhotos.Add((_petalburgVisitIndex, key)))
                {
                    Capture("visit-" + _petalburgVisitIndex + "-" + text.MessageId + "-" + text.Page);
                    _petalburgVisitWait = 2;
                    return;
                }
            }
            if (press) TrainerProofKey(Key.Z);
            return;
        }
        if (events.IsActive || events.RequiresNeutralInput || _session.Lifecycle?.InputLocked == true ||
            _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput ||
            _session.WildRequiresNeutralInput || _session.RecoveryOwnsInput || world.RemainingTicks > 0)
            return;
        if (_petalburgVisitStarted)
        {
            if (events.Snapshot.LastResult != "EventCompleted" || _session.SaveBlockedReason is not null)
                throw new InvalidOperationException("NPC did not return stable control " + events.Snapshot.LastResult);
            _petalburgVisitReceipts.Add(new
            {
                Target = CurrentVisits[_petalburgVisitIndex], World = _session.WorldSnapshot.Position,
                Facing = world.Facing.ToString(),
                Texts = _petalburgVisitTexts.Values.ToArray(), Widgets = new Dictionary<string,object>(_petalburgVisitWidgets),
                Actors = _session.Actors,
                events.Snapshot.LockCount, events.Snapshot.ReleaseCount,
                _session.GameState.RandomState, SaveBlockedReason = _session.SaveBlockedReason,
                RandomBeforeInteraction = _visitRandomBeforeInteraction,
                Variables = _session.WorldSnapshot.Vars
            });
            _petalburgVisitTexts.Clear();
            _petalburgVisitWidgets.Clear();
            _petalburgVisitStarted = false;
            _petalburgVisitIndex++;
            return;
        }
        if (_petalburgVisitIndex == CurrentVisits.Length)
        {
            DrivePetalburgVisitsSave(press);
            return;
        }
        var target = CurrentVisits[_petalburgVisitIndex];
        var map = _session.Catalogue.Find(world.Map)!;
        IReadOnlySet<(int X,int Y)>? avoid = _route102ProofMode?.StartsWith("petalburg-exterior", StringComparison.Ordinal) == true
            ? map.CoordEvents.Where(e => _session.WorldSnapshot.Vars.GetValueOrDefault(e.Variable) == e.Value &&
                !(target.StepTrigger && e.Script == target.Script))
                .Select(e => (e.X,e.Y)).ToHashSet() : null;
        if (world.Map != target.Map)
        {
            if (Route102VisitScope && world.Map == "MAP_PETALBURG_CITY")
            {
                Inject(world is { X: 29, Y: 16 } ? Facing.Right.ToString() : StoryReplay.Toward(_session, 29, 16)?.ToString());
                return;
            }
            string destination = world.Map == "MAP_PETALBURG_CITY" ? target.Map : "MAP_PETALBURG_CITY";
            var door = map.Warps.FirstOrDefault(warp => warp.DestinationMap == destination)
                ?? throw new InvalidOperationException("Missing original city entrance " + destination);
            Inject(StoryReplay.Toward(_session, door.X, door.Y)?.ToString());
            return;
        }
        int targetX, targetY;
        if (target.X is { } signX && target.Y is { } signY)
        {
            targetX = signX; targetY = signY;
        }
        else
        {
            var definition = map.Objects.Single(obj =>
            {
                using var raw = JsonDocument.Parse(obj.RawJson);
                return raw.RootElement.TryGetProperty("script", out var script) && script.GetString() == target.Script;
            });
            var actor = _session.Actors.Single(actor => actor.LocalId == definition.LocalId && !actor.IsInvisible);
            targetX = actor.X; targetY = actor.Y;
        }
        if (target.StepTrigger)
        {
            _visitRandomBeforeInteraction = _session.GameState.RandomState;
            Inject(StoryReplay.Toward(_session, targetX, targetY, avoid)?.ToString());
            return;
        }
        foreach (var side in new[] { Facing.Down, Facing.Left, Facing.Right, Facing.Up }
                     .OrderBy(side => Math.Abs(world.X - (targetX + (side == Facing.Left ? -1 : side == Facing.Right ? 1 : 0))) +
                                      Math.Abs(world.Y - (targetY + (side == Facing.Up ? -1 : side == Facing.Down ? 1 : 0)))))
        {
            Facing face = TerrainRules.Opposite(side);
            if (target.RequiredFacing is { } required && required != face) continue;
            int x = targetX + (side == Facing.Left ? -1 : side == Facing.Right ? 1 : 0);
            int y = targetY + (side == Facing.Up ? -1 : side == Facing.Down ? 1 : 0);
            if (_session.EffectiveCell(x, y) is not { Collision: 0 } || _session.Actors.Any(other => other.X == x && other.Y == y))
                continue;
            Facing? route;
            try { route = StoryReplay.Toward(_session, x, y, avoid); }
            catch (InvalidOperationException) { continue; }
            if (world.X != x || world.Y != y) { Inject(route?.ToString()); return; }
            if (world.Facing != face) { Inject(face.ToString()); return; }
            if (press)
            {
                _visitRandomBeforeInteraction = _session.GameState.RandomState;
                TrainerProofKey(Key.Z);
                if (target.DefeatFlag is { } flag && !_session.WorldSnapshot.Flags.Contains(flag))
                { _route102VisitBattle = true; return; }
                _petalburgVisitStarted = events.IsActive && events.Snapshot.EventId == target.Script;
                if (!_petalburgVisitStarted) throw new InvalidOperationException("The ordinary interaction failed " + target.Script);
            }
            return;
        }
        throw new InvalidOperationException("No legal source approach to " + target.Script);
    }

    private void DrivePetalburgVisitsSave(bool press)
    {
        if (_petalburgVisitsSaved)
        {
            if (_sourceSave == SourceSavePhase.Closed && _session.SaveBlockedReason is null)
                FinishPetalburgVisitsProof(read: false);
            return;
        }
        if (!press) return;
        if (_session.Events!.Menus is { IsOpen: true } menu)
        { ChooseWaterPauseEntry(menu, "SAVE"); return; }
        switch (_sourceSave)
        {
            case SourceSavePhase.Closed: TrainerProofKey(Key.Enter); break;
            case SourceSavePhase.Success:
                if (_sourceSounds?.CuesBusy == true) break;
                _petalburgVisitsSaved = true;
                TrainerProofKey(Key.Z);
                break;
            case SourceSavePhase.Error: throw new InvalidOperationException("Visit save failed.");
            case SourceSavePhase.Writing: break;
            default: TrainerProofKey(Key.Z); break;
        }
    }

    private void FinishPetalburgVisitsProof(bool read)
    {
        if (!read && _petalburgVisitReceipts.Count != CurrentVisits.Length ||
            read && ProfileProofSaveHash() != _petalburgVisitsInputHash)
            throw new InvalidOperationException("Incomplete city visit or changed read bytes.");
        using var output = System.IO.File.Open(Path.Combine(_evidence!, "petalburg-visits002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            Status = "PASS_DIRECTED_LEGAL_CITY_VISITS", Read = read, Process = System.Environment.ProcessId,
            Scope = GymVisitScope ? "PetalburgGym" : Route102VisitScope ? "Route102" : "Petalburg",
            CappedFps = Engine.MaxFps, Initial = _petalburgVisitsInitial, Final = SurfResolutionState(),
            World = _session.WorldSnapshot.Position, Fingerprint = PersistentFingerprint(_session),
            WorldVariables = _session.WorldSnapshot.Vars,
            InputSHA256 = _petalburgVisitsInputHash, SaveSHA256 = ProfileProofSaveHash(),
            Visits = _petalburgVisitReceipts, Captures = _petalburgVisitPhotos.Select(photo => photo.Page).Distinct().Order().ToArray(),
            AncillaryTexts = _petalburgVisitAncillary.Order().ToArray(),
            SoundRequests = _session.Events!.Sounds!.Requests,
            PrivateDomainMutations = false, AutonomousGameplay = "NOT_TESTED"
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("PETALBURG_VISITS002 PASS " + _route102ProofMode);
        FinishPokedexProcess();
    }
}
#endif

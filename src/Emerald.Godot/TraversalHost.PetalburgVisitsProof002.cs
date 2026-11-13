#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private sealed record PetalburgVisit002(string Map, string Script, int? X = null, int? Y = null,
        string? DefeatFlag = null, Facing? RequiredFacing = null, bool StepTrigger = false);
    private static readonly PetalburgVisit002[] PetalburgVisits002 =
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
    private static readonly PetalburgVisit002[] PetalburgExteriorVisits002 =
    [
        new("MAP_PETALBURG_CITY", "PetalburgCity_EventScript_WallysMom"),
        new("MAP_PETALBURG_CITY", "PetalburgCity_EventScript_Boy"),
        new("MAP_PETALBURG_CITY", "PetalburgCity_EventScript_ShowGymToPlayer2", 8, 12, StepTrigger: true)
    ];
    private static readonly PetalburgVisit002[] PetalburgExteriorPostVisits002 =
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
    private static readonly PetalburgVisit002[] Route102Visits002 =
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
    private static readonly PetalburgVisit002[] Route102ItemVisits002 =
        [new("MAP_ROUTE102", "Common_EventScript_FindItem")];
    private static readonly PetalburgVisit002[] FurnitureVisits002 =
    [
        new("MAP_PETALBURG_CITY_HOUSE2", "EventScript_PictureBookShelf", 1, 1),
        new("MAP_PETALBURG_CITY_HOUSE2", "EventScript_BookShelf", 8, 1),
        new("MAP_PETALBURG_CITY_HOUSE2", "EventScript_BookShelf", 9, 1)
    ];
    private static readonly PetalburgVisit002[] TelevisionVisits002 =
    [
        new("MAP_PETALBURG_CITY_WALLYS_HOUSE", "EventScript_TV", 2, 1, RequiredFacing: Facing.Up),
        new("MAP_PETALBURG_CITY_WALLYS_HOUSE", "EventScript_TV", 2, 1, RequiredFacing: Facing.Up)
    ];
    private static readonly PetalburgVisit002[] CityFurnitureVisits002 =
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
    private static readonly PetalburgVisit002[] GymVisits002 =
    [
        new("MAP_PETALBURG_CITY_GYM", "PetalburgCity_Gym_EventScript_LeftGymStatue", 1, 110, RequiredFacing: Facing.Up),
        new("MAP_PETALBURG_CITY_GYM", "PetalburgCity_Gym_EventScript_RightGymStatue", 7, 110, RequiredFacing: Facing.Up),
        new("MAP_PETALBURG_CITY_GYM", "PetalburgCity_Gym_EventScript_SpeedRoomDoor", 1, 105),
        new("MAP_PETALBURG_CITY_GYM", "PetalburgCity_Gym_EventScript_AccuracyRoomDoor", 7, 105)
    ];
    private bool GymVisitScope002 => _route102ProofMode is "petalburg-gym-visits" or "petalburg-gym-visits-read";
    private bool Route102ItemScope002 => _route102ProofMode is "route102-item" or "route102-item-read";
    private bool Route102VisitScope002 => Route102ItemScope002 || _route102ProofMode?.StartsWith("route102-visits", StringComparison.Ordinal) == true;
    private PetalburgVisit002[]? _petalburgExteriorBranchVisits002;
    private PetalburgVisit002[] ExteriorBranchVisits002()
    {
        if (_petalburgExteriorBranchVisits002 is not null) return _petalburgExteriorBranchVisits002;
        string? value = OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith("--petalburg-guide-row002=", StringComparison.Ordinal))?.Split('=',2)[1];
        int row = value is null ? 2 : int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        if (row is < 0 or > 3) throw new InvalidDataException("Unreviewed gym guide branch.");
        return _petalburgExteriorBranchVisits002 = [.. PetalburgExteriorVisits002.Select(target => target.StepTrigger
            ? target with { Script = "PetalburgCity_EventScript_ShowGymToPlayer" + row, Y = 10 + row } : target)];
    }
    private PetalburgVisit002[] CurrentVisits002 => _route102ProofMode switch
    {
        "petalburg-exterior" or "petalburg-exterior-read" => ExteriorBranchVisits002(),
        "petalburg-exterior-post" or "petalburg-exterior-post-read" => PetalburgExteriorPostVisits002,
        "petalburg-gym-visits" or "petalburg-gym-visits-read" => GymVisits002,
        "petalburg-furniture" or "petalburg-furniture-read" => FurnitureVisits002,
        "petalburg-tv" or "petalburg-tv-read" => TelevisionVisits002,
        "petalburg-furniture-all" or "petalburg-furniture-all-read" => CityFurnitureVisits002,
        "route102-item" or "route102-item-read" => Route102ItemVisits002,
        "route102-visits" or "route102-visits-read" => Route102Visits002,
        _ => PetalburgVisits002
    };
    private bool _route102VisitBattle002;
    private Emerald.Core.Sfc32State? _visitRandomBeforeInteraction002;
    private int _petalburgVisitIndex002, _petalburgVisitWait002;
    private bool _petalburgVisitStarted002, _petalburgVisitsSaved002;
    private object? _petalburgVisitsInitial002;
    private string? _petalburgVisitsInputHash002;
    private readonly List<object> _petalburgVisitReceipts002 = [];
    private readonly Dictionary<string, object> _petalburgVisitTexts002 = [];
    private readonly Dictionary<string, object> _petalburgVisitWidgets002 = [];
    private readonly HashSet<(int Visit, string Page)> _petalburgVisitPhotos002 = [];
    private readonly HashSet<string> _petalburgVisitAncillary002 = [];

    private void DrivePetalburgVisitsProof002()
    {
        var events = _session.Events!;
        var world = _session.Snapshot;
        bool press = _route102ProofFrames % 8 == 0;
        _petalburgVisitsInputHash002 ??= ProfileProofSaveHash002();
        _petalburgVisitsInitial002 ??= SurfResolutionState002();
        Inject(null);
        if (_petalburgVisitWait002 > 0) { _petalburgVisitWait002--; return; }
        if (_route102ProofMode is "petalburg-visits-read" or "route102-visits-read" or "route102-item-read" or
            "petalburg-gym-visits-read" or "petalburg-furniture-read" or "petalburg-tv-read" or
            "petalburg-exterior-read" or "petalburg-exterior-post-read" or "petalburg-furniture-all-read")
        {
            if (_session.SaveBlockedReason is null) FinishPetalburgVisitsProof002(read: true);
            return;
        }
        if (Route102VisitScope002)
        {
            if (events.IsActive && !_petalburgVisitStarted002 && Route102Visits002.Any(target =>
                    target.Script == events.Snapshot.EventId && target.DefeatFlag is { } flag &&
                    !_session.WorldSnapshot.Flags.Contains(flag)))
                _route102VisitBattle002 = true;
            if (_route102VisitBattle002 && !events.IsActive && !_battleVisual003.Busy && !_session.RecoveryOwnsInput)
                _route102VisitBattle002 = false;
            if (_route102VisitBattle002 || _session.WildOwnsInput || _battleVisual003.Busy)
            { DrivePetalburgProof002(); return; }
        }
        else if (_session.WildOwnsInput || _trainerMenu?.Snapshot is not null)
            throw new InvalidOperationException("The Petalburg visit must stay in the accepted city.");
        if (events.IsActive && events.Snapshot.EventId == "EventScript_SprayWoreOff")
        {
            if (events.Snapshot.Dialogue is { TextComplete: true } expired)
                _petalburgVisitAncillary002.Add(expired.MessageId);
            if (press)
                TrainerProofKey(events.Choice is { Yes: true } ? Key.Down : Key.Z);
            return;
        }
        if (!_petalburgVisitStarted002 && _petalburgVisitIndex002 < CurrentVisits002.Length &&
            CurrentVisits002[_petalburgVisitIndex002] is { StepTrigger: true } stepVisit &&
            events.IsActive && events.Snapshot.EventId == stepVisit.Script)
            _petalburgVisitStarted002 = true;
        if (_petalburgVisitStarted002 && events.FieldRegionMap008 is { } region)
        {
            if (CurrentVisits002[_petalburgVisitIndex002].Script != "EventScript_RegionMap")
                throw new InvalidOperationException("Unexpected region map during visit.");
            if (region.Phase == "Ready")
            {
                if (_petalburgVisitWidgets002.TryAdd("RegionMap", region))
                { Capture("visit-" + _petalburgVisitIndex002 + "-region-map"); _petalburgVisitWait002 = 2; return; }
                if (press) TrainerProofKey(Key.X);
            }
            return;
        }
        if (_petalburgVisitStarted002 && events.Menus001 is { IsOpen: true } pc &&
            CurrentVisits002[_petalburgVisitIndex002].Script == "EventScript_PC")
        {
            if (pc.Snapshot.Page == "PCMain")
            {
                if (_petalburgVisitWidgets002.TryAdd("PCMain", pc.Snapshot))
                { Capture("visit-" + _petalburgVisitIndex002 + "-pc-main"); _petalburgVisitWait002 = 2; return; }
                if (press) TrainerProofKey(Key.X);
            }
            else if (press) TrainerProofKey(Key.Z);
            return;
        }
        if (events.Snapshot.Dialogue is { } text)
        {
            if (!_petalburgVisitStarted002 || events.Snapshot.EventId != CurrentVisits002[_petalburgVisitIndex002].Script)
                throw new InvalidOperationException("Unexpected event during an ordinary NPC visit " + events.Snapshot.EventId);
            if (text.TextComplete)
            {
                string key = text.MessageId + ":" + text.Page;
                _petalburgVisitTexts002.TryAdd(key, new { text.MessageId, text.Page, text.PageCount, text.VisibleText,
                    Random = _session.GameState.RandomState });
                if (_petalburgVisitPhotos002.Add((_petalburgVisitIndex002, key)))
                {
                    Capture("visit-" + _petalburgVisitIndex002 + "-" + text.MessageId + "-" + text.Page);
                    _petalburgVisitWait002 = 2;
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
        if (_petalburgVisitStarted002)
        {
            if (events.Snapshot.LastResult != "EventCompleted" || _session.SaveBlockedReason is not null)
                throw new InvalidOperationException("NPC did not return stable control " + events.Snapshot.LastResult);
            _petalburgVisitReceipts002.Add(new
            {
                Target = CurrentVisits002[_petalburgVisitIndex002], World = _session.WorldSnapshot.Position,
                Facing = world.Facing.ToString(),
                Texts = _petalburgVisitTexts002.Values.ToArray(), Widgets = new Dictionary<string,object>(_petalburgVisitWidgets002),
                Actors = _session.Actors,
                events.Snapshot.LockCount, events.Snapshot.ReleaseCount,
                _session.GameState.RandomState, SaveBlockedReason = _session.SaveBlockedReason,
                RandomBeforeInteraction = _visitRandomBeforeInteraction002,
                Variables = _session.WorldSnapshot.Vars
            });
            _petalburgVisitTexts002.Clear();
            _petalburgVisitWidgets002.Clear();
            _petalburgVisitStarted002 = false;
            _petalburgVisitIndex002++;
            return;
        }
        if (_petalburgVisitIndex002 == CurrentVisits002.Length)
        {
            DrivePetalburgVisitsSave002(press);
            return;
        }
        var target = CurrentVisits002[_petalburgVisitIndex002];
        var map = _session.Catalogue.Find(world.Map)!;
        IReadOnlySet<(int X,int Y)>? avoid = _route102ProofMode?.StartsWith("petalburg-exterior", StringComparison.Ordinal) == true
            ? map.CoordEvents.Where(e => _session.WorldSnapshot.Vars.GetValueOrDefault(e.Variable) == e.Value &&
                !(target.StepTrigger && e.Script == target.Script))
                .Select(e => (e.X,e.Y)).ToHashSet() : null;
        if (world.Map != target.Map)
        {
            if (Route102VisitScope002 && world.Map == "MAP_PETALBURG_CITY")
            {
                Inject(world is { X: 29, Y: 16 } ? Facing.Right.ToString() : StoryReplay066.Toward(_session, 29, 16)?.ToString());
                return;
            }
            string destination = world.Map == "MAP_PETALBURG_CITY" ? target.Map : "MAP_PETALBURG_CITY";
            var door = map.Warps.FirstOrDefault(warp => warp.DestinationMap == destination)
                ?? throw new InvalidOperationException("Missing original city entrance " + destination);
            Inject(StoryReplay066.Toward(_session, door.X, door.Y)?.ToString());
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
            _visitRandomBeforeInteraction002 = _session.GameState.RandomState;
            Inject(StoryReplay066.Toward(_session, targetX, targetY, avoid)?.ToString());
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
            try { route = StoryReplay066.Toward(_session, x, y, avoid); }
            catch (InvalidOperationException) { continue; }
            if (world.X != x || world.Y != y) { Inject(route?.ToString()); return; }
            if (world.Facing != face) { Inject(face.ToString()); return; }
            if (press)
            {
                _visitRandomBeforeInteraction002 = _session.GameState.RandomState;
                TrainerProofKey(Key.Z);
                if (target.DefeatFlag is { } flag && !_session.WorldSnapshot.Flags.Contains(flag))
                { _route102VisitBattle002 = true; return; }
                _petalburgVisitStarted002 = events.IsActive && events.Snapshot.EventId == target.Script;
                if (!_petalburgVisitStarted002) throw new InvalidOperationException("The ordinary interaction failed " + target.Script);
            }
            return;
        }
        throw new InvalidOperationException("No legal source approach to " + target.Script);
    }

    private void DrivePetalburgVisitsSave002(bool press)
    {
        if (_petalburgVisitsSaved002)
        {
            if (_sourceSave008 == SourceSavePhase.Closed && _session.SaveBlockedReason is null)
                FinishPetalburgVisitsProof002(read: false);
            return;
        }
        if (!press) return;
        if (_session.Events!.Menus001 is { IsOpen: true } menu)
        { ChooseWaterPauseEntry002(menu, "SAVE"); return; }
        switch (_sourceSave008)
        {
            case SourceSavePhase.Closed: TrainerProofKey(Key.Enter); break;
            case SourceSavePhase.Success:
                if (_sourceSounds005?.CuesBusy005 == true) break;
                _petalburgVisitsSaved002 = true;
                TrainerProofKey(Key.Z);
                break;
            case SourceSavePhase.Error: throw new InvalidOperationException("Visit save failed.");
            case SourceSavePhase.Writing: break;
            default: TrainerProofKey(Key.Z); break;
        }
    }

    private void FinishPetalburgVisitsProof002(bool read)
    {
        if (!read && _petalburgVisitReceipts002.Count != CurrentVisits002.Length ||
            read && ProfileProofSaveHash002() != _petalburgVisitsInputHash002)
            throw new InvalidOperationException("Incomplete city visit or changed read bytes.");
        using var output = System.IO.File.Open(Path.Combine(_evidence!, "petalburg-visits002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            Status = "PASS_DIRECTED_LEGAL_CITY_VISITS", Read = read, Process = System.Environment.ProcessId,
            Scope = GymVisitScope002 ? "PetalburgGym" : Route102VisitScope002 ? "Route102" : "Petalburg",
            CappedFps = Engine.MaxFps, Initial = _petalburgVisitsInitial002, Final = SurfResolutionState002(),
            World = _session.WorldSnapshot.Position, Fingerprint = PersistentFingerprint(_session),
            WorldVariables = _session.WorldSnapshot.Vars,
            InputSHA256 = _petalburgVisitsInputHash002, SaveSHA256 = ProfileProofSaveHash002(),
            Visits = _petalburgVisitReceipts002, Captures = _petalburgVisitPhotos002.Select(photo => photo.Page).Distinct().Order().ToArray(),
            AncillaryTexts = _petalburgVisitAncillary002.Order().ToArray(),
            SoundRequests = _session.Events!.Sounds!.Requests,
            PrivateDomainMutations = false, AutonomousGameplay = "NOT_TESTED"
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("PETALBURG_VISITS002 PASS " + _route102ProofMode);
        FinishPokedexProcess002();
    }
}
#endif

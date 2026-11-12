#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private sealed record PetalburgVisit002(string Map, string Script);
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
    private int _petalburgVisitIndex002, _petalburgVisitWait002;
    private bool _petalburgVisitStarted002, _petalburgVisitsSaved002;
    private object? _petalburgVisitsInitial002;
    private string? _petalburgVisitsInputHash002;
    private readonly List<object> _petalburgVisitReceipts002 = [];
    private readonly Dictionary<string, object> _petalburgVisitTexts002 = [];
    private readonly HashSet<string> _petalburgVisitPhotos002 = [];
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
        if (_route102ProofMode == "petalburg-visits-read")
        {
            if (_session.SaveBlockedReason is null) FinishPetalburgVisitsProof002(read: true);
            return;
        }
        if (_session.WildOwnsInput || _trainerMenu?.Snapshot is not null)
            throw new InvalidOperationException("The Petalburg visit must stay in the accepted city.");
        if (events.IsActive && events.Snapshot.EventId == "EventScript_SprayWoreOff")
        {
            if (events.Snapshot.Dialogue is { TextComplete: true } expired)
                _petalburgVisitAncillary002.Add(expired.MessageId);
            if (press)
                TrainerProofKey(events.Choice is { Yes: true } ? Key.Down : Key.Z);
            return;
        }
        if (events.Snapshot.Dialogue is { } text)
        {
            if (!_petalburgVisitStarted002 || events.Snapshot.EventId != PetalburgVisits002[_petalburgVisitIndex002].Script)
                throw new InvalidOperationException("Unexpected event during an ordinary NPC visit " + events.Snapshot.EventId);
            if (text.TextComplete)
            {
                string key = text.MessageId + ":" + text.Page;
                _petalburgVisitTexts002.TryAdd(key, new { text.MessageId, text.Page, text.PageCount, text.VisibleText });
                if (_petalburgVisitPhotos002.Add(key))
                {
                    Capture("petalburg-visit-" + _petalburgVisitIndex002 + "-" + text.Page);
                    _petalburgVisitWait002 = 2;
                    return;
                }
            }
            if (press) TrainerProofKey(Key.Z);
            return;
        }
        if (events.IsActive || events.RequiresNeutralInput || _session.Lifecycle?.InputLocked == true ||
            _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput || world.RemainingTicks > 0)
            return;
        if (_petalburgVisitStarted002)
        {
            if (events.Snapshot.LastResult != "EventCompleted" || _session.SaveBlockedReason is not null)
                throw new InvalidOperationException("NPC did not return stable control " + events.Snapshot.LastResult);
            _petalburgVisitReceipts002.Add(new
            {
                Target = PetalburgVisits002[_petalburgVisitIndex002], World = _session.WorldSnapshot.Position,
                Texts = _petalburgVisitTexts002.Values.ToArray(), Actors = _session.Actors,
                events.Snapshot.LockCount, events.Snapshot.ReleaseCount,
                _session.GameState.RandomState, SaveBlockedReason = _session.SaveBlockedReason
            });
            _petalburgVisitTexts002.Clear();
            _petalburgVisitStarted002 = false;
            _petalburgVisitIndex002++;
            return;
        }
        if (_petalburgVisitIndex002 == PetalburgVisits002.Length)
        {
            DrivePetalburgVisitsSave002(press);
            return;
        }
        var target = PetalburgVisits002[_petalburgVisitIndex002];
        var map = _session.Catalogue.Find(world.Map)!;
        if (world.Map != target.Map)
        {
            string destination = world.Map == "MAP_PETALBURG_CITY" ? target.Map : "MAP_PETALBURG_CITY";
            var door = map.Warps.FirstOrDefault(warp => warp.DestinationMap == destination)
                ?? throw new InvalidOperationException("Missing original city entrance " + destination);
            Inject(StoryReplay066.Toward(_session, door.X, door.Y)?.ToString());
            return;
        }
        var definition = map.Objects.Single(obj =>
        {
            using var raw = JsonDocument.Parse(obj.RawJson);
            return raw.RootElement.TryGetProperty("script", out var script) && script.GetString() == target.Script;
        });
        var actor = _session.Actors.Single(actor => actor.LocalId == definition.LocalId && !actor.IsInvisible);
        foreach (var side in new[] { Facing.Down, Facing.Left, Facing.Right, Facing.Up }
                     .OrderBy(side => Math.Abs(world.X - (actor.X + (side == Facing.Left ? -1 : side == Facing.Right ? 1 : 0))) +
                                      Math.Abs(world.Y - (actor.Y + (side == Facing.Up ? -1 : side == Facing.Down ? 1 : 0)))))
        {
            int x = actor.X + (side == Facing.Left ? -1 : side == Facing.Right ? 1 : 0);
            int y = actor.Y + (side == Facing.Up ? -1 : side == Facing.Down ? 1 : 0);
            if (_session.EffectiveCell(x, y) is not { Collision: 0 } || _session.Actors.Any(other => other.X == x && other.Y == y))
                continue;
            Facing? route;
            try { route = StoryReplay066.Toward(_session, x, y); }
            catch (InvalidOperationException) { continue; }
            if (world.X != x || world.Y != y) { Inject(route?.ToString()); return; }
            Facing face = TerrainRules.Opposite(side);
            if (world.Facing != face) { Inject(face.ToString()); return; }
            if (press)
            {
                TrainerProofKey(Key.Z);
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
        if (!read && _petalburgVisitReceipts002.Count != PetalburgVisits002.Length ||
            read && ProfileProofSaveHash002() != _petalburgVisitsInputHash002)
            throw new InvalidOperationException("Incomplete city visit or changed read bytes.");
        using var output = System.IO.File.Open(Path.Combine(_evidence!, "petalburg-visits002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(output, new
        {
            Status = "PASS_DIRECTED_LEGAL_CITY_VISITS", Read = read, Process = System.Environment.ProcessId,
            CappedFps = Engine.MaxFps, Initial = _petalburgVisitsInitial002, Final = SurfResolutionState002(),
            World = _session.WorldSnapshot.Position, Fingerprint = PersistentFingerprint(_session),
            InputSHA256 = _petalburgVisitsInputHash002, SaveSHA256 = ProfileProofSaveHash002(),
            Visits = _petalburgVisitReceipts002, Captures = _petalburgVisitPhotos002.Order().ToArray(),
            AncillaryTexts = _petalburgVisitAncillary002.Order().ToArray(),
            SoundRequests = _session.Events!.Sounds!.Requests,
            PrivateDomainMutations = false, AutonomousGameplay = "NOT_TESTED"
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("PETALBURG_VISITS002 PASS " + _route102ProofMode);
        FinishPokedexProcess002();
    }
}
#endif

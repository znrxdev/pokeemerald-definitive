#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private static readonly string[] CityDoorMaps002 = ["MAP_PETALBURG_CITY_HOUSE1",
        "MAP_PETALBURG_CITY_WALLYS_HOUSE", "MAP_PETALBURG_CITY_GYM",
        "MAP_PETALBURG_CITY_POKEMON_CENTER_1F", "MAP_PETALBURG_CITY_HOUSE2", "MAP_PETALBURG_CITY_MART"];
    private sealed record CityWarpTarget002(string Map,int X,int Y,string Destination,int Building,int Exit);
    private CityWarpTarget002? _cityWarpTarget002;
    private int _cityWarpBuilding002, _cityWarpExit002, _cityWarpWait002;
    private bool _cityWarpEntering002 = true;
    private string? _cityWarpInputHash002;
    private object? _cityWarpInitial002;
    private readonly List<object> _cityWarpReceipts002 = [];
    private readonly HashSet<string> _cityWarpAncillary002 = [];

    private void DriveCityWarpsProof002()
    {
        var world = _session.Snapshot;
        var events = _session.Events!;
        Inject(null);
        _cityWarpInputHash002 ??= ProfileProofSaveHash002();
        _cityWarpInitial002 ??= SurfResolutionState002();
        if (_cityWarpWait002 > 0) { _cityWarpWait002--; return; }
        if (_route102ProofMode == "city-warps-read")
        {
            if (_session.SaveBlockedReason is null) FinishCityWarpsProof002(read: true);
            return;
        }
        if (events.IsActive && events.Snapshot.EventId == "EventScript_SprayWoreOff")
        {
            if (events.Snapshot.Dialogue is { TextComplete: true } expired)
                _cityWarpAncillary002.Add(expired.MessageId);
            if (_route102ProofFrames % 8 == 0)
                TrainerProofKey(events.Choice is { Yes: true } ? Key.Down : Key.Z);
            return;
        }
        if (events.IsActive || events.RequiresNeutralInput || _session.Lifecycle?.InputLocked == true ||
            _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput ||
            world.Phase != "Idle" || _session.SaveBlockedReason is not null)
        {
            if (events.Snapshot.Dialogue is { TextComplete: true } && _route102ProofFrames % 8 == 0)
                throw new InvalidOperationException("Unexpected dialogue during the legal door tour " + events.Snapshot.EventId);
            return;
        }
        if (_cityWarpTarget002 is { } pending && world.Map == pending.Destination)
        {
            var actual = _session.WorldSnapshot.LastWarp
                ?? throw new InvalidOperationException("A map changed without a committed warp.");
            _cityWarpReceipts002.Add(new { Target = pending, Actual = actual, Arrival = _session.WorldSnapshot.Position,
                world.Facing, Random = _session.GameState.RandomState, Actors = _session.Actors });
            Capture("city-warp-" + _cityWarpReceipts002.Count);
            if (!_cityWarpEntering002)
            {
                if (++_cityWarpExit002 == 2) { _cityWarpExit002 = 0; _cityWarpBuilding002++; }
            }
            _cityWarpEntering002 = !_cityWarpEntering002;
            _cityWarpTarget002 = null;
            _cityWarpWait002 = 2;
            return;
        }
        if (_cityWarpBuilding002 == CityDoorMaps002.Length)
        {
            if (world.Map != "MAP_PETALBURG_CITY") throw new InvalidOperationException("Door tour did not return to town.");
            TrainerProofKey(Key.F5);
            FinishCityWarpsProof002(read: false);
            return;
        }
        if (_cityWarpTarget002 is null)
        {
            string origin = _cityWarpEntering002 ? "MAP_PETALBURG_CITY" : CityDoorMaps002[_cityWarpBuilding002];
            string destination = _cityWarpEntering002 ? CityDoorMaps002[_cityWarpBuilding002] : "MAP_PETALBURG_CITY";
            if (world.Map != origin) throw new InvalidOperationException("Door tour entered an unexpected map " + world.Map);
            var warps = _session.Catalogue.Find(origin)!.Warps.Where(warp => warp.DestinationMap == destination).ToArray();
            var target = warps[_cityWarpEntering002 ? 0 : _cityWarpExit002];
            _cityWarpTarget002 = new(origin,target.X,target.Y,destination,_cityWarpBuilding002,_cityWarpExit002);
        }
        var planned = _cityWarpTarget002;
        if (world.Map != planned.Map) throw new InvalidOperationException("Door tour changed map before settling its warp.");
        Inject(StoryReplay066.Toward(_session,planned.X,planned.Y)?.ToString());
    }

    private void FinishCityWarpsProof002(bool read)
    {
        if (!read && _cityWarpReceipts002.Count != 24 || read && ProfileProofSaveHash002() != _cityWarpInputHash002)
            throw new InvalidOperationException("Incomplete door tour or rewritten read-only save.");
        using var output = File.Open(Path.Combine(_evidence!,"city-warps002.json"),FileMode.CreateNew);
        JsonSerializer.Serialize(output,new { Status="PASS_DIRECTED_LEGAL_CITY_WARPS", Read=read,
            Process=System.Environment.ProcessId, CappedFps=Engine.MaxFps, Initial=_cityWarpInitial002,
            Final=SurfResolutionState002(), World=_session.WorldSnapshot.Position,
            Fingerprint=PersistentFingerprint(_session), InputSHA256=_cityWarpInputHash002,
            SaveSHA256=ProfileProofSaveHash002(), Warps=_cityWarpReceipts002,
            AncillaryMessages=_cityWarpAncillary002,
            PrivateDomainMutations=false, SaveBoundary="Existing private F5 store after stable normal traversal",
            AutonomousGameplay="NOT_TESTED" },new JsonSerializerOptions { WriteIndented=true });
        GD.Print("CITY_WARPS002 PASS");
        WriteReview102();
        FinishPokedexProcess002();
    }
}
#endif

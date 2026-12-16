#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private readonly HashSet<string> _surfProofFrames002 = [];
    private readonly List<string> _surfProofPhases002 = [];
    private int _surfProofStep002;
    private string? _surfSavedFingerprint002;
    private object? _surfAppearanceProof002;

    private void CaptureSurf002(string tag)
    {
        if (_surfProofFrames002.Add(tag)) Capture(tag);
    }

    private void DriveSurfProof002()
    {
        var events = _session.Events!;
        var view = _session.Snapshot;
        bool locked = _route102ProofMode == "surf-locked";
        bool read = _route102ProofMode == "surf-read";
        bool party = _route102ProofMode == "surf-party";
        if (_battleVisual003.Busy || _session.WildMenu is not null)
            throw new InvalidOperationException("The shoreline proof must reach the pond without an unrelated battle.");
        if (_session.SurfEffect is {} effect)
        {
            Inject(null);
            if (!_surfProofPhases002.Contains(effect.Phase)) _surfProofPhases002.Add(effect.Phase);
            if (effect.Phase == "MonHold" && effect.Elapsed is >= 12 and < 25 && _surfMon002?.Visible == true)
            {
                _surfAppearanceProof002 ??= new{effect.Species,effect.Personality,effect.Gender,effect.Shiny,
                    Resource=_surfMon002.Texture.ResourcePath,effect.MonX,CenterY=80};
                CaptureSurf002("surf-original-field-move");
            }
            if (view.Phase == "SurfMount" && view.RemainingTicks is > 9 and < 21 && _surfBlob002?.Visible == true)
                CaptureSurf002("surf-original-mount");
            return;
        }
        if (events.Choice is not null || events.Snapshot.Dialogue is not null)
        {
            Inject(null);
            if (events.Choice is not null) CaptureSurf002("surf-source-prompt");
            if (_route102ProofFrames % 8 == 0) TrainerProofKey(Key.Z);
            return;
        }
        if (party && events.Menus is { IsOpen: true } menu)
        {
            Inject(null);
            if (_route102ProofFrames % 8 != 0) return;
            var v = menu.Snapshot;
            switch (v.Page)
            {
                case "Pause": TrainerProofKey(v.Entries[v.Selection] == "POKéMON" ? Key.Z : Key.Down); break;
                case "Party": TrainerProofKey(v.Selection == 1 ? Key.Z : Key.Down); break;
                case "PartyAction":
                    if (v.Entries[v.Selection] == "SURF" && !_surfProofFrames002.Contains("surf-original-party-action"))
                    {
                        CaptureSurf002("surf-original-party-action");
                        return;
                    }
                    TrainerProofKey(v.Entries[v.Selection] == "SURF" ? Key.Z : Key.Down);
                    break;
                default: throw new InvalidOperationException("Unexpected party field action screen: " + v.Page);
            }
            return;
        }
        if (view.Phase == "SurfDismount")
        {
            Inject(null);
            if (view.RemainingTicks is > 9 and < 21) CaptureSurf002("surf-original-dismount");
            return;
        }
        if (events.IsActive || events.RequiresNeutralInput || _session.WarpSnapshot.RequiresNeutralInput ||
            _session.WarpSnapshot.InputLocked || _session.Lifecycle?.InputLocked == true || view.RemainingTicks > 0)
        { Inject(null); return; }

        if (view.Map == "MAP_PETALBURG_CITY" && !read)
        {
            Inject(view is { X: 29, Y: 16 } ? "Right" : StoryReplay.Toward(_session, 29, 16)?.ToString());
            return;
        }
        if (view.Map != "MAP_ROUTE102") throw new InvalidOperationException("The expected pond is in Route 102.");
        if (_session.IsSurfing)
        {
            if (locked) throw new InvalidOperationException("The ordinary campaign entered water without its badge.");
            if (read)
            {
                if (_surfSavedFingerprint002 is null)
                {
                    _surfSavedFingerprint002 = PersistentFingerprint(_session);
                    if (view is not { X: 41, Y: 2, Elevation: 1 }) throw new InvalidOperationException("Wrong persisted water position.");
                }
                if (_route102ProofFrames < 30) { Inject(null); return; }
                CaptureSurf002("surf-restored-on-water");
                Inject("Left");
                return;
            }
            if (view.X == 40 && view.Y == 2)
            {
                Inject("Right");
                return;
            }
            if (view is not { X: 41, Y: 2, Elevation: 1 })
                throw new InvalidOperationException("The eight-tick Surf step did not reach the adjacent pond cell.");
            Inject(null);
            if (++_surfProofStep002 < 18) return;
            if (OS.GetCmdlineUserArgs().Any(arg => arg is "--ripple-planes-proof002" or "--ripple-transition-proof002"))
            {
                if (_locationTitle008?.Visible == true) return;
                ProveRipplePlanes002();
                return;
            }
            CaptureSurf002("surf-original-navigation");
            FinishSurfProof002(save: true);
            return;
        }
        if (read)
        {
            Inject(null);
            if (_surfSavedFingerprint002 is null || view is not { X: 39, Y: 2, Elevation: 3 })
                throw new InvalidOperationException("The restored traversal did not return to the original shore.");
            FinishSurfProof002(save: false);
            return;
        }
        if (view is not { X: 39, Y: 2 })
        { Inject(StoryReplay.Toward(_session, 39, 2)?.ToString()); return; }
        if (view.Facing != Facing.Right) { Inject("Right"); return; }
        Inject(null);
        if (_surfProofStep002 == 0)
        {
            if (_session.InspectSurf().Allowed == locked) throw new InvalidOperationException("Wrong Surf prerequisite result.");
            _surfProofStep002 = 1;
            TrainerProofKey(party ? Key.Enter : Key.Z);
            if (locked)
            {
                if (events.IsActive || _session.SurfOwnsInput) throw new InvalidOperationException("Locked Surf started from normal interaction.");
                Inject("Right");
            }
            return;
        }
        if (locked && _session.Signals.LastOrDefault()?.Kind == "Blocked")
        {
            CaptureSurf002("surf-campaign-shore-locked");
            FinishSurfProof002(save: false);
        }
    }

    private async void FinishSurfProof002(bool save)
    {
        if (save)
        {
            if (!_surfProofFrames002.Contains("surf-original-field-move") || !_surfProofFrames002.Contains("surf-original-mount") ||
                !_session.Signals.Any(s => s.Kind == "SurfFieldEffectCompleted"))
                throw new InvalidOperationException("The native Surf graphics or effect phases were not presented.");
            TrainerProofKey(Key.F5);
            using var document = JsonDocument.Parse(System.IO.File.ReadAllBytes(SaveFile));
            if (CanonicalProofState(document).GetProperty("campaign").GetProperty("timeline").ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Missing timeline in the campaign save.");
        }
        Directory.CreateDirectory(_evidence!);
        using (var file = System.IO.File.Open(Path.Combine(_evidence!, "surf.json"), FileMode.CreateNew))
            JsonSerializer.Serialize(file, new
            {
                Status = "PASS_DIRECTED", Mode = _route102ProofMode, Process = System.Environment.ProcessId,
                CappedFps = Engine.MaxFps, World = _session.Snapshot, _session.IsSurfing, _session.SourceMapMusic,
                _session.GameState.PlayerIdentity, _session.GameState.RandomState,
                Fingerprint = PersistentFingerprint(_session), LoadedOnWaterFingerprint = _surfSavedFingerprint002,
                SaveSha256 = Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),
                Phases = _surfProofPhases002, Captures = _surfProofFrames002.Order().ToArray(),
                Appearance = _surfAppearanceProof002,
                Cry = _cries001?.Receipts001, GameplayAutonomy = "NOT_TESTED"
            }, new JsonSerializerOptions { WriteIndented = true });
        _finishing = true;
        _sourceSounds005?.PrepareProcessShutdown005();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GD.Print("SURF002 PASS " + _route102ProofMode);
        GetTree().Quit();
    }
}
#endif

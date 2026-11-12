#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private int _dexHeldStage002, _dexHeldFrame002, _dexHeldSample002, _dexHeldLastCapture002 = -1;
    private string? _dexHeldResources002, _dexHeldSave002;
    private readonly List<object> _dexHeldTimeline002 = [];
    private readonly List<object> _dexHeldSamples002 = [];

    private string PokedexHeldResources002() => JsonSerializer.Serialize(new
    {
        Party = _session.Party.Snapshot(), _session.GameState.RandomState, _session.GameState.PlayerIdentity,
        Inventory = _session.GameState.Inventory.CaptureCheckpoint104(), _session.GameState.Wallet.Money,
        Acquisition = _session.GameState.CampaignServices005!.Acquisition006!.Capture(),
        Storage = _session.GameState.CampaignServices005.Storage.Snapshot(), World = _session.WorldSnapshot
    });

    private void PokedexHeldKey002(Key key, bool pressed)
    {
        key = ProductControls001.Physical(_productBindings, key);
        using var input = new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = pressed };
        Input.ParseInputEvent(input);
        Input.FlushBufferedEvents();
    }

    private void DrivePokedexHeldScroll002()
    {
        try
        {
            if (++_pokedexProofFrame002 > 450) throw new InvalidOperationException("Held Dex proof stalled.");
            var menu = _session.Events?.Menus001 ?? throw new InvalidOperationException("Missing normal menu.");
            if (!_normalCampaign || _evidence is null) throw new InvalidOperationException("Private Continue required.");
            if (menu.Snapshot.PokedexFieldTransition002 is not null) return;
            if (menu.Snapshot.Pokedex?.InfoTransition002 is not null) return;
            var view = menu.Snapshot.Pokedex;
            switch (_dexHeldStage002)
            {
                case 0:
                    if (_session.SaveBlockedReason is not null) return;
                    _dexHeldResources002 = PokedexHeldResources002();
                    _dexHeldSave002 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile)));
                    TrainerProofKey(Key.Enter);
                    if (menu.Snapshot.Entries[0] != "POKéDEX") throw new InvalidOperationException("Missing legal grant.");
                    _dexHeldStage002++;
                    return;
                case 1:
                    if (menu.Page == "Pause") { TrainerProofKey(Key.Z); return; }
                    view = menu.Snapshot.Pokedex;
                    if (view is not { Page: PokedexPage002.List, Selection: 0 } || view.Rows.Count < 17 ||
                        view.Settings.Order != PokedexOrder002.Numerical)
                        throw new InvalidOperationException("The original legal source save must open the numerical list.");
                    _dexHeldStage002++;
                    return;
                case 2:
                    PokedexHeldKey002(Key.Down, true);
                    _dexHeldStage002++;
                    return; // Existing 60Hz menu task applies source update0.
                case 3:
                    if (view is null) throw new InvalidOperationException("List closed during hold.");
                    _dexHeldTimeline002.Add(new
                    {
                        Tick = _dexHeldFrame002, view.Selection, view.ScrollOffset,
                        view.ScrollSpeed002, view.ScrollTicks002, view.ScrollWaiting002
                    });
                    if (!_pokedexProofCapturePending002 && view.Selection != _dexHeldLastCapture002 &&
                        view.Selection is 1 or 5 or 9 or 13 or 15)
                    {
                        _dexHeldLastCapture002 = view.Selection;
                        CapturePokedexHeldSample002();
                    }
                    if (_dexHeldFrame002++ == 72)
                    {
                        PokedexHeldKey002(Key.Down, false);
                        _dexHeldFrame002 = 0;
                        _dexHeldStage002++;
                    }
                    return;
                case 4:
                    if (++_dexHeldFrame002 < 5 || _pokedexProofCapturePending002) return;
                    if (view is not { Selection: 15, ScrollOffset: 0, ScrollSpeed002: 0, ScrollWaiting002: false })
                        throw new InvalidOperationException("Release did not settle the fifteenth source row.");
                    CapturePokedexHeldSample002();
                    _dexHeldStage002++;
                    return;
                case 5:
                    if (_pokedexProofCapturePending002) return;
                    if (menu.Page == "Pokedex") { TrainerProofKey(Key.X); return; }
                    TrainerProofKey(Key.X);
                    if (menu.IsOpen || _productPause || PokedexHeldResources002() != _dexHeldResources002 ||
                        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))) != _dexHeldSave002)
                        throw new InvalidOperationException("Held list mutated campaign state or failed to release input.");
                    using (var file = File.Open(Path.Combine(_evidence, "pokedex-held002-result.json"), FileMode.CreateNew))
                        JsonSerializer.Serialize(file, new
                        {
                            Status = "PASS_DIRECTED_NORMAL_CONTINUE_HELD_INPUT", Timeline = _dexHeldTimeline002,
                            Samples = _dexHeldSamples002, SaveSha256 = _dexHeldSave002,
                            DomainUnchanged = true, RngUnchanged = true, Process = System.Environment.ProcessId,
                            CappedFps = Engine.MaxFps, AutonomousGameplay = "NOT_TESTED"
                        }, new JsonSerializerOptions { WriteIndented = true });
                    GD.Print("POKEDEX_HELD002 PASS");
                    FinishPokedexProcess002();
                    return;
            }
        }
        catch (Exception error) { Fail(error); }
    }

    private async void CapturePokedexHeldSample002()
    {
        _pokedexProofCapturePending002 = true;
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var view = _session.Events!.Menus001!.Snapshot.Pokedex!;
            Directory.CreateDirectory(_evidence!);
            string path = Path.Combine(_evidence!, $"held-{++_dexHeldSample002:D2}.png");
            using var image = _viewport.GetTexture().GetImage();
            if (File.Exists(path) || image.SavePng(path) != Error.Ok) throw new IOException("Cannot preserve held Dex frame.");
            _dexHeldSamples002.Add(new
            {
                File = Path.GetFileName(path), view.Selection, view.ScrollOffset, view.ScrollSpeed002,
                view.ScrollTicks002, view.ScrollWaiting002, Sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))
            });
        }
        catch (Exception error) { Fail(error); }
        finally { _pokedexProofCapturePending002 = false; }
    }
}
#endif

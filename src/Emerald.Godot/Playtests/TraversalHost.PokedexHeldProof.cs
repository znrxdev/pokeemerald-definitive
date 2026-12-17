#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private int _dexHeldStage, _dexHeldFrame, _dexHeldSample, _dexHeldLastCapture = -1;
    private string? _dexHeldResources, _dexHeldSave;
    private readonly List<object> _dexHeldTimeline = [];
    private readonly List<object> _dexHeldSamples = [];

    private string PokedexHeldResources() => JsonSerializer.Serialize(new
    {
        Party = _session.Party.Snapshot(), _session.GameState.RandomState, _session.GameState.PlayerIdentity,
        Inventory = _session.GameState.Inventory.CaptureCheckpoint(), _session.GameState.Wallet.Money,
        Acquisition = _session.GameState.CampaignServices!.Acquisition!.Capture(),
        Storage = _session.GameState.CampaignServices.Storage.Snapshot(), World = _session.WorldSnapshot
    });

    private void PokedexHeldKey(Key key, bool pressed)
    {
        key = ProductControls.Physical(_productBindings, key);
        using var input = new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = pressed };
        Input.ParseInputEvent(input);
        Input.FlushBufferedEvents();
    }

    private void DrivePokedexHeldScroll()
    {
        try
        {
            if (++_pokedexProofFrame > 450) throw new InvalidOperationException("Held Dex proof stalled.");
            var menu = _session.Events?.Menus ?? throw new InvalidOperationException("Missing normal menu.");
            if (!_normalCampaign || _evidence is null) throw new InvalidOperationException("Private Continue required.");
            if (menu.Snapshot.PokedexFieldTransition is not null) return;
            if (menu.Snapshot.Pokedex?.InfoTransition is not null) return;
            var view = menu.Snapshot.Pokedex;
            switch (_dexHeldStage)
            {
                case 0:
                    if (_session.SaveBlockedReason is not null) return;
                    _dexHeldResources = PokedexHeldResources();
                    _dexHeldSave = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile)));
                    TrainerProofKey(Key.Enter);
                    if (menu.Snapshot.Entries[0] != "POKéDEX") throw new InvalidOperationException("Missing legal grant.");
                    _dexHeldStage++;
                    return;
                case 1:
                    if (menu.Page == "Pause") { TrainerProofKey(Key.Z); return; }
                    view = menu.Snapshot.Pokedex;
                    if (view is not { Page: PokedexPage.List, Selection: 0 } || view.Rows.Count < 17 ||
                        view.Settings.Order != PokedexOrder.Numerical)
                        throw new InvalidOperationException("The original legal source save must open the numerical list.");
                    _dexHeldStage++;
                    return;
                case 2:
                    PokedexHeldKey(Key.Down, true);
                    _dexHeldStage++;
                    return; // Existing 60Hz menu task applies source update0.
                case 3:
                    if (view is null) throw new InvalidOperationException("List closed during hold.");
                    _dexHeldTimeline.Add(new
                    {
                        Tick = _dexHeldFrame, view.Selection, view.ScrollOffset,
                        view.ScrollSpeed, view.ScrollTicks, view.ScrollWaiting
                    });
                    if (!_pokedexProofCapturePending && view.Selection != _dexHeldLastCapture &&
                        view.Selection is 1 or 5 or 9 or 13 or 15)
                    {
                        _dexHeldLastCapture = view.Selection;
                        CapturePokedexHeldSample();
                    }
                    if (_dexHeldFrame++ == 72)
                    {
                        PokedexHeldKey(Key.Down, false);
                        _dexHeldFrame = 0;
                        _dexHeldStage++;
                    }
                    return;
                case 4:
                    if (++_dexHeldFrame < 5 || _pokedexProofCapturePending) return;
                    if (view is not { Selection: 15, ScrollOffset: 0, ScrollSpeed: 0, ScrollWaiting: false })
                        throw new InvalidOperationException("Release did not settle the fifteenth source row.");
                    CapturePokedexHeldSample();
                    _dexHeldStage++;
                    return;
                case 5:
                    if (_pokedexProofCapturePending) return;
                    if (menu.Page == "Pokedex") { TrainerProofKey(Key.X); return; }
                    TrainerProofKey(Key.X);
                    if (menu.IsOpen || _productPause || PokedexHeldResources() != _dexHeldResources ||
                        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))) != _dexHeldSave)
                        throw new InvalidOperationException("Held list mutated campaign state or failed to release input.");
                    using (var file = File.Open(Path.Combine(_evidence, "pokedex-held002-result.json"), FileMode.CreateNew))
                        JsonSerializer.Serialize(file, new
                        {
                            Status = "PASS_DIRECTED_NORMAL_CONTINUE_HELD_INPUT", Timeline = _dexHeldTimeline,
                            Samples = _dexHeldSamples, SaveSha256 = _dexHeldSave,
                            DomainUnchanged = true, RngUnchanged = true, Process = System.Environment.ProcessId,
                            CappedFps = Engine.MaxFps, AutonomousGameplay = "NOT_TESTED"
                        }, new JsonSerializerOptions { WriteIndented = true });
                    GD.Print("POKEDEX_HELD002 PASS");
                    FinishPokedexProcess();
                    return;
            }
        }
        catch (Exception error) { Fail(error); }
    }

    private async void CapturePokedexHeldSample()
    {
        _pokedexProofCapturePending = true;
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var view = _session.Events!.Menus!.Snapshot.Pokedex!;
            Directory.CreateDirectory(_evidence!);
            string path = Path.Combine(_evidence!, $"held-{++_dexHeldSample:D2}.png");
            using var image = _viewport.GetTexture().GetImage();
            if (File.Exists(path) || image.SavePng(path) != Error.Ok) throw new IOException("Cannot preserve held Dex frame.");
            _dexHeldSamples.Add(new
            {
                File = Path.GetFileName(path), view.Selection, view.ScrollOffset, view.ScrollSpeed,
                view.ScrollTicks, view.ScrollWaiting, Sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))
            });
        }
        catch (Exception error) { Fail(error); }
        finally { _pokedexProofCapturePending = false; }
    }
}
#endif

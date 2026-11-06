#if DEBUG
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private bool? _pokedexProofEnabled002;
    private int _pokedexProofFrame002, _pokedexProofStep002;
    private string? _pokedexProofDomain002, _pokedexProofSave002;
    private bool _pokedexProofCapturePending002;
    private readonly List<object> _pokedexProofReceipts002 = [];
    private readonly Stopwatch _pokedexProofClock002 = new();
    private ulong _pokedexProofProcessFrames002;

    private void DrivePokedexProof002()
    {
        _pokedexProofEnabled002 ??= OS.GetCmdlineUserArgs().Contains("--pokedex-proof002");
        if (_pokedexProofEnabled002 != true || _pokedexProofCapturePending002) return;
        try
        {
            if (++_pokedexProofFrame002 > 900) throw new InvalidOperationException("Pokédex proof exceeded its step budget.");
            if (!_normalCampaign || _evidence is null || _session.Events?.Menus001 is not { } menu)
                throw new InvalidOperationException("Pokédex proof needs normal Continue, private save and evidence paths.");
            string Domain() => JsonSerializer.Serialize(new
            {
                Save = _session.CaptureGameSave(), Campaign = _session.CaptureCampaignState(),
                Acquisition = _session.GameState.CampaignServices005!.Acquisition006!.Capture()
            });
            var dex = menu.Snapshot.Pokedex;
            if (_pokedexProofFrame002 % 12 != 0) return;
            switch (_pokedexProofStep002)
            {
                case 0:
                    if (_session.SaveBlockedReason is not null) return;
                    _pokedexProofClock002.Start();
                    _pokedexProofProcessFrames002 = Engine.GetProcessFrames();
                    _pokedexProofDomain002 = Domain();
                    _pokedexProofSave002 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile)));
                    TrainerProofKey(Key.Enter);
                    if (menu.Snapshot.Entries[0] != "POKéDEX") throw new InvalidOperationException("Pokédex menu grant missing.");
                    CapturePokedexProof002("field-menu", null);
                    break;
                case 1:
                    TrainerProofKey(Key.Z);
                    Require(PokedexPage002.List);
                    if (dex!.Seen != 6 || dex.Caught != 2 || dex.Rows[0].Name != "Treecko" || !dex.Rows[0].Caught)
                        throw new InvalidOperationException("Original prior campaign history did not reach the Pokédex.");
                    CapturePokedexProof002("hoenn-list", dex);
                    break;
                case 2:
                    TrainerProofKey(Key.Z);
                    Require(PokedexPage002.Info);
                    if (dex!.Info is not { Category: "Wood Gecko", HeightDecimeters: 5, WeightHectograms: 50 })
                        throw new InvalidOperationException("Treecko entry differs from the source fixture.");
                    CapturePokedexProof002("treecko-info", dex);
                    break;
                case 3:
                    TrainerProofKey(Key.Z);
                    Require(PokedexPage002.Area);
                    if (dex!.Habitat is not { Cells.Count: 0, Markers.Count: 0 })
                        throw new InvalidOperationException("Treecko has an unexpected Hoenn wild area.");
                    CapturePokedexProof002("treecko-area-unknown", dex);
                    break;
                case 4:
                    TrainerProofKey(Key.Right);
                    Require(PokedexPage002.Cry);
                    TrainerProofKey(Key.Z);
                    break;
                case 5:
                    Require(PokedexPage002.Cry);
                    if (_servicesOverlay001?.PokedexWaveform002.Any(x => x != 0) != true ||
                        _cries001?.Receipts001.Count < 2)
                        throw new InvalidOperationException("Original cry did not provide playback and a PCM waveform.");
                    CapturePokedexProof002("treecko-cry", dex);
                    break;
                case 6:
                    TrainerProofKey(Key.Right);
                    Require(PokedexPage002.Size);
                    CapturePokedexProof002("treecko-size", dex);
                    break;
                case 7:
                    TrainerProofKey(Key.X);
                    Require(PokedexPage002.Info);
                    TrainerProofKey(Key.X);
                    Require(PokedexPage002.List);
                    TrainerProofKey(Key.Shift);
                    Require(PokedexPage002.Search);
                    CapturePokedexProof002("search", dex);
                    break;
                case 8:
                    TrainerProofKey(Key.Down); // Search -> NAME
                    TrainerProofKey(Key.Z);
                    Require(PokedexPage002.Search);
                    if (dex!.Search is not { Editing: true }) throw new InvalidOperationException("Search option list is not live.");
                    CapturePokedexProof002("search-name-options", dex);
                    break;
                case 9:
                    TrainerProofKey(Key.X);
                    for (int i = 0; i < 4; i++) TrainerProofKey(Key.Down);
                    TrainerProofKey(Key.Z);
                    Require(PokedexPage002.Results);
                    if (dex!.Rows.Count != 6 || dex.Rows.Any(row => !row.Seen))
                        throw new InvalidOperationException("Search results leaked unseen rows or omitted discovered entries.");
                    CapturePokedexProof002("search-results", dex);
                    break;
                case 10:
                    Require(PokedexPage002.Results);
                    if (dex!.Rows[dex.Selection].NationalNumber != 261)
                    {
                        TrainerProofKey(Key.Down);
                        return;
                    }
                    TrainerProofKey(Key.Z);
                    Require(PokedexPage002.Info);
                    TrainerProofKey(Key.Z);
                    Require(PokedexPage002.Area);
                    if (dex!.Habitat is not { Cells.Count: > 0 })
                        throw new InvalidOperationException("Poochyena has no original habitat highlight.");
                    CapturePokedexProof002("poochyena-area", dex);
                    break;
                case 11:
                    for (int i = 0; i < 5; i++) TrainerProofKey(Key.X);
                    if (menu.IsOpen || _productPause || _session.SaveBlockedReason is not null ||
                        Domain() != _pokedexProofDomain002 ||
                        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))) != _pokedexProofSave002)
                        throw new InvalidOperationException("Pokédex navigation mutated saved campaign or did not release input.");
                    _pokedexProofClock002.Stop();
                    using (var output = File.Open(Path.Combine(_evidence, "pokedex002-result.json"), FileMode.CreateNew))
                        JsonSerializer.Serialize(output, new
                        {
                            Status = "PASS_DIRECTED_NORMAL_CONTINUE_INPUTS", SaveSha256 = _pokedexProofSave002,
                            DomainUnchanged = true, RngUnchanged = true, CappedFps = Engine.MaxFps,
                            ProcessFrames = Engine.GetProcessFrames() - _pokedexProofProcessFrames002,
                            Seconds = _pokedexProofClock002.Elapsed.TotalSeconds, Pages = _pokedexProofReceipts002,
                            CryPlayback = _cries001?.Receipts001
                        }, new JsonSerializerOptions { WriteIndented = true });
                    GD.Print("POKEDEX002 PASS normal Continue and menu inputs.");
                    _finishing = true;
                    GetTree().Quit();
                    return;
            }
            _pokedexProofStep002++;

            void Require(PokedexPage002 page)
            {
                dex = menu.Snapshot.Pokedex;
                if (dex?.Page != page) throw new InvalidOperationException($"Expected Pokédex page {page}; observed {dex?.Page}.");
            }
        }
        catch (Exception ex) { Fail(ex); }
    }

    private async void CapturePokedexProof002(string label, PokedexView002? view)
    {
        _pokedexProofCapturePending002 = true;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Directory.CreateDirectory(_evidence!);
        string path = Path.Combine(_evidence!, label + ".png");
        using var frame = _viewport.GetTexture().GetImage();
        if (File.Exists(path) || frame.SavePng(path) != Error.Ok) throw new IOException("Cannot save private Pokédex screenshot.");
        _pokedexProofReceipts002.Add(new { Label = label, Page = view?.Page.ToString(), view?.Selection,
            view?.Seen, view?.Caught, view?.Info?.NationalNumber,
            Sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) });
        _pokedexProofCapturePending002 = false;
    }
}
#endif

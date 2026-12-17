#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private CampaignClockSnapshot? _pokedexFieldClockStart;

    private string PokedexDomain()
    {
        var campaign = _session.CaptureCampaignTimeline();
        // RTC keeps advancing while the modal owns field input. Compare its
        // unchanged UTC offset and berry cursor, then verify the elapsed delta.
        return JsonSerializer.Serialize(new
        {
            Save = _session.CaptureGameSave(), Campaign = campaign with
            {
                Clock = campaign.Clock with
                {
                    AbsoluteSeconds = campaign.Clock.AbsoluteSeconds - campaign.Clock.HostUtcSeconds,
                    HostUtcSeconds = 0
                }
            },
            Acquisition = _session.GameState.CampaignServices!.Acquisition!.Capture()
        });
    }

    private bool ValidPokedexClock(CampaignClockSnapshot end)
    {
        var start = _pokedexFieldClockStart!;
        return end.AbsoluteSeconds - start.AbsoluteSeconds == end.HostUtcSeconds - start.HostUtcSeconds &&
            end.LastBerryUpdateMinute == start.LastBerryUpdateMinute;
    }

    private void DrivePokedexFieldOnly(CampaignMenuSession menu)
    {
        if (menu.Snapshot.Pokedex?.InfoTransition is { } close)
        {
            if (close.Kind != PokedexInfoTransitionKind.Close)
                throw new InvalidOperationException("Unexpected info transition in the field-only proof.");
            _pokedexFieldSamples.Add(new
            {
                Phase = "DexOut", close.Tick, BackgroundFade = close.BackgroundFade,
                SpriteFade = close.OtherSpriteFade, Page = menu.Snapshot.Pokedex.Page.ToString(),
                MusicGain = _sourceSounds?.MusicGain
            });
            return;
        }
        if (_pokedexProofCapturePending || _pokedexProofFrame % 12 != 0) return;
        switch (_pokedexProofStep)
        {
            case 0:
                if (_session.SaveBlockedReason is not null) return;
                _pokedexFieldClockStart = _session.Events!.ClockState.Capture();
                _pokedexProofDomain = PokedexDomain();
                _pokedexProofSave = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile)));
                TrainerProofKey(Key.Enter);
                if (menu.Snapshot.Entries[0] != "POKéDEX")
                    throw new InvalidOperationException("The legal save has no received Pokédex.");
                CapturePokedexProof("field-menu", null);
                break;
            case 1:
                if (menu.Page == "Pause") { TrainerProofKey(Key.Z); return; }
                if (menu.Snapshot.Pokedex is not { Page: PokedexPage.List, Seen: > 0 } dex)
                    throw new InvalidOperationException("The field entry did not open its actual history.");
                CapturePokedexProof("field-dex-ready", dex);
                break;
            case 2:
                TrainerProofKey(Key.X);
                break;
            case 3:
                if (menu.Page != "Pause" || menu.Snapshot.Entries[menu.Snapshot.Selection] != "POKéDEX")
                    throw new InvalidOperationException("The original field cursor was not restored.");
                CapturePokedexProof("field-menu-returned", null);
                break;
            case 4:
                TrainerProofKey(Key.X);
                var clockEnd = _session.Events!.ClockState.Capture();
                var start = _pokedexFieldClockStart!;
                bool clockValid = ValidPokedexClock(clockEnd);
                if (menu.IsOpen || _productPause || _session.SaveBlockedReason is not null ||
                    _dexFieldMaterials.Count != 0 || PokedexDomain() != _pokedexProofDomain ||
                    !clockValid ||
                    Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))) != _pokedexProofSave)
                    throw new InvalidOperationException("The modal retained input, palette or changed campaign state.");
                using (var output = File.Open(Path.Combine(_evidence!, "pokedex-field-only002-result.json"), FileMode.CreateNew))
                    JsonSerializer.Serialize(output, new
                    {
                        Status = "PASS_DIRECTED_NORMAL_CONTINUE_INPUTS", CappedFps = Engine.MaxFps,
                        SaveSha256 = _pokedexProofSave, DomainUnchanged = true, RngUnchanged = true,
                        ClockStart = start, ClockEnd = clockEnd, ClockElapsedValid = clockValid,
                        FieldTransitions = _pokedexFieldSamples, Pages = _pokedexProofReceipts,
                        AutonomousGameplay = "NOT_TESTED"
                    }, new JsonSerializerOptions { WriteIndented = true });
                GD.Print("POKEDEX_FIELD002 PASS");
                FinishPokedexProcess();
                return;
        }
        _pokedexProofStep++;
    }
}
#endif

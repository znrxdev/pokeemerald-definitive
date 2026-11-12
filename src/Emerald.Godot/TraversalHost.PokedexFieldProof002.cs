#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private CampaignClockStateV2? _pokedexFieldClockStart002;

    private void DrivePokedexFieldOnly002(CampaignMenuSession001 menu)
    {
        string Domain()
        {
            var campaign = _session.CaptureCampaignStateV2();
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
                Acquisition = _session.GameState.CampaignServices005!.Acquisition006!.Capture()
            });
        }
        if (menu.Snapshot.Pokedex?.InfoTransition002 is { } close)
        {
            if (close.Kind != PokedexInfoTransitionKind002.Close)
                throw new InvalidOperationException("Unexpected info transition in the field-only proof.");
            _pokedexFieldSamples002.Add(new
            {
                Phase = "DexOut", close.Tick, BackgroundFade = close.BackgroundFade,
                SpriteFade = close.OtherSpriteFade, Page = menu.Snapshot.Pokedex.Page.ToString(),
                MusicGain = _sourceSounds005?.MusicGain008
            });
            return;
        }
        if (_pokedexProofCapturePending002 || _pokedexProofFrame002 % 12 != 0) return;
        switch (_pokedexProofStep002)
        {
            case 0:
                if (_session.SaveBlockedReason is not null) return;
                _pokedexFieldClockStart002 = _session.Events!.ClockState.Capture002();
                _pokedexProofDomain002 = Domain();
                _pokedexProofSave002 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile)));
                TrainerProofKey(Key.Enter);
                if (menu.Snapshot.Entries[0] != "POKéDEX")
                    throw new InvalidOperationException("The legal save has no received Pokédex.");
                CapturePokedexProof002("field-menu", null);
                break;
            case 1:
                if (menu.Page == "Pause") { TrainerProofKey(Key.Z); return; }
                if (menu.Snapshot.Pokedex is not { Page: PokedexPage002.List, Seen: > 0 } dex)
                    throw new InvalidOperationException("The field entry did not open its actual history.");
                CapturePokedexProof002("field-dex-ready", dex);
                break;
            case 2:
                TrainerProofKey(Key.X);
                break;
            case 3:
                if (menu.Page != "Pause" || menu.Snapshot.Entries[menu.Snapshot.Selection] != "POKéDEX")
                    throw new InvalidOperationException("The original field cursor was not restored.");
                CapturePokedexProof002("field-menu-returned", null);
                break;
            case 4:
                TrainerProofKey(Key.X);
                var clockEnd = _session.Events!.ClockState.Capture002();
                var start = _pokedexFieldClockStart002!;
                bool clockValid = clockEnd.AbsoluteSeconds - start.AbsoluteSeconds ==
                    clockEnd.HostUtcSeconds - start.HostUtcSeconds &&
                    clockEnd.LastBerryUpdateMinute == start.LastBerryUpdateMinute;
                if (menu.IsOpen || _productPause || _session.SaveBlockedReason is not null ||
                    _dexFieldMaterials002.Count != 0 || Domain() != _pokedexProofDomain002 ||
                    !clockValid ||
                    Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))) != _pokedexProofSave002)
                    throw new InvalidOperationException("The modal retained input, palette or changed campaign state.");
                using (var output = File.Open(Path.Combine(_evidence!, "pokedex-field-only002-result.json"), FileMode.CreateNew))
                    JsonSerializer.Serialize(output, new
                    {
                        Status = "PASS_DIRECTED_NORMAL_CONTINUE_INPUTS", CappedFps = Engine.MaxFps,
                        SaveSha256 = _pokedexProofSave002, DomainUnchanged = true, RngUnchanged = true,
                        ClockStart = start, ClockEnd = clockEnd, ClockElapsedValid = clockValid,
                        FieldTransitions = _pokedexFieldSamples002, Pages = _pokedexProofReceipts002,
                        AutonomousGameplay = "NOT_TESTED"
                    }, new JsonSerializerOptions { WriteIndented = true });
                GD.Print("POKEDEX_FIELD002 PASS");
                FinishPokedexProcess002();
                return;
        }
        _pokedexProofStep002++;
    }
}
#endif

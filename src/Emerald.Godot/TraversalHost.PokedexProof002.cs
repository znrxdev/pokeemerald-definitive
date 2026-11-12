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
    private readonly List<object> _pokedexInfoOpeningSamples002 = [];
    private readonly List<object> _pokedexInfoNavigationSamples002 = [];
    private int _pokedexInfoScrollStep002;
    private readonly List<object> _pokedexSubPageSamples002 = [];
    private readonly HashSet<int> _pokedexSubPageCaptured002 = [];
    private int _pokedexSubPageLeg002;
    private readonly List<object> _pokedexSearchTransitionSamples002 = [];
    private readonly List<object> _pokedexSearchProgressSamples002 = [];
    private readonly HashSet<int> _pokedexSearchWaitCaptured002 = [];
    private int _pokedexSearchLeg002, _pokedexSearchStep002;
    private readonly List<object> _pokedexCryReplaySamples002 = [];
    private bool _pokedexCryIdleCaptured002;
    private ulong _pokedexCryStartFrame002;
    private ulong? _pokedexCryExitStopFrame002;
    private ulong? _pokedexCryExitStartFrame002;
    private readonly List<object> _pokedexCryVisualSamples002 = [];
    private readonly HashSet<string> _pokedexCryVisualCaptures002 = [];
    private readonly List<object> _pokedexFieldSamples002 = [];
    private readonly HashSet<string> _pokedexFieldCaptured002 = [];
    private readonly HashSet<int> _pokedexAreaCaptured002 = [];
    private readonly Stopwatch _pokedexProofClock002 = new();
    private ulong _pokedexProofProcessFrames002;

    private void DrivePokedexProof002()
    {
        _pokedexProofEnabled002 ??= OS.GetCmdlineUserArgs().Contains("--pokedex-proof002");
        if (_pokedexProofEnabled002 == true && OS.GetCmdlineUserArgs().Contains("--pokedex-held-scroll002"))
        {
            DrivePokedexHeldScroll002();
            return;
        }
        if (_pokedexProofEnabled002 != true) return;
        try
        {
            int budget = OS.GetCmdlineUserArgs().Contains("--pokedex-waveform002") ? 2016 : 1760;
            if (++_pokedexProofFrame002 > budget)
                throw new InvalidOperationException($"Pokédex proof exceeded its step budget at phase {_pokedexProofStep002}.");
            if (!_normalCampaign || _evidence is null || _session.Events?.Menus001 is not { } menu)
                throw new InvalidOperationException("Pokédex proof needs normal Continue, private save and evidence paths.");
            if (ObservePokedexFieldProof002(menu)) return;
            if (OS.GetCmdlineUserArgs().Contains("--pokedex-field-only002"))
            {
                DrivePokedexFieldOnly002(menu);
                return;
            }
            string? preferencesPhase=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--pokedex-preferences-phase002="))?.Split('=',2)[1];
            if(preferencesPhase is not null)
            {
                if (_pokedexProofCapturePending002) return;
                DrivePokedexPreferences002(preferencesPhase,menu);return;
            }
            bool replayCry = OS.GetCmdlineUserArgs().Contains("--pokedex-cry-replay002");
            string Domain() => JsonSerializer.Serialize(new
            {
                Save = _session.CaptureGameSave(), Campaign = _session.CaptureCampaignState(),
                Acquisition = _session.GameState.CampaignServices005!.Acquisition006!.Capture()
            });
            var dex = menu.Snapshot.Pokedex;
            if (dex?.InfoTransition002 is { } opening)
            {
                if (opening.Kind == PokedexInfoTransitionKind002.Close)
                {
                    _pokedexFieldSamples002.Add(new { Phase = "DexOut", opening.Tick,
                        BackgroundFade = opening.BackgroundFade, SpriteFade = opening.OtherSpriteFade,
                        Page = dex.Page.ToString(), MusicGain = _sourceSounds005?.MusicGain008 });
                    return;
                }
                string origin = dex.SearchResults ? "results" : "list";
                if (opening.Kind == PokedexInfoTransitionKind002.Open)
                {
                    _pokedexInfoOpeningSamples002.Add(new { Origin = origin, Phase = opening.Phase.ToString(),
                        opening.Tick, opening.CenterX, opening.CenterY, opening.BackgroundFade, opening.OtherSpriteFade,
                        dex.CrySequence, CryPlaying = _cries001?.PokedexCryPlaying002 == true });
                    if (opening.Tick == 50 && !_pokedexProofCapturePending002)
                        CapturePokedexProof002("info-opening-" + origin, dex);
                }
                else if (opening.Kind == PokedexInfoTransitionKind002.SubPage)
                {
                    if (opening.Tick == 2) _pokedexSubPageLeg002++;
                    _pokedexSubPageSamples002.Add(new { Leg = _pokedexSubPageLeg002, Origin = origin,
                        Page = dex.Page.ToString(), Destination = opening.Destination.ToString(), Phase = opening.Phase.ToString(),
                        opening.Tick, opening.BackgroundFade, opening.OtherSpriteFade, opening.DestinationBar,
                        opening.DestinationLoading, dex.InfoTab, dex.CrySequence,
                        MusicPaused = _sourceSounds005?.PokedexBgmPaused002 == true });
                    if (opening.DestinationBar && !_pokedexProofCapturePending002 &&
                        _pokedexSubPageCaptured002.Add(_pokedexSubPageLeg002))
                        CapturePokedexProof002("info-tab-" + _pokedexSubPageLeg002 + "-load", dex);
                }
                else if (opening.Kind == PokedexInfoTransitionKind002.SearchScreen)
                {
                    if (opening.Tick == 2) _pokedexSearchLeg002++;
                    _pokedexSearchTransitionSamples002.Add(new { Leg = _pokedexSearchLeg002, Page = dex.Page.ToString(),
                        Destination = opening.Destination.ToString(), Phase = opening.Phase.ToString(),
                        opening.Tick, opening.BackgroundFade, opening.OtherSpriteFade, dex.Selection, dex.WheelRotation002 });
                }
                else
                {
                    string kind = opening.Kind == PokedexInfoTransitionKind002.Scroll ? "scroll" : "return";
                    string leg = kind == "scroll" ? _pokedexInfoScrollStep002.ToString() : origin;
                    _pokedexInfoNavigationSamples002.Add(new { Kind = kind, Leg = leg, Origin = origin,
                        Phase = opening.Phase.ToString(), Page = dex.Page.ToString(), opening.Tick,
                        opening.BackgroundFade, opening.OtherSpriteFade, dex.Selection, dex.WheelRotation002,
                        dex.InfoTab, NationalNumber = dex.Info?.NationalNumber, dex.CrySequence,
                        CryPlaying = _cries001?.PokedexCryPlaying002 == true });
                    if (opening.Tick == 24 && !_pokedexProofCapturePending002)
                        CapturePokedexProof002("info-" + kind + "-" + leg + "-load", dex);
                }
                return;
            }
            if (dex?.Search is { Progress: not PokedexSearchProgress002.Editing } search)
            {
                _pokedexSearchProgressSamples002.Add(new { Step = _pokedexSearchStep002, Progress = search.Progress.ToString(),
                    search.Notice, EffectsBusy = _session.Events!.Sounds!.Playback().EffectsBusy, Rows = dex.Rows.Count });
                if (search.Progress == PokedexSearchProgress002.Searching && !_pokedexProofCapturePending002 &&
                    _pokedexSearchWaitCaptured002.Add(_pokedexSearchStep002))
                {
                    CapturePokedexProof002("search-wait-" + _pokedexSearchStep002, dex);
                    return;
                }
            }
            if (_pokedexProofCapturePending002) return;
            if (_pokedexProofFrame002 % 12 != 0 && !(replayCry && _pokedexProofStep002 is 5 or 6)) return;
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
                    if (menu.Page == "Pause") { TrainerProofKey(Key.Z); return; }
                    Require(PokedexPage002.List);
                    if (dex!.Seen != 6 || dex.Caught != 2 || dex.Rows[0].Name != "Treecko" || !dex.Rows[0].Caught)
                        throw new InvalidOperationException("Original prior campaign history did not reach the Pokédex.");
                    CapturePokedexProof002("hoenn-list", dex);
                    break;
                case 2:
                    if (dex?.Page == PokedexPage002.List)
                    {
                        TrainerProofKey(Key.Z);
                        return;
                    }
                    Require(PokedexPage002.Info);
                    if (dex!.Info is not { Category: "Wood Gecko", HeightDecimeters: 5, WeightHectograms: 50 })
                        throw new InvalidOperationException("Treecko entry differs from the source fixture.");
                    CapturePokedexProof002("treecko-info", dex);
                    break;
                case 3:
                    if (dex?.Page == PokedexPage002.Area)
                    {
                        if (dex.Habitat is not { Cells.Count: 0, Markers.Count: 0 })
                            throw new InvalidOperationException("Treecko has an unexpected Hoenn wild area.");
                        CapturePokedexProof002("treecko-area-unknown", dex);
                        break;
                    }
                    Require(PokedexPage002.Info);
                    if (_pokedexInfoScrollStep002 == 0)
                    {
                        TrainerProofKey(Key.Right);
                        _pokedexInfoScrollStep002 = 1;
                        TrainerProofKey(Key.Down);
                        return;
                    }
                    if (_pokedexInfoScrollStep002 == 1)
                    {
                        if (dex!.Info?.NationalNumber != 255 || dex.Selection != 3 || dex.WheelRotation002 != 80 || dex.InfoTab != 1)
                            throw new InvalidOperationException("The next seen entry must skip two unknown rows and keep its tab.");
                        _pokedexInfoScrollStep002 = 2;
                        TrainerProofKey(Key.Up);
                        return;
                    }
                    if (dex!.Info?.NationalNumber != 252 || dex.Selection != 0 || dex.WheelRotation002 != 64 || dex.InfoTab != 1)
                        throw new InvalidOperationException("Return to Treecko did not preserve the list position and tab.");
                    TrainerProofKey(Key.Left);
                    TrainerProofKey(Key.Z);
                    return;
                case 4:
                    if (dex?.Page == PokedexPage002.Area)
                    {
                        TrainerProofKey(Key.Right);
                        return;
                    }
                    Require(PokedexPage002.Cry);
                    if (replayCry)
                    {
                        if (!_pokedexCryIdleCaptured002)
                        {
                            _pokedexCryIdleCaptured002 = true;
                            CapturePokedexProof002("treecko-cry-idle", dex);
                            return;
                        }
                        _pokedexCryStartFrame002 = Engine.GetPhysicsFrames();
                        RecordCryReplay002("idle", menu);
                    }
                    TrainerProofKey(Key.Z);
                    if (replayCry) RecordCryReplay002("play", menu);
                    break;
                case 5:
                    Require(PokedexPage002.Cry);
                    if (replayCry)
                    {
                        ulong elapsed = Engine.GetPhysicsFrames() - _pokedexCryStartFrame002;
                        switch (elapsed)
                        {
                            case 1:
                            case 3:
                                TrainerProofKey(Key.Z);
                                RecordCryReplay002("cooldown", menu);
                                break;
                            case 4:
                                TrainerProofKey(Key.Z);
                                RecordCryReplay002("stop", menu);
                                break;
                            case 5:
                                RecordCryReplay002("waiting", menu);
                                TrainerProofKey(Key.Z);
                                RecordCryReplay002("pending", menu);
                                break;
                            case 6:
                                RecordCryReplay002("restart", menu);
                                break;
                        }
                        if (elapsed < 9) return;
                    }
                    if (OS.GetCmdlineUserArgs().Contains("--pokedex-waveform002"))
                    {
                        ulong elapsed = Engine.GetPhysicsFrames() - _pokedexCryStartFrame002;
                        if (elapsed == 9 && _pokedexCryVisualCaptures002.Add("active"))
                        {
                            CapturePokedexProof002("treecko-cry", dex);
                            return;
                        }
                        if (elapsed < 150) return;
                        if (_pokedexCryVisualCaptures002.Add("finished"))
                        {
                            CapturePokedexProof002("treecko-cry-finished", dex);
                            return;
                        }
                    }
                    if (_servicesOverlay001?.PokedexCryVisual002 is not { Ticks: > 0 } ||
                        _cries001?.Receipts001.Count < 2)
                        throw new InvalidOperationException("Original cry did not provide playback and a PCM waveform.");
                    if (!OS.GetCmdlineUserArgs().Contains("--pokedex-waveform002"))
                        CapturePokedexProof002("treecko-cry", dex);
                    break;
                case 6:
                    if (dex?.Page == PokedexPage002.Cry)
                    {
                        if (OS.GetCmdlineUserArgs().Contains("--pokedex-waveform002"))
                        {
                            if (_pokedexCryExitStartFrame002 is null)
                            {
                                TrainerProofKey(Key.Z);
                                _pokedexCryExitStartFrame002 = Engine.GetPhysicsFrames();
                                RecordCryReplay002("play-before-exit", menu);
                                return;
                            }
                            if (Engine.GetPhysicsFrames() - _pokedexCryExitStartFrame002 < 4) return;
                        }
                        if (replayCry && _pokedexCryExitStopFrame002 is null)
                        {
                            TrainerProofKey(Key.Z);
                            _pokedexCryExitStopFrame002 = Engine.GetPhysicsFrames();
                            RecordCryReplay002("stop-before-exit", menu);
                            return;
                        }
                        TrainerProofKey(Key.Right);
                        if (replayCry) RecordCryReplay002("exit", menu);
                        return;
                    }
                    Require(PokedexPage002.Size);
                    if (replayCry) RecordCryReplay002("size", menu);
                    CapturePokedexProof002("treecko-size", dex);
                    break;
                case 7:
                    if (dex?.Page is PokedexPage002.Size or PokedexPage002.Info)
                    {
                        TrainerProofKey(Key.X);
                        return;
                    }
                    if (dex?.Page == PokedexPage002.List)
                    {
                        TrainerProofKey(Key.Shift);
                        return;
                    }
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
                    if (dex?.Page == PokedexPage002.Search)
                    {
                        if (dex.Search?.Progress == PokedexSearchProgress002.Searching) return;
                        switch (_pokedexSearchStep002)
                        {
                            case 0:
                                TrainerProofKey(Key.Down); // ABC has no matches in the legal save.
                                TrainerProofKey(Key.Z);
                                for (int i = 0; i < 4; i++) TrainerProofKey(Key.Down);
                                _pokedexSearchStep002 = 1;
                                TrainerProofKey(Key.Z);
                                return;
                            case 1:
                                if (dex.Search?.Progress != PokedexSearchProgress002.NoMatches)
                                    throw new InvalidOperationException("Expected the original no-match prompt.");
                                TrainerProofKey(Key.X);
                                if (menu.Snapshot.Pokedex!.Search?.Progress != PokedexSearchProgress002.NoMatches)
                                    throw new InvalidOperationException("B dismissed a search result before confirmation.");
                                CapturePokedexProof002("search-no-matches", dex);
                                _pokedexSearchStep002 = 2;
                                return;
                            case 2:
                                TrainerProofKey(Key.Z);
                                for (int i = 0; i < 4; i++) TrainerProofKey(Key.Up);
                                TrainerProofKey(Key.Z);
                                TrainerProofKey(Key.Up);
                                TrainerProofKey(Key.Z);
                                for (int i = 0; i < 4; i++) TrainerProofKey(Key.Down);
                                _pokedexSearchStep002 = 3;
                                TrainerProofKey(Key.Z);
                                return;
                            case 3:
                                if (dex.Search?.Progress != PokedexSearchProgress002.Complete)
                                    throw new InvalidOperationException("Expected the original search completion prompt.");
                                CapturePokedexProof002("search-completed", dex);
                                _pokedexSearchStep002 = 4;
                                return;
                            case 4:
                                TrainerProofKey(Key.Z);
                                return;
                        }
                    }
                    Require(PokedexPage002.Results);
                    if (dex!.Rows.Count != 6 || dex.Rows.Any(row => !row.Seen))
                        throw new InvalidOperationException("Search results leaked unseen rows or omitted discovered entries.");
                    CapturePokedexProof002("search-results", dex);
                    break;
                case 10:
                    if (dex?.Page == PokedexPage002.Area)
                    {
                        if (dex.Habitat is not { Cells.Count: > 0 })
                            throw new InvalidOperationException("Poochyena has no original habitat highlight.");
                        if (OS.GetCmdlineUserArgs().Contains("--pokedex-field-habitat002"))
                        {
                            foreach (int tick in new[] { 32, 64, 96, 128 })
                                if (dex.AreaGlow002!.Tick >= tick && _pokedexAreaCaptured002.Add(tick))
                                {
                                    CapturePokedexProof002("poochyena-glow-" + tick, dex);
                                    return;
                                }
                            if (dex.AreaGlow002!.Tick < 130) return;
                        }
                        CapturePokedexProof002("poochyena-area", dex);
                        break;
                    }
                    if (dex?.Page == PokedexPage002.Results)
                    {
                        TrainerProofKey(dex.Rows[dex.Selection].NationalNumber == 261 ? Key.Z : Key.Down);
                        return;
                    }
                    Require(PokedexPage002.Info);
                    if (dex!.InfoTab != 2)
                        throw new InvalidOperationException("The Size tab should persist when opening the next info page.");
                    TrainerProofKey(Key.Left);
                    TrainerProofKey(Key.Left);
                    TrainerProofKey(Key.Z);
                    return;
                case 11:
                    if (menu.IsOpen)
                    {
                        TrainerProofKey(Key.X);
                        return;
                    }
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
                            CryPlayback = _cries001?.Receipts001, InfoOpenings = _pokedexInfoOpeningSamples002,
                            InfoNavigation = _pokedexInfoNavigationSamples002, SubPages = _pokedexSubPageSamples002,
                            SearchTransitions = _pokedexSearchTransitionSamples002, SearchProgress = _pokedexSearchProgressSamples002,
                            CryReplay = _pokedexCryReplaySamples002, CryVisual = _pokedexCryVisualSamples002,
                            FieldTransitions = _pokedexFieldSamples002
                        }, new JsonSerializerOptions { WriteIndented = true });
                    GD.Print("POKEDEX002 PASS normal Continue and menu inputs.");
                    FinishPokedexProcess002();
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

    private bool ObservePokedexFieldProof002(CampaignMenuSession001 menu)
    {
        if (menu.Snapshot.PokedexFieldTransition002 is not { } field) return false;
        _pokedexFieldSamples002.Add(new
        {
            Phase = field.Phase.ToString(), field.Tick, field.BackgroundFade, field.SpriteFade,
            field.NaturalLight, field.ReduceMusic, Page = menu.Page, MusicGain = _sourceSounds005?.MusicGain008
        });
        string key = field.Phase + "-" + field.BackgroundFade + "-" + field.SpriteFade;
        bool capture = field.Phase is PokedexFieldPhase002.LoadingDex or PokedexFieldPhase002.RestoringField ||
            field.BackgroundFade is 8 or 0 && field.Phase != PokedexFieldPhase002.DexIn;
        if (capture && !_pokedexProofCapturePending002 && _pokedexFieldCaptured002.Add(key))
            CapturePokedexProof002("field-fade-" + key, menu.Snapshot.Pokedex);
        return true;
    }

    private void RecordCryReplay002(string step, CampaignMenuSession001 menu)
    {
        var view = menu.Snapshot.Pokedex!;
        _pokedexCryReplaySamples002.Add(new
        {
            Step = step, Tick = Engine.GetPhysicsFrames() - _pokedexCryStartFrame002,
            Page = view.Page.ToString(), view.CrySequence, view.CryStopSequence002, view.CryArrowActive002,
            Playing = _cries001?.PokedexCryPlaying002 == true,
            MusicPaused = _sourceSounds005?.PokedexBgmPaused002 == true
        });
    }

    private void RecordPokedexCryVisual002(string operation, bool playing = false, byte[]? samples = null, bool restart = false)
    {
        if (!OS.GetCmdlineUserArgs().Contains("--pokedex-waveform002") ||
            _servicesOverlay001?.PokedexCryVisual002 is not { } visual) return;
        _pokedexCryVisualSamples002.Add(new
        {
            Operation = operation, visual.Ticks, visual.Head, visual.CryState,
            visual.Rotation, visual.NeedleX, visual.NeedleY,
            IndexSHA256 = Convert.ToHexString(SHA256.HashData(visual.Pixels)),
            Playing = playing, Samples = samples, Restart = restart,
            Cursor = _cries001?.PokedexSampleCursor002,
            MixRate = _cries001?.PokedexSampleMixRate002
        });
    }

    private void DrivePokedexPreferences002(string phase,CampaignMenuSession001 menu)
    {
        if(phase is not("write" or "read"))throw new ArgumentException("Unknown Pokédex preferences proof phase.");
        if(_pokedexProofFrame002%12!=0)return;
        if (menu.Snapshot.Pokedex?.InfoTransition002 is not null) return;
        if(_pokedexProofStep002==0)
        {
            if(_session.SaveBlockedReason is not null)return;
            _pokedexProofDomain002=PersistentFingerprint(_session);
            _pokedexProofSave002=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile)));
            if(phase=="read"&&_session.GameState.PokedexPreferences002 is not {Order:PokedexOrder002.Alphabetical})
                throw new InvalidDataException("Continue did not restore the saved alphabetical preference.");
            TrainerProofKey(Key.Enter);
        }
        else if(_pokedexProofStep002==1)
        {
            if (menu.Page == "Pause") { TrainerProofKey(Key.Z); return; }
            RequireDex(PokedexPage002.List);
            var view=menu.Snapshot.Pokedex!;
            if(view.Seen!=6||view.Caught!=2)throw new InvalidDataException("Historical legal discovery records changed.");
            if(phase=="read"&&view.Settings.Order!=PokedexOrder002.Alphabetical)
                throw new InvalidDataException("Restored menu did not use its new Application owner.");
            CapturePokedexProof002("preferences-"+phase+"-opened",view);
        }
        else if(phase=="read")
        {
            if(_pokedexProofStep002==2)
            {
                if (menu.Page == "Pokedex") { TrainerProofKey(Key.X); return; }
                TrainerProofKey(Key.X);
            }
            else
            {
                if(menu.IsOpen||_productPause||_session.SaveBlockedReason is not null)return;
                if(_pokedexProofSave002!=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))))
                    throw new InvalidDataException("Read-only navigation changed the saved file.");
                FinishPreferences();return;
            }
        }
        else switch(_pokedexProofStep002)
        {
            case 2:
                if (menu.Snapshot.Pokedex?.Page == PokedexPage002.List) { TrainerProofKey(Key.Shift); return; }
                RequireDex(PokedexPage002.Search);
                break;
            case 3:TrainerProofKey(Key.Right);break; // SWITCH
            case 4:TrainerProofKey(Key.Z);break; // ORDER field
            case 5:TrainerProofKey(Key.Z);break; // choices
            case 6:TrainerProofKey(Key.Down);TrainerProofKey(Key.Z);break; // alphabetical
            case 7:
                if (menu.Snapshot.Pokedex?.Page == PokedexPage002.Search)
                { TrainerProofKey(Key.Down); TrainerProofKey(Key.Z); return; }
                RequireDex(PokedexPage002.List);
                if(menu.Snapshot.Pokedex!.Settings.Order!=PokedexOrder002.Alphabetical)
                    throw new InvalidDataException("Source SWITCH did not commit alphabetical order.");
                CapturePokedexProof002("preferences-write-alphabetical",menu.Snapshot.Pokedex);
                break;
            case 8:TrainerProofKey(Key.X);break;
            case 9:
                int save=menu.Snapshot.Entries.ToList().IndexOf("SAVE");
                if(save<0)throw new InvalidDataException("The normal field menu has no SAVE.");
                for(int i=0;i<12&&menu.Snapshot.Selection!=save;i++)TrainerProofKey(Key.Down);
                TrainerProofKey(Key.Z);
                if(_sourceSave008!=SourceSavePhase.Confirm)throw new InvalidDataException("SAVE did not open its original confirmation.");
                CapturePokedexProof002("preferences-write-save-confirm",null);
                break;
            case 10:TrainerProofKey(Key.Z);break;
            case 11:
                if(_sourceSave008!=SourceSavePhase.Overwrite)throw new InvalidDataException("Expected same-adventure overwrite review.");
                TrainerProofKey(Key.Up);TrainerProofKey(Key.Z);break;
            case 12:
                if(_sourceSave008==SourceSavePhase.Writing||_sourceSounds005?.CuesBusy005==true)return;
                if(_sourceSave008!=SourceSavePhase.Success)throw new InvalidDataException("Original SAVE failed to publish V7.");
                CapturePokedexProof002("preferences-write-saved",null);
                TrainerProofKey(Key.Z);break;
            default:
                if(menu.IsOpen||_productPause||_session.SaveBlockedReason is not null)return;
                FinishPreferences();return;
        }
        _pokedexProofStep002++;

        void RequireDex(PokedexPage002 page)
        {
            if(menu.Snapshot.Pokedex?.Page!=page)throw new InvalidDataException("Unexpected Pokédex page during normal inputs.");
        }
        void FinishPreferences()
        {
            // Do not stop the process during the source SELECT/SAVE tail.
            if(_sourceSounds005?.CuesBusy005==true)return;
            if(PersistentFingerprint(_session)!=_pokedexProofDomain002)
                throw new InvalidDataException("Preferences navigation changed the campaign domain or RNG.");
            using var document=JsonDocument.Parse(File.ReadAllBytes(SaveFile));
            if(document.RootElement.GetProperty("schemaVersion").GetInt32()!=7||
                document.RootElement.GetProperty("compatibility").GetString()!="canonical-domain-v7-pokedex-preferences-v1"||
                _session.GameState.PokedexPreferences002 is not {Mode:PokedexMode002.Regional,Order:PokedexOrder002.Alphabetical})
                throw new InvalidDataException("Explicit V7 preferences did not survive the tested boundary.");
            using var output=File.Open(Path.Combine(_evidence!,"pokedex-preferences002-result.json"),FileMode.CreateNew);
            JsonSerializer.Serialize(output,new
            {
                Status="PASS_DIRECTED_NORMAL_CONTINUE_MENU_SAVE",Phase=phase,Process=System.Environment.ProcessId,
                CappedFps=Engine.MaxFps,BeforeSaveSha256=_pokedexProofSave002,
                SaveSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))),
                DomainFingerprint=PersistentFingerprint(_session),DomainUnchanged=true,
                _session.GameState.RandomState,_session.GameState.PlayerIdentity,
                _session.GameState.PokedexPreferences002,
                Acquisition=_session.GameState.CampaignServices005!.Acquisition006!.Capture(),
                World=_session.WorldSnapshot,Pages=_pokedexProofReceipts002,
                GameplayAutonomy="NOT_TESTED",PrivatePartyOrFlagsInjected=false
            },new JsonSerializerOptions{WriteIndented=true});
            GD.Print("POKEDEX_PREFERENCES002 PASS "+phase);FinishPokedexProcess002();
        }
    }

    private async void FinishPokedexProcess002()
    {
        _finishing=true;
        try
        {
            // Same shutdown boundary as Surf/Wally proofs: stop the shared
            // audio owner before the final render/audio-server frames.
            _sourceSounds005?.PrepareProcessShutdown005();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            // Stop is queued to the audio server. Two render frames can be
            // shorter than its pending mix buffer, especially at60FPS.
            await ToSignal(GetTree().CreateTimer(0.2),SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch(Exception ex){Fail(ex);}
    }

    private async void CapturePokedexProof002(string label, PokedexView002? view)
    {
        _pokedexProofCapturePending002 = true;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Directory.CreateDirectory(_evidence!);
        string path = Path.Combine(_evidence!, label + ".png");
        using var frame = _viewport.GetTexture().GetImage();
        if (File.Exists(path) || frame.SavePng(path) != Error.Ok) throw new IOException("Cannot save private Pokédex screenshot.");
        var field = _servicesOverlay001?.PokedexFieldRenderedFrame002;
        var avatarCorner = _avatar.GetGlobalTransformWithCanvas() * _avatar.GetRect().Position;
        _pokedexProofReceipts002.Add(new { Label = label, Page = view?.Page.ToString(), view?.Selection,
            view?.Seen, view?.Caught, view?.Info?.NationalNumber,
            Sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))),
            CryVisual = view?.Page == PokedexPage002.Cry ? _servicesOverlay001?.PokedexCryRenderedFrame002 : null,
            AreaGlow = view?.Page == PokedexPage002.Area ? _servicesOverlay001?.PokedexAreaRenderedFrame002 : null,
            PlayerMarker = view?.PlayerMarker002,
            Field = field is null ? null : new
            {
                Phase = field.Phase.ToString(), field.Tick, field.BackgroundFade, field.SpriteFade,
                field.NaturalLight, field.ReduceMusic
            },
            AvatarSource = _avatar.Texture.ResourcePath,
            AvatarRegion = new[] { _avatar.RegionRect.Position.X, _avatar.RegionRect.Position.Y,
                _avatar.RegionRect.Size.X, _avatar.RegionRect.Size.Y },
            AvatarTopLeft = new[] { avatarCorner.X, avatarCorner.Y },
            _avatar.FlipH });
        _pokedexProofCapturePending002 = false;
    }
}
#endif

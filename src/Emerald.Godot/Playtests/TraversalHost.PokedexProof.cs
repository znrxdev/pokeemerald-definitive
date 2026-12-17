#if DEBUG
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private bool? _pokedexProofEnabled;
    private int _pokedexProofFrame, _pokedexProofStep;
    private string? _pokedexProofDomain, _pokedexProofSave;
    private bool _pokedexProofCapturePending;
    private readonly List<object> _pokedexProofReceipts = [];
    private readonly List<object> _pokedexInfoOpeningSamples = [];
    private readonly List<object> _pokedexInfoNavigationSamples = [];
    private int _pokedexInfoScrollStep;
    private readonly List<object> _pokedexSubPageSamples = [];
    private readonly HashSet<int> _pokedexSubPageCaptured = [];
    private int _pokedexSubPageLeg;
    private readonly List<object> _pokedexSearchTransitionSamples = [];
    private readonly List<object> _pokedexSearchProgressSamples = [];
    private readonly HashSet<int> _pokedexSearchWaitCaptured = [];
    private int _pokedexSearchLeg, _pokedexSearchStep;
    private readonly List<object> _pokedexCryReplaySamples = [];
    private bool _pokedexCryIdleCaptured;
    private ulong _pokedexCryStartFrame;
    private ulong? _pokedexCryExitStopFrame;
    private ulong? _pokedexCryExitStartFrame;
    private readonly List<object> _pokedexCryVisualSamples = [];
    private readonly HashSet<string> _pokedexCryVisualCaptures = [];
    private readonly List<object> _pokedexFieldSamples = [];
    private readonly HashSet<string> _pokedexFieldCaptured = [];
    private readonly HashSet<int> _pokedexAreaCaptured = [];
    private readonly Stopwatch _pokedexProofClock = new();
    private ulong _pokedexProofProcessFrames;

    private void DrivePokedexProof()
    {
        _pokedexProofEnabled ??= OS.GetCmdlineUserArgs().Contains("--pokedex-proof002");
        if (_pokedexProofEnabled == true && OS.GetCmdlineUserArgs().Contains("--pokedex-held-scroll002"))
        {
            DrivePokedexHeldScroll();
            return;
        }
        if (_pokedexProofEnabled != true) return;
        try
        {
            int budget = OS.GetCmdlineUserArgs().Contains("--pokedex-waveform002") ? 2016 : 1760;
            if (++_pokedexProofFrame > budget)
                throw new InvalidOperationException($"Pokédex proof exceeded its step budget at phase {_pokedexProofStep}.");
            if (!_normalCampaign || _evidence is null || _session.Events?.Menus is not { } menu)
                throw new InvalidOperationException("Pokédex proof needs normal Continue, private save and evidence paths.");
            if (ObservePokedexFieldProof(menu)) return;
            if (OS.GetCmdlineUserArgs().Contains("--pokedex-field-only002"))
            {
                DrivePokedexFieldOnly(menu);
                return;
            }
            string? preferencesPhase=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--pokedex-preferences-phase002="))?.Split('=',2)[1];
            if(preferencesPhase is not null)
            {
                if (_pokedexProofCapturePending) return;
                DrivePokedexPreferences(preferencesPhase,menu);return;
            }
            bool replayCry = OS.GetCmdlineUserArgs().Contains("--pokedex-cry-replay002");
            var dex = menu.Snapshot.Pokedex;
            if (dex?.InfoTransition is { } opening)
            {
                if (opening.Kind == PokedexInfoTransitionKind.Close)
                {
                    _pokedexFieldSamples.Add(new { Phase = "DexOut", opening.Tick,
                        BackgroundFade = opening.BackgroundFade, SpriteFade = opening.OtherSpriteFade,
                        Page = dex.Page.ToString(), MusicGain = _sourceSounds?.MusicGain });
                    return;
                }
                string origin = dex.SearchResults ? "results" : "list";
                if (opening.Kind == PokedexInfoTransitionKind.Open)
                {
                    _pokedexInfoOpeningSamples.Add(new { Origin = origin, Phase = opening.Phase.ToString(),
                        opening.Tick, opening.CenterX, opening.CenterY, opening.BackgroundFade, opening.OtherSpriteFade,
                        dex.CrySequence, CryPlaying = _cries?.PokedexCryPlaying == true });
                    if (opening.Tick == 50 && !_pokedexProofCapturePending)
                        CapturePokedexProof("info-opening-" + origin, dex);
                }
                else if (opening.Kind == PokedexInfoTransitionKind.SubPage)
                {
                    if (opening.Tick == 2) _pokedexSubPageLeg++;
                    _pokedexSubPageSamples.Add(new { Leg = _pokedexSubPageLeg, Origin = origin,
                        Page = dex.Page.ToString(), Destination = opening.Destination.ToString(), Phase = opening.Phase.ToString(),
                        opening.Tick, opening.BackgroundFade, opening.OtherSpriteFade, opening.DestinationBar,
                        opening.DestinationLoading, dex.InfoTab, dex.CrySequence,
                        MusicPaused = _sourceSounds?.PokedexBgmPaused == true });
                    if (opening.DestinationBar && !_pokedexProofCapturePending &&
                        _pokedexSubPageCaptured.Add(_pokedexSubPageLeg))
                        CapturePokedexProof("info-tab-" + _pokedexSubPageLeg + "-load", dex);
                }
                else if (opening.Kind == PokedexInfoTransitionKind.SearchScreen)
                {
                    if (opening.Tick == 2) _pokedexSearchLeg++;
                    _pokedexSearchTransitionSamples.Add(new { Leg = _pokedexSearchLeg, Page = dex.Page.ToString(),
                        Destination = opening.Destination.ToString(), Phase = opening.Phase.ToString(),
                        opening.Tick, opening.BackgroundFade, opening.OtherSpriteFade, dex.Selection, dex.WheelRotation });
                }
                else
                {
                    string kind = opening.Kind == PokedexInfoTransitionKind.Scroll ? "scroll" : "return";
                    string leg = kind == "scroll" ? _pokedexInfoScrollStep.ToString() : origin;
                    _pokedexInfoNavigationSamples.Add(new { Kind = kind, Leg = leg, Origin = origin,
                        Phase = opening.Phase.ToString(), Page = dex.Page.ToString(), opening.Tick,
                        opening.BackgroundFade, opening.OtherSpriteFade, dex.Selection, dex.WheelRotation,
                        dex.InfoTab, NationalNumber = dex.Info?.NationalNumber, dex.CrySequence,
                        CryPlaying = _cries?.PokedexCryPlaying == true });
                    if (opening.Tick == 24 && !_pokedexProofCapturePending)
                        CapturePokedexProof("info-" + kind + "-" + leg + "-load", dex);
                }
                return;
            }
            if (dex?.Search is { Progress: not PokedexSearchProgress.Editing } search)
            {
                _pokedexSearchProgressSamples.Add(new { Step = _pokedexSearchStep, Progress = search.Progress.ToString(),
                    search.Notice, EffectsBusy = _session.Events!.Sounds!.Playback().EffectsBusy, Rows = dex.Rows.Count });
                if (search.Progress == PokedexSearchProgress.Searching && !_pokedexProofCapturePending &&
                    _pokedexSearchWaitCaptured.Add(_pokedexSearchStep))
                {
                    CapturePokedexProof("search-wait-" + _pokedexSearchStep, dex);
                    return;
                }
            }
            if (_pokedexProofCapturePending) return;
            if (_pokedexProofFrame % 12 != 0 && !(replayCry && _pokedexProofStep is 5 or 6)) return;
            switch (_pokedexProofStep)
            {
                case 0:
                    if (_session.SaveBlockedReason is not null) return;
                    _pokedexProofClock.Start();
                    _pokedexProofProcessFrames = Engine.GetProcessFrames();
                    _pokedexFieldClockStart = _session.Events!.ClockState.Capture();
                    _pokedexProofDomain = PokedexDomain();
                    _pokedexProofSave = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile)));
                    TrainerProofKey(Key.Enter);
                    if (menu.Snapshot.Entries[0] != "POKéDEX") throw new InvalidOperationException("Pokédex menu grant missing.");
                    CapturePokedexProof("field-menu", null);
                    break;
                case 1:
                    if (menu.Page == "Pause") { TrainerProofKey(Key.Z); return; }
                    Require(PokedexPage.List);
                    if (dex!.Seen != 6 || dex.Caught != 2 || dex.Rows[0].Name != "Treecko" || !dex.Rows[0].Caught)
                        throw new InvalidOperationException("Original prior campaign history did not reach the Pokédex.");
                    CapturePokedexProof("hoenn-list", dex);
                    break;
                case 2:
                    if (dex?.Page == PokedexPage.List)
                    {
                        TrainerProofKey(Key.Z);
                        return;
                    }
                    Require(PokedexPage.Info);
                    if (dex!.Info is not { Category: "Wood Gecko", HeightDecimeters: 5, WeightHectograms: 50 })
                        throw new InvalidOperationException("Treecko entry differs from the source fixture.");
                    CapturePokedexProof("treecko-info", dex);
                    break;
                case 3:
                    if (dex?.Page == PokedexPage.Area)
                    {
                        if (dex.Habitat is not { Cells.Count: 0, Markers.Count: 0 })
                            throw new InvalidOperationException("Treecko has an unexpected Hoenn wild area.");
                        CapturePokedexProof("treecko-area-unknown", dex);
                        break;
                    }
                    Require(PokedexPage.Info);
                    if (_pokedexInfoScrollStep == 0)
                    {
                        TrainerProofKey(Key.Right);
                        _pokedexInfoScrollStep = 1;
                        TrainerProofKey(Key.Down);
                        return;
                    }
                    if (_pokedexInfoScrollStep == 1)
                    {
                        if (dex!.Info?.NationalNumber != 255 || dex.Selection != 3 || dex.WheelRotation != 80 || dex.InfoTab != 1)
                            throw new InvalidOperationException("The next seen entry must skip two unknown rows and keep its tab.");
                        _pokedexInfoScrollStep = 2;
                        TrainerProofKey(Key.Up);
                        return;
                    }
                    if (dex!.Info?.NationalNumber != 252 || dex.Selection != 0 || dex.WheelRotation != 64 || dex.InfoTab != 1)
                        throw new InvalidOperationException("Return to Treecko did not preserve the list position and tab.");
                    TrainerProofKey(Key.Left);
                    TrainerProofKey(Key.Z);
                    return;
                case 4:
                    if (dex?.Page == PokedexPage.Area)
                    {
                        TrainerProofKey(Key.Right);
                        return;
                    }
                    Require(PokedexPage.Cry);
                    if (replayCry)
                    {
                        if (!_pokedexCryIdleCaptured)
                        {
                            _pokedexCryIdleCaptured = true;
                            CapturePokedexProof("treecko-cry-idle", dex);
                            return;
                        }
                        _pokedexCryStartFrame = Engine.GetPhysicsFrames();
                        RecordCryReplay("idle", menu);
                    }
                    TrainerProofKey(Key.Z);
                    if (replayCry) RecordCryReplay("play", menu);
                    break;
                case 5:
                    Require(PokedexPage.Cry);
                    if (replayCry)
                    {
                        ulong elapsed = Engine.GetPhysicsFrames() - _pokedexCryStartFrame;
                        switch (elapsed)
                        {
                            case 1:
                            case 3:
                                TrainerProofKey(Key.Z);
                                RecordCryReplay("cooldown", menu);
                                break;
                            case 4:
                                TrainerProofKey(Key.Z);
                                RecordCryReplay("stop", menu);
                                break;
                            case 5:
                                RecordCryReplay("waiting", menu);
                                TrainerProofKey(Key.Z);
                                RecordCryReplay("pending", menu);
                                break;
                            case 6:
                                RecordCryReplay("restart", menu);
                                break;
                        }
                        if (elapsed < 9) return;
                    }
                    if (OS.GetCmdlineUserArgs().Contains("--pokedex-waveform002"))
                    {
                        ulong elapsed = Engine.GetPhysicsFrames() - _pokedexCryStartFrame;
                        if (elapsed == 9 && _pokedexCryVisualCaptures.Add("active"))
                        {
                            CapturePokedexProof("treecko-cry", dex);
                            return;
                        }
                        if (elapsed < 150) return;
                        if (_pokedexCryVisualCaptures.Add("finished"))
                        {
                            CapturePokedexProof("treecko-cry-finished", dex);
                            return;
                        }
                    }
                    if (_servicesOverlay?.PokedexCryVisual is not { Ticks: > 0 } ||
                        _cries?.Receipts.Count < 2)
                        throw new InvalidOperationException("Original cry did not provide playback and a PCM waveform.");
                    if (!OS.GetCmdlineUserArgs().Contains("--pokedex-waveform002"))
                        CapturePokedexProof("treecko-cry", dex);
                    break;
                case 6:
                    if (dex?.Page == PokedexPage.Cry)
                    {
                        if (OS.GetCmdlineUserArgs().Contains("--pokedex-waveform002"))
                        {
                            if (_pokedexCryExitStartFrame is null)
                            {
                                TrainerProofKey(Key.Z);
                                _pokedexCryExitStartFrame = Engine.GetPhysicsFrames();
                                RecordCryReplay("play-before-exit", menu);
                                return;
                            }
                            if (Engine.GetPhysicsFrames() - _pokedexCryExitStartFrame < 4) return;
                        }
                        if (replayCry && _pokedexCryExitStopFrame is null)
                        {
                            TrainerProofKey(Key.Z);
                            _pokedexCryExitStopFrame = Engine.GetPhysicsFrames();
                            RecordCryReplay("stop-before-exit", menu);
                            return;
                        }
                        TrainerProofKey(Key.Right);
                        if (replayCry) RecordCryReplay("exit", menu);
                        return;
                    }
                    Require(PokedexPage.Size);
                    if (replayCry) RecordCryReplay("size", menu);
                    CapturePokedexProof("treecko-size", dex);
                    break;
                case 7:
                    if (dex?.Page is PokedexPage.Size or PokedexPage.Info)
                    {
                        TrainerProofKey(Key.X);
                        return;
                    }
                    if (dex?.Page == PokedexPage.List)
                    {
                        TrainerProofKey(Key.Shift);
                        return;
                    }
                    Require(PokedexPage.Search);
                    CapturePokedexProof("search", dex);
                    break;
                case 8:
                    TrainerProofKey(Key.Down); // Search -> NAME
                    TrainerProofKey(Key.Z);
                    Require(PokedexPage.Search);
                    if (dex!.Search is not { Editing: true }) throw new InvalidOperationException("Search option list is not live.");
                    CapturePokedexProof("search-name-options", dex);
                    break;
                case 9:
                    if (dex?.Page == PokedexPage.Search)
                    {
                        if (dex.Search?.Progress == PokedexSearchProgress.Searching) return;
                        switch (_pokedexSearchStep)
                        {
                            case 0:
                                TrainerProofKey(Key.Down); // ABC has no matches in the legal save.
                                TrainerProofKey(Key.Z);
                                for (int i = 0; i < 4; i++) TrainerProofKey(Key.Down);
                                _pokedexSearchStep = 1;
                                TrainerProofKey(Key.Z);
                                return;
                            case 1:
                                if (dex.Search?.Progress != PokedexSearchProgress.NoMatches)
                                    throw new InvalidOperationException("Expected the original no-match prompt.");
                                TrainerProofKey(Key.X);
                                if (menu.Snapshot.Pokedex!.Search?.Progress != PokedexSearchProgress.NoMatches)
                                    throw new InvalidOperationException("B dismissed a search result before confirmation.");
                                CapturePokedexProof("search-no-matches", dex);
                                _pokedexSearchStep = 2;
                                return;
                            case 2:
                                TrainerProofKey(Key.Z);
                                for (int i = 0; i < 4; i++) TrainerProofKey(Key.Up);
                                TrainerProofKey(Key.Z);
                                TrainerProofKey(Key.Up);
                                TrainerProofKey(Key.Z);
                                for (int i = 0; i < 4; i++) TrainerProofKey(Key.Down);
                                _pokedexSearchStep = 3;
                                TrainerProofKey(Key.Z);
                                return;
                            case 3:
                                if (dex.Search?.Progress != PokedexSearchProgress.Complete)
                                    throw new InvalidOperationException("Expected the original search completion prompt.");
                                CapturePokedexProof("search-completed", dex);
                                _pokedexSearchStep = 4;
                                return;
                            case 4:
                                TrainerProofKey(Key.Z);
                                return;
                        }
                    }
                    Require(PokedexPage.Results);
                    if (dex!.Rows.Count != 6 || dex.Rows.Any(row => !row.Seen))
                        throw new InvalidOperationException("Search results leaked unseen rows or omitted discovered entries.");
                    CapturePokedexProof("search-results", dex);
                    break;
                case 10:
                    if (dex?.Page == PokedexPage.Area)
                    {
                        if (dex.Habitat is not { Cells.Count: > 0 })
                            throw new InvalidOperationException("Poochyena has no original habitat highlight.");
                        if (OS.GetCmdlineUserArgs().Contains("--pokedex-field-habitat002"))
                        {
                            foreach (int tick in new[] { 32, 64, 96, 128 })
                                if (dex.AreaGlow!.Tick >= tick && _pokedexAreaCaptured.Add(tick))
                                {
                                    CapturePokedexProof("poochyena-glow-" + tick, dex);
                                    return;
                                }
                            if (dex.AreaGlow!.Tick < 130) return;
                        }
                        CapturePokedexProof("poochyena-area", dex);
                        break;
                    }
                    if (dex?.Page == PokedexPage.Results)
                    {
                        TrainerProofKey(dex.Rows[dex.Selection].NationalNumber == 261 ? Key.Z : Key.Down);
                        return;
                    }
                    Require(PokedexPage.Info);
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
                        !ValidPokedexClock(_session.Events!.ClockState.Capture()) || PokedexDomain() != _pokedexProofDomain ||
                        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))) != _pokedexProofSave)
                        throw new InvalidOperationException("Pokédex navigation mutated saved campaign or did not release input.");
                    _pokedexProofClock.Stop();
                    using (var output = File.Open(Path.Combine(_evidence, "pokedex002-result.json"), FileMode.CreateNew))
                        JsonSerializer.Serialize(output, new
                        {
                            Status = "PASS_DIRECTED_NORMAL_CONTINUE_INPUTS", SaveSha256 = _pokedexProofSave,
                            DomainUnchanged = true, RngUnchanged = true, CappedFps = Engine.MaxFps,
                            ProcessFrames = Engine.GetProcessFrames() - _pokedexProofProcessFrames,
                            Seconds = _pokedexProofClock.Elapsed.TotalSeconds, Pages = _pokedexProofReceipts,
                            CryPlayback = _cries?.Receipts, InfoOpenings = _pokedexInfoOpeningSamples,
                            InfoNavigation = _pokedexInfoNavigationSamples, SubPages = _pokedexSubPageSamples,
                            SearchTransitions = _pokedexSearchTransitionSamples, SearchProgress = _pokedexSearchProgressSamples,
                            CryReplay = _pokedexCryReplaySamples, CryVisual = _pokedexCryVisualSamples,
                            FieldTransitions = _pokedexFieldSamples
                        }, new JsonSerializerOptions { WriteIndented = true });
                    GD.Print("POKEDEX002 PASS normal Continue and menu inputs.");
                    FinishPokedexProcess();
                    return;
            }
            _pokedexProofStep++;

            void Require(PokedexPage page)
            {
                dex = menu.Snapshot.Pokedex;
                if (dex?.Page != page) throw new InvalidOperationException($"Expected Pokédex page {page}; observed {dex?.Page}.");
            }
        }
        catch (Exception ex) { Fail(ex); }
    }

    private bool ObservePokedexFieldProof(CampaignMenuSession menu)
    {
        if (menu.Snapshot.PokedexFieldTransition is not { } field) return false;
        _pokedexFieldSamples.Add(new
        {
            Phase = field.Phase.ToString(), field.Tick, field.BackgroundFade, field.SpriteFade,
            field.NaturalLight, field.ReduceMusic, Page = menu.Page, MusicGain = _sourceSounds?.MusicGain
        });
        string key = field.Phase + "-" + field.BackgroundFade + "-" + field.SpriteFade;
        bool capture = field.Phase is PokedexFieldPhase.LoadingDex or PokedexFieldPhase.RestoringField ||
            field.BackgroundFade is 8 or 0 && field.Phase != PokedexFieldPhase.DexIn;
        if (capture && !_pokedexProofCapturePending && _pokedexFieldCaptured.Add(key))
            CapturePokedexProof("field-fade-" + key, menu.Snapshot.Pokedex);
        return true;
    }

    private void RecordCryReplay(string step, CampaignMenuSession menu)
    {
        var view = menu.Snapshot.Pokedex!;
        _pokedexCryReplaySamples.Add(new
        {
            Step = step, Tick = Engine.GetPhysicsFrames() - _pokedexCryStartFrame,
            Page = view.Page.ToString(), view.CrySequence, view.CryStopSequence, view.CryArrowActive,
            Playing = _cries?.PokedexCryPlaying == true,
            MusicPaused = _sourceSounds?.PokedexBgmPaused == true
        });
    }

    private void RecordPokedexCryVisual(string operation, bool playing = false, byte[]? samples = null, bool restart = false)
    {
        if (!OS.GetCmdlineUserArgs().Contains("--pokedex-waveform002") ||
            _servicesOverlay?.PokedexCryVisual is not { } visual) return;
        _pokedexCryVisualSamples.Add(new
        {
            Operation = operation, visual.Ticks, visual.Head, visual.CryState,
            visual.Rotation, visual.NeedleX, visual.NeedleY,
            IndexSHA256 = Convert.ToHexString(SHA256.HashData(visual.Pixels)),
            Playing = playing, Samples = samples, Restart = restart,
            Cursor = _cries?.PokedexSampleCursor,
            MixRate = _cries?.PokedexSampleMixRate
        });
    }

    private void DrivePokedexPreferences(string phase,CampaignMenuSession menu)
    {
        if(phase is not("write" or "read"))throw new ArgumentException("Unknown Pokédex preferences proof phase.");
        if(_pokedexProofFrame%12!=0)return;
        if (menu.Snapshot.Pokedex?.InfoTransition is not null) return;
        if(_pokedexProofStep==0)
        {
            if(_session.SaveBlockedReason is not null)return;
            _pokedexProofDomain=PersistentFingerprint(_session);
            _pokedexProofSave=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile)));
            if(phase=="read"&&_session.GameState.PokedexPreferences is not {Order:PokedexOrder.Alphabetical})
                throw new InvalidDataException("Continue did not restore the saved alphabetical preference.");
            TrainerProofKey(Key.Enter);
        }
        else if(_pokedexProofStep==1)
        {
            if (menu.Page == "Pause") { TrainerProofKey(Key.Z); return; }
            RequireDex(PokedexPage.List);
            var view=menu.Snapshot.Pokedex!;
            if(view.Seen!=6||view.Caught!=2)throw new InvalidDataException("Historical legal discovery records changed.");
            if(phase=="read"&&view.Settings.Order!=PokedexOrder.Alphabetical)
                throw new InvalidDataException("Restored menu did not use its new Application owner.");
            CapturePokedexProof("preferences-"+phase+"-opened",view);
        }
        else if(phase=="read")
        {
            if(_pokedexProofStep==2)
            {
                if (menu.Page == "Pokedex") { TrainerProofKey(Key.X); return; }
                TrainerProofKey(Key.X);
            }
            else
            {
                if(menu.IsOpen||_productPause||_session.SaveBlockedReason is not null)return;
                if(_pokedexProofSave!=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))))
                    throw new InvalidDataException("Read-only navigation changed the saved file.");
                FinishPreferences();return;
            }
        }
        else switch(_pokedexProofStep)
        {
            case 2:
                if (menu.Snapshot.Pokedex?.Page == PokedexPage.List) { TrainerProofKey(Key.Shift); return; }
                RequireDex(PokedexPage.Search);
                break;
            case 3:TrainerProofKey(Key.Right);break; // SWITCH
            case 4:TrainerProofKey(Key.Z);break; // ORDER field
            case 5:TrainerProofKey(Key.Z);break; // choices
            case 6:TrainerProofKey(Key.Down);TrainerProofKey(Key.Z);break; // alphabetical
            case 7:
                if (menu.Snapshot.Pokedex?.Page == PokedexPage.Search)
                { TrainerProofKey(Key.Down); TrainerProofKey(Key.Z); return; }
                RequireDex(PokedexPage.List);
                if(menu.Snapshot.Pokedex!.Settings.Order!=PokedexOrder.Alphabetical)
                    throw new InvalidDataException("Source SWITCH did not commit alphabetical order.");
                CapturePokedexProof("preferences-write-alphabetical",menu.Snapshot.Pokedex);
                break;
            case 8:TrainerProofKey(Key.X);break;
            case 9:
                int save=menu.Snapshot.Entries.ToList().IndexOf("SAVE");
                if(save<0)throw new InvalidDataException("The normal field menu has no SAVE.");
                for(int i=0;i<12&&menu.Snapshot.Selection!=save;i++)TrainerProofKey(Key.Down);
                TrainerProofKey(Key.Z);
                if(_sourceSave!=SourceSavePhase.Confirm)throw new InvalidDataException("SAVE did not open its original confirmation.");
                CapturePokedexProof("preferences-write-save-confirm",null);
                break;
            case 10:TrainerProofKey(Key.Z);break;
            case 11:
                if(_sourceSave!=SourceSavePhase.Overwrite)throw new InvalidDataException("Expected same-adventure overwrite review.");
                TrainerProofKey(Key.Up);TrainerProofKey(Key.Z);break;
            case 12:
                if(_sourceSave==SourceSavePhase.Writing||_sourceSounds?.CuesBusy==true)return;
                if(_sourceSave!=SourceSavePhase.Success)throw new InvalidDataException("Original SAVE failed to commit.");
                CapturePokedexProof("preferences-write-saved",null);
                TrainerProofKey(Key.Z);break;
            default:
                if(menu.IsOpen||_productPause||_session.SaveBlockedReason is not null)return;
                FinishPreferences();return;
        }
        _pokedexProofStep++;

        void RequireDex(PokedexPage page)
        {
            if(menu.Snapshot.Pokedex?.Page!=page)throw new InvalidDataException("Unexpected Pokédex page during normal inputs.");
        }
        void FinishPreferences()
        {
            // Do not stop the process during the source SELECT/SAVE tail.
            if(_sourceSounds?.CuesBusy==true)return;
            if(PersistentFingerprint(_session)!=_pokedexProofDomain)
                throw new InvalidDataException("Preferences navigation changed the campaign domain or RNG.");
            using var document=JsonDocument.Parse(File.ReadAllBytes(SaveFile));
            if(CanonicalProofState(document).GetProperty("campaign").GetProperty("pokedexPreferences").ValueKind != JsonValueKind.Object ||
                _session.GameState.PokedexPreferences is not {Mode:PokedexMode.Regional,Order:PokedexOrder.Alphabetical})
                throw new InvalidDataException("Pokédex preferences did not survive the tested boundary.");
            using var output=File.Open(Path.Combine(_evidence!,"pokedex-preferences002-result.json"),FileMode.CreateNew);
            JsonSerializer.Serialize(output,new
            {
                Status="PASS_DIRECTED_NORMAL_CONTINUE_MENU_SAVE",Phase=phase,Process=System.Environment.ProcessId,
                CappedFps=Engine.MaxFps,BeforeSaveSha256=_pokedexProofSave,
                SaveSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))),
                DomainFingerprint=PersistentFingerprint(_session),DomainUnchanged=true,
                _session.GameState.RandomState,_session.GameState.PlayerIdentity,
                _session.GameState.PokedexPreferences,
                Acquisition=_session.GameState.CampaignServices!.Acquisition!.Capture(),
                World=_session.WorldSnapshot,Pages=_pokedexProofReceipts,
                GameplayAutonomy="NOT_TESTED",PrivatePartyOrFlagsInjected=false
            },new JsonSerializerOptions{WriteIndented=true});
            GD.Print("POKEDEX_PREFERENCES002 PASS "+phase);FinishPokedexProcess();
        }
    }

    private async void FinishPokedexProcess()
    {
        _finishing=true;
        try
        {
            // Same shutdown boundary as Surf/Wally proofs: stop the shared
            // audio owner before the final render/audio-server frames.
            _sourceSounds?.PrepareProcessShutdown();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            // Stop is queued to the audio server. Two render frames can be
            // shorter than its pending mix buffer, especially at60FPS.
            await ToSignal(GetTree().CreateTimer(0.2),SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch(Exception ex){Fail(ex);}
    }

    private async void CapturePokedexProof(string label, PokedexView? view)
    {
        _pokedexProofCapturePending = true;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Directory.CreateDirectory(_evidence!);
        string path = Path.Combine(_evidence!, label + ".png");
        using var frame = _viewport.GetTexture().GetImage();
        if (File.Exists(path) || frame.SavePng(path) != Error.Ok) throw new IOException("Cannot save private Pokédex screenshot.");
        var field = _servicesOverlay?.PokedexFieldRenderedFrame;
        var avatarCorner = _avatar.GetGlobalTransformWithCanvas() * _avatar.GetRect().Position;
        _pokedexProofReceipts.Add(new { Label = label, Page = view?.Page.ToString(), view?.Selection,
            view?.Seen, view?.Caught, view?.Info?.NationalNumber,
            Sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))),
            CryVisual = view?.Page == PokedexPage.Cry ? _servicesOverlay?.PokedexCryRenderedFrame : null,
            AreaGlow = view?.Page == PokedexPage.Area ? _servicesOverlay?.PokedexAreaRenderedFrame : null,
            PlayerMarker = view?.PlayerMarker,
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
        _pokedexProofCapturePending = false;
    }
}
#endif

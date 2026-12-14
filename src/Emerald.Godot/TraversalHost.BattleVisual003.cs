using Godot;
using Emerald.Application;
using Emerald.Core;
using System.Text.Json;

public partial class TraversalHost
{
    private readonly BattleVisualPlayback003 _battleVisual003 = new();
    private GodotBattleFormCatalog? _battleForms;
    private ApplicationGameState? _battleFormOwner;
    private readonly WallyTutorialPlayback002 _wallyPlayback002 = new();
    private int _framesPerTick = 1;
    private Sfc32State? _playbackRandomState;
    private string? _turnSummaryOwner;

    private CampaignBattleSnapshot? CurrentBattleSnapshot()
    {
        if (_session.Events?.WallyTutorial002 is { IsActive: true } tutorial)
            return tutorial.Snapshot;

        return _session.WildMenu?.Snapshot
            ?? _session.WildEvolutionResult105
            ?? AuthoredPokemonSelectionSnapshot()
            ?? _session.Events?.StarterBattle?.Snapshot
            ?? _trainerMenu?.Snapshot;
    }

    private CampaignBattleSnapshot? AuthoredPokemonSelectionSnapshot()
    {
        if (_session.Events?.PokemonSelection is not { } picker)
            return null;
        return new(picker.ExecutionId, picker.Revision, picker.Phase, picker.Selection, picker.Yes,
            0, 0, "", null, null, 0, 0, 0, 0, 0, 0, [], null, _session.GameState.RandomState)
        {
            PokemonSelection = picker
        };
    }

    private string? CurrentTrainerSymbol()
    {
        var events = _session.Events;
        if (events?.IsActive != true || _session.WildMenu is not null ||
            events.TrainerBattles is not
            {
                Phase: TrainerCampaignPhase098.Active or TrainerCampaignPhase098.DefeatText,
                Request: { } request
            })
            return null;

        return events.Snapshot.ExecutionId == request.ExecutionId ? request.TrainerSymbol : null;
    }

    private void PresentBattle()
    {
        _battleVisual003.TextOptions106 = _session.EffectiveOptions008;
        if (_trainerOverlay is null)
            return;
        if (_normalCampaign && !ReferenceEquals(_battleFormOwner, _session.GameState))
        {
            _battleForms ??= new();
            _battleFormOwner = _session.GameState;
            _battleFormOwner.ConfigureBattleForms(_battleForms.Rules, _battleForms.CanPresent);
            _trainerOverlay.BattleFormCatalog = _battleForms;
        }

        bool wasBusy = _battleVisual003.Busy;
        _wallyPlayback002.Synchronize(
            _session.Events?.WallyTutorial002, _battleVisual003, _productOptions?.BattleScenes ?? true);
        var raw = CurrentBattleSnapshot();
        PresentBattleBag(raw);

        string? trainer = CurrentTrainerSymbol();
        _battleVisual003.Observe(raw, trainer is not null, trainer, _session.PlayerGender,
            worldRipple002: _session.IsSurfing002 && _session.WildMenu is not null,
            battleScenes: _productOptions?.BattleScenes ?? true);
        var sample = _battleVisual003.Sample;
        _cries001?.ObserveSendOut(sample, _productOptions);
        _cries001?.ObserveFaint002(sample, _productOptions);
        _cries001?.ObserveKnockout002(sample, _productOptions);
        if (!wasBusy && sample.Event?.Kind == BattleVisualKind003.Transition)
        {
            // Previous rendered viewport still contains the world at this
            // boundary; hold its pixels instead of a synthetic world redraw.
            using var previous = _viewport.GetTexture().GetImage();
            _trainerOverlay.WorldBefore003?.Dispose();
            _trainerOverlay.WorldBefore003 = ImageTexture.CreateFromImage(previous);
            if (sample.Transition == BattleTransition003.Ripple && raw is not null)
                CaptureRippleForBattle002(raw.ExecutionId);
        }
        if (_battleVisual003.Busy)
            _held.Clear();
        _trainerOverlay.CaptureWindowFrame006 = _productOptions?.WindowFrame ?? 0;
        _trainerOverlay.MoveInfoKey013 = _productOptions?.ButtonMode == ButtonMode001.LEqualsA ? null : _productBindings.L;
        _trainerOverlay.MegaSelectKey = _productBindings.Select;
        _trainerOverlay.Visual003 = sample.Snapshot is not null ? sample : null;
        _trainerOverlay.Present(sample.Snapshot ?? raw);
        if (raw is { Player: null } or { Opponent: null })
            _trainerOverlay.Present(raw);
        if (!_trainerOverlay.StarterBusy008)
            _cries001?.ObserveStarter(raw, _productOptions);
#if DEBUG
        DriveMegaPlaytest();
#endif
        if (raw is null && sample.Snapshot is null && !sample.Busy)
        {
            _trainerOverlay.WorldBefore003?.Dispose();
            _trainerOverlay.WorldBefore003 = null;
        }
    }

    private void PresentBattleBag(CampaignBattleSnapshot? raw)
    {
        if (_battleBagOverlay005 is not { } menu)
            return;

        var view = _battleVisual003.Busy ? null : raw?.Bag005 ?? raw?.Party005;
        if (raw?.ItemTargetSlot005 is { } slot)
        {
            var party = _session.Party.Snapshot().Slots.OfType<PartyPokemonSnapshot>().ToArray();
            if (party.All(mon => mon.Species is SpeciesId.Treecko or SpeciesId.Torchic or SpeciesId.Mudkip))
            {
                view = new("ItemTarget", "PARTY", [], 0, [], "", raw.Revision)
                {
                    Party = party,
                    PartySelection = slot
                };
            }
        }
        if (view is not null && raw?.CatchTutorial002 != true)
            view = view with { Avatar = (PlayerAvatar)_session.PlayerGender };

        menu.WindowFrame = _productOptions?.WindowFrame ?? 0;
        menu.Present(view, raw?.CaptureNickname006);
    }

    // Return true while playback owns this tick. The field must not advance then.
    private bool AdvanceBattlePresentation()
    {
        _battleVisual003.AdvanceSceneClock002(_framesPerTick);
        if (_session.Events?.WallyTutorial002?.PendingPresentation is not null)
            PresentBattle();
        if (!_battleVisual003.Busy)
        {
            _playbackRandomState = null;
            return AdvanceLockedMove();
        }

        var random = _session.GameState.RandomState;
        if (_playbackRandomState is { } locked && locked != random)
            throw new InvalidOperationException("Battle RNG changed during presentation-only time.");
        _playbackRandomState = random;

        var sample = _battleVisual003.Sample;
        _sourceSounds005?.ObservePartySummaryAudio002(sample, _productOptions?.MonoSound ?? true);
        bool waitingForRipple = _rippleCapturePending002 && sample is
            { Transition: BattleTransition003.Ripple, Event.Kind: BattleVisualKind003.Transition };
        if (waitingForRipple && sample.Tick >= SourceWaterWave002.IntroTicks - 1)
            return true;
        if (sample is { Event.Kind: BattleVisualKind003.LevelFanfare, Tick: > 0 } &&
            sample.Tick + _framesPerTick >= sample.Event.Duration && _sourceSounds005?.LevelFanfarePlaying013 == true)
            return true;
        if (_sourceSounds005?.WaitingForBattleEffectCue002(sample) == true)
            return true;

        _sourceSounds005?.ObserveExperience008(sample);
        if (_battleVisual003.WaitingForConfirmation)
        {
            DriveBattleMessagePlaytest();
            return true;
        }

        RecordBattleClip(sample, random);
        int frames = BattleFrameCount(sample, waitingForRipple);
        PlayBattleCues(sample, frames);
        _battleVisual003.Advance(frames);
        _battlePlaybackTicks += frames;
        if (_session.GameState.RandomState != random)
            throw new InvalidOperationException("Visual playback mutated the domain RNG.");

        PresentBattle();
        if (!_battleVisual003.Busy)
            FinishBattlePlayback();
        return true;
    }

    private bool AdvanceLockedMove()
    {
        if (CurrentBattleSnapshot()?.Phase != "LockedMove")
            return false;

        var proofSession = _trainerRolloutProof ? _session.Events?.TrainerBattles?.ActiveSession : null;
        bool handled = HandleBattleInput(Key.Z);
        if (handled && proofSession?.LastResolvedTurn?.Player.Rollout is { } attempt)
            _automaticRolloutAttempts.Add(attempt.Attempt);
        return handled;
    }

    private int BattleFrameCount(BattleVisualSample003 sample, bool waitingForRipple)
    {
        int frames = _framesPerTick;
        if (waitingForRipple)
            frames = Math.Min(frames, SourceWaterWave002.IntroTicks - 1 - sample.Tick);
        if (sample is { Tick: 0, Event.Kind: BattleVisualKind003.LevelFanfare })
            frames = 1;
        if (sample.Event is { StatChange002: not null } or { WallyRecall002: true })
            frames = Math.Min(frames, Math.Max(1, sample.Event.Duration - 1 - sample.Tick));
        if (sample.Event is { } active)
            frames = Math.Min(frames, active.Duration - sample.Tick);
        return frames;
    }

    private void PlayBattleCues(BattleVisualSample003 sample, int frames)
    {
        if (sample.Event?.Capture006 is { } capture)
        {
            for (int frame = sample.Tick; frame < sample.Tick + frames; frame++)
            {
                if (capture.Frames[frame].Cue is { } cue)
                    _sourceSounds005?.PlayCaptureCue006(cue);
            }
        }
        if (sample.Event?.Dex008 is not null)
        {
            for (int frame = sample.Tick; frame < sample.Tick + frames; frame++)
                _cries001?.ObserveRegistration008(sample with { Tick = frame }, _productOptions);
        }
        _sourceSounds005?.ObserveBattleMove008(sample, frames, _productOptions?.MonoSound ?? true);
    }

    private void FinishBattlePlayback()
    {
        _sourceSounds005?.ObserveExperience008(_battleVisual003.Sample);
        if (_turnSummaryOwner is { } owner && CurrentBattleSnapshot() is { Phase: "Message" } menu &&
            menu.ExecutionId == owner)
        {
            // This menu summary duplicates the clips just shown. A different
            // encounter, an open text page or a trainer's dialogue owns its own input.
            var party = JsonSerializer.Serialize(_session.Party.Snapshot());
            var random = _session.GameState.RandomState;
            DispatchBattleKey(Key.Z);
            if (random != _session.GameState.RandomState || party != JsonSerializer.Serialize(_session.Party.Snapshot()))
                throw new InvalidOperationException("Acknowledging a resolved turn mutated party or RNG.");
            PresentBattle();
        }
        _turnSummaryOwner = null;
        _playbackRandomState = null;
        WriteBattleEvidence();
    }
}

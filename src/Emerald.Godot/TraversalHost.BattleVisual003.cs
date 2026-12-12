using Godot;
using Emerald.Application;
using Emerald.Battle;
using System.Text.Json;

public partial class TraversalHost
{
    private readonly BattleVisualPlayback003 _battleVisual003 = new();
    private GodotBattleFormCatalog? _battleForms;
    private ApplicationGameState? _battleFormOwner;
    private readonly WallyTutorialPlayback002 _wallyPlayback002 = new();
    private int _visualAdvance003 = 1;
    private long _visualObservedId003;
    private readonly HashSet<long> _visualCapture003 = [];
    private readonly List<object> _visualReceipts003 = [];
    private Emerald.Core.Sfc32State? _visualLockedRandom003;
    private long _visualTicks003;
    private string? _resolvedTurnMenu008;
    private CampaignBattleSnapshot? RawBattle003() => _session.Events?.WallyTutorial002 is { IsActive: true } tutorial
        ? tutorial.Snapshot : _session.WildMenu?.Snapshot ?? _session.WildEvolutionResult105 ?? _session.Events?.StarterBattle?.Snapshot ?? _trainerMenu?.Snapshot;
    private string? CurrentTrainerSymbol003()
    {
        var events = _session.Events;
        return events is { IsActive: true, TrainerBattles: { Phase: TrainerCampaignPhase098.Active or TrainerCampaignPhase098.DefeatText, Request: { } request } } &&
            events.Snapshot.ExecutionId == request.ExecutionId && _session.WildMenu is null
            ? request.TrainerSymbol : null;
    }
    private TurnResult? LastTurn003()
    {
        string? owner = RawBattle003()?.ExecutionId;
        if (owner is null)
            return null;
        if (_session.WildMenu is { } wild && wild.Snapshot.ExecutionId == owner)
            return wild.Results.LastOrDefault()?.Turn;
        if (_session.Events?.StarterBattle is { } starter && starter.Snapshot?.ExecutionId == owner)
            return starter.Turns.LastOrDefault()?.Result;
        return _trainerMenu?.Snapshot?.ExecutionId == owner ? _session.Events?.TrainerBattles?.ActiveSession?.LastResolvedTurn : null;
    }
    private void InitializeBattleVisual003()
    {
        var args = OS.GetCmdlineUserArgs();
        string? speed = args.FirstOrDefault(a => a.StartsWith("--visual-speed003="))?.Split('=', 2)[1];
        if (speed is not null)
        {
            if (_evidence is null || !args.Any(a => a.StartsWith("--save-dir=")) || !int.TryParse(speed, out _visualAdvance003) || _visualAdvance003 is < 1 or > 600)
                throw new InvalidOperationException("Accelerated presentation is a private test tool, not a public option.");
        }
    }
    private void PresentBattle003()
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
        _wallyPlayback002.Synchronize(_session.Events?.WallyTutorial002, _battleVisual003, _productOptions?.BattleScenes ?? true);
        var raw = RawBattle003();
        if (_battleBagOverlay005 is { } menu)
        {
            var view = _battleVisual003.Busy ? null : raw?.Bag005 ?? raw?.Party005;
            if (raw?.ItemTargetSlot005 is { } slot)
            {
                var party = _session.Party.Snapshot().Slots.OfType<Emerald.Core.PartyPokemonSnapshot>().ToArray();
                if (party.All(mon => mon.Species is Emerald.Core.SpeciesId.Treecko or Emerald.Core.SpeciesId.Torchic or Emerald.Core.SpeciesId.Mudkip))
                    view = new("ItemTarget", "PARTY", [], 0, [], "", raw.Revision)
                    {
                        Party = party,
                        PartySelection = slot
                    };
            }
            menu.WindowFrame = _productOptions?.WindowFrame ?? 0;
            menu.Present(view is null ? null : raw?.CatchTutorial002 == true ? view : view with
            {
                Avatar = (PlayerAvatar)_session.PlayerGender
            }, raw?.CaptureNickname006);
        }
        string? trainer = CurrentTrainerSymbol003();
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
    private bool AdvanceBattleVisual003()
    {
        _battleVisual003.AdvanceSceneClock002(_visualAdvance003);
        // An automatic tutorial result owns the same playback boundary as a
        // normal command. Register it before allowing another World tick.
        if (_session.Events?.WallyTutorial002?.PendingPresentation is not null)
            PresentBattle003();
        if (!_battleVisual003.Busy)
        {
            _visualLockedRandom003 = null;
            if (RawBattle003()?.Phase != "LockedMove")
                return false;
            var proofSession = _trainerRolloutProof ? _session.Events?.TrainerBattles?.ActiveSession : null;
            bool handled = HandleTrainerKey(Key.Z);
            if (handled && proofSession?.LastResolvedTurn?.Player.Rollout is { } attempt)
                _automaticRolloutAttempts.Add(attempt.Attempt);
            return handled;
        }
        var random = _session.GameState.RandomState;
        if (_visualLockedRandom003 is { } locked && locked != random)
            throw new InvalidOperationException("Battle RNG changed during presentation-only time.");
        _visualLockedRandom003 = random;
        var sample = _battleVisual003.Sample;
        _sourceSounds005?.ObservePartySummaryAudio002(sample, _productOptions?.MonoSound ?? true);
        bool waitingForRipple = _rippleCapturePending002 && sample is
        { Transition: BattleTransition003.Ripple, Event.Kind: BattleVisualKind003.Transition };
        if (waitingForRipple && sample.Tick >= SourceWaterWave002.IntroTicks - 1)
            return true;
        if (sample is { Event.Kind: BattleVisualKind003.LevelFanfare, Tick: > 0 } &&
            sample.Tick + _visualAdvance003 >= sample.Event.Duration && _sourceSounds005?.LevelFanfarePlaying013 == true)
            return true;
        if (_sourceSounds005?.WaitingForBattleEffectCue002(sample) == true)
            return true;
        _sourceSounds005?.ObserveExperience008(sample);
        if (_battleVisual003.WaitingForConfirmation)
        {
            if (_trainerRolloutProof)
                TrainerProofKey(Key.Z);
            return true;
        }
        if (_evidence is not null && sample.Event is { } clip && _visualObservedId003 != clip.Id)
        {
            _visualObservedId003 = clip.Id;
            _visualReceipts003.Add(new
            {
                clip.Id,
                clip.Kind,
                clip.Actor,
                clip.Move,
                clip.Duration,
                random,
                clip.Before.PlayerHp,
                clip.Before.OpponentHp,
                PlayerAfter = clip.After.PlayerHp,
                OpponentAfter = clip.After.OpponentHp,
                DexFrames008 = clip.Dex008?.Frames,
                NativeOpenTick002 = clip.NativeSendOut002?.OpenTick,
                NativeCryTick002 = clip.NativeSendOut002?.CryTick,
                NativeOffset002 = clip.NativeSendOutOffset002
            });
        }
        // A sparse set of actual intermediate captures, not a frame dump.
        if (_evidence is not null && sample.Event is { } current && sample.Tick >= current.Duration / 2 && _visualCapture003.Add(current.Id)
            && _visualCapture003.Count <= 48)
            Capture("visual003-" + current.Id + "-" + current.Kind + "-" + current.Move);
        int advance = _visualAdvance003;
        if (waitingForRipple)
            advance = Math.Min(advance, SourceWaterWave002.IntroTicks - 1 - sample.Tick);
        if (sample is { Tick: 0, Event.Kind: BattleVisualKind003.LevelFanfare })
            advance = 1;
        if (sample.Event is { StatChange002: not null } or { WallyRecall002: true })
            advance = Math.Min(advance, Math.Max(1, sample.Event.Duration - 1 - sample.Tick));
        if (sample.Event is { } active)
            advance = Math.Min(advance, active.Duration - sample.Tick);
        if (sample.Event?.Capture006 is { } capture)
            for (int i = sample.Tick; i < sample.Tick + advance; i++)
                if (capture.Frames[i].Cue is { } cue)
                    _sourceSounds005?.PlayCaptureCue006(cue);
        if (sample.Event?.Dex008 is not null)
            for (int i = sample.Tick; i < sample.Tick + advance; i++)
                _cries001?.ObserveRegistration008(sample with
                {
                    Tick = i
                }, _productOptions);
        _sourceSounds005?.ObserveBattleMove008(sample, advance, _productOptions?.MonoSound ?? true);
        _battleVisual003.Advance(advance);
        _visualTicks003 += advance;
        if (_session.GameState.RandomState != random)
            throw new InvalidOperationException("Visual playback mutated the domain RNG.");
        PresentBattle003();
        if (!_battleVisual003.Busy)
        {
            _sourceSounds005?.ObserveExperience008(_battleVisual003.Sample);
            if (_resolvedTurnMenu008 is { } menuOwner && RawBattle003() is { Phase: "Message" } menu && menu.ExecutionId == menuOwner)
            {
                // Existing session keeps a presentation-only turn-summary page.
                // Once the real result clips finish, return to its action menu.
                var stableParty = JsonSerializer.Serialize(_session.Party.Snapshot());
                var stableRandom = _session.GameState.RandomState;
                HandleTrainerKeyCore003(Key.Z);
                if (stableRandom != _session.GameState.RandomState || stableParty != JsonSerializer.Serialize(_session.Party.Snapshot()))
                    throw new InvalidOperationException("Acknowledging a resolved turn mutated party or RNG.");
                PresentBattle003();
            }
            _resolvedTurnMenu008 = null;
            _visualLockedRandom003 = null;
            if (_evidence is not null)
            {
                Directory.CreateDirectory(_evidence);
                System.IO.File.WriteAllText(System.IO.Path.Combine(_evidence, "visual003-runtime.json"), JsonSerializer.Serialize(new
                {
                    Status = "PASS_PLAYBACK_BOUNDARIES",
                    VisualTicks = _visualTicks003,
                    Completed = _battleVisual003.CompletedEvents,
                    Pending = _battleVisual003.PendingCount,
                    PlaybackSpeed = _visualAdvance003,
                    CombatRngUnchangedDuringVisualTime = true,
                    OverlayChildNodes = _trainerOverlay?.GetChildCount(),
                    Events = _visualReceipts003,
                    Kind = "DIRECTED_RUNTIME_NOT_AUTONOMOUS"
                }, new JsonSerializerOptions { WriteIndented = true }));
            }
        }
        return true;
    }
    private bool HandleTrainerKey(Key code)
    {
        if (_battleVisual003.Busy || _trainerOverlay?.StarterBusy008 == true)
            return true;
        var before = RawBattle003();
        var random = _session.GameState.RandomState;
        var trainerBefore = _session.Events?.TrainerBattles?.ActiveSession;
        var starterBefore = _session.Events?.StarterBattle;
        var wildBefore = _session.WildMenu;
        bool wildOwnedBefore = before is not null && wildBefore?.Snapshot.ExecutionId == before.ExecutionId;
        bool starterOwnedBefore = before is not null && starterBefore?.Snapshot?.ExecutionId == before.ExecutionId;
        bool trainerOwnedBefore = before is not null && _trainerMenu?.Snapshot?.ExecutionId == before.ExecutionId;
        var previousTurn = LastTurn003();
        var partyMembersBefore = _session.Party.Slots.ToArray();
        var partyBefore = _session.Party.Snapshot();
        var foeBefore = _session.Events?.TrainerBattles?.ActiveSession?.TrainerParty.Snapshot();
        var previousWildResult = _session.WildMenu?.Results.LastOrDefault();
        bool handled = HandleTrainerKeyCore003(code);
        var wildResult = _session.WildMenu?.Results.LastOrDefault();
        var capture = !ReferenceEquals(previousWildResult, wildResult) && wildResult is { Accepted: true }
            ? wildResult.Presentation006 : null;
        var after = RawBattle003();
        // The source text contains PLAY_SE SE_FLEE. Observe the accepted result,
        // even for guaranteed escapes that consume no RNG and produce no turn.
        if (wildOwnedBefore && before is { Outcome: not "Escaped" } && after is { Outcome: "Escaped" })
            _sourceSounds005?.PlayEscapeCue101();
        if (after is not null)
        {
            var playerEntry = partyBefore.Slots.FirstOrDefault(member => member?.Personality == after.PlayerIdentity003);
            var foeEntry = foeBefore?.Slots.FirstOrDefault(member => member?.Personality == after.OpponentIdentity003);
            after = after with
            {
                PlayerEntryHp003 = playerEntry?.Hp,
                OpponentEntryHp003 = foeEntry?.Hp,
                PlayerEntryStatus002 = playerEntry?.Status.Condition,
                OpponentEntryStatus002 = foeEntry?.Status.Condition
            };
        }
        if (before?.Player is not null && before.Opponent is not null)
        {
            bool changed = after is null || before.PlayerIdentity003 != after.PlayerIdentity003 || before.OpponentIdentity003 != after.OpponentIdentity003;
            // Read the owner captured before the input, including a turn that
            // has already returned to World. A RUN result has no turn.
            var candidate = wildOwnedBefore ? wildBefore!.Results.LastOrDefault()?.Turn
                : starterOwnedBefore ? starterBefore!.Turns.LastOrDefault()?.Result
                : trainerOwnedBefore ? trainerBefore?.LastResolvedTurn : null;
            TurnResult? turn = !Nullable.Equals(previousTurn, candidate) ? candidate : null;
            bool resolved = random != _session.GameState.RandomState || turn?.PlayerItem002?.StatChange is not null || turn?.PlayerFormChange is not null;
            if (before.Bag005 is { Page: "BattleBagAction" } && turn?.PlayerItem002?.StatChange is not null)
                _sourceSounds005?.PlayCaptureCue006("SE_SELECT");
            if (before.CaptureYesNo006 && after is not null && before.Revision != after.Revision)
                _sourceSounds005?.PlayCaptureCue006("SE_SELECT");
            if (after is not null && before.CaptureDex006 != after.CaptureDex006)
            {
                _battleVisual003.CommitCaptureDexFade006(before, after);
                _visualLockedRandom003 = null;
                PresentBattle003();
                return handled;
            }
            bool experienceChanged = Enumerable.Range(0, partyMembersBefore.Length).Any(i =>
                partyMembersBefore[i] is { } old && _session.Party.Slots[i] is { } member &&
                old.Personality == member.Personality && old.Pokemon.Experience < member.Pokemon.Experience);
            if (changed || resolved || experienceChanged || capture is not null)
            {
                if (!resolved)
                    turn = null;
                CampaignBattleSnapshot? settled = null;
                if (after is null && turn is { } result)
                {
                    var member = _session.Party.Slots.FirstOrDefault(m => m?.Personality == before.PlayerIdentity003);
                    settled = before with
                    {
                        OpponentHp = result.OpponentHp,
                        PlayerHp = result.PlayerHp,
                        Outcome = result.Status is BattleStatus.Lost or BattleStatus.Draw ? "Lost" : result.Status.ToString()
                    };
                    if (member is not null && result.Status == BattleStatus.Won)
                        settled = settled with
                        {
                            PlayerLevel = member.Pokemon.Level,
                            PlayerHp = member.CurrentHp,
                            PlayerMaxHp = member.MaxHp,
                            PlayerExperience = BattleExperienceView001.From(member.Pokemon)
                        };
                }
                _battleVisual003.Commit(before, after, turn, capture, settled, partyMembersBefore, _session.Party.Slots);
                if (turn is not null && (before.Phase is ("Moves" or "LockedMove") || turn.Value.PlayerItem002?.StatChange is not null)
                    && _session.Events?.TrainerBattles?.Phase != TrainerCampaignPhase098.DefeatText
                    && after?.Phase == "Message")
                    _resolvedTurnMenu008 = after.ExecutionId;
                _visualLockedRandom003 = null;
                PresentBattle003();
            }
        }
        return handled;
    }

    private bool HandleBattleMoveMenuShortcut(Key physical, Key normalized)
    {
        if (_trainerOverlay is not { } overlay || _battleVisual003.Busy || RawBattle003() is not { Phase: "Moves" } moves)
            return false;
        bool toggle = _productOptions?.ButtonMode != ButtonMode001.LEqualsA &&
            _productBindings.Resolve(physical.ToString()) == GameAction001.L;
        if (overlay.MoveInfoOpen013)
        {
            if (toggle || normalized is Key.Z or Key.X)
            {
                overlay.MoveInfoOpen013 = false;
                _sourceSounds005?.PlayUiCue013("SE_SELECT");
                overlay.QueueRedraw();
            }
            return true;
        }
        if (normalized == Key.Shift)
            return HandleTrainerKey(normalized);
        if (!toggle || (uint)moves.MoveSelection >= (uint)moves.Moves.Count)
            return false;
        overlay.MoveInfoOpen013 = true;
        overlay.QueueRedraw();
        return true;
    }
}

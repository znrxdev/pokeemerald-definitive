using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    // A message, entrance or animation has priority over the next menu command.
    private bool HandleBattlePlaybackInput(InputEventKey key, Key code)
    {
        if (!_battleVisual003.Busy)
            return false;

        _held.Clear();
        if (!key.Pressed || key.Echo)
            return true;

        if (code == Key.Z && _battleVisual003.TrySkipEntrance101())
        {
            GetViewport().SetInputAsHandled();
            PresentBattle();
        }
        else if (code is Key.Z or Key.X or Key.Escape or Key.Enter or Key.Space &&
            _battleVisual003.ConfirmMessage())
        {
            _sourceSounds005?.PlayCaptureCue006("SE_SELECT");
            PresentBattle();
        }
        return true;
    }

    private static CampaignBattleCommand? BattleCommandFor(Key code) => code switch
    {
        Key.Up or Key.W => CampaignBattleCommand.Up,
        Key.Down or Key.S => CampaignBattleCommand.Down,
        Key.Left or Key.A => CampaignBattleCommand.Left,
        Key.Right or Key.D => CampaignBattleCommand.Right,
        Key.Z or Key.Enter or Key.Space => CampaignBattleCommand.Confirm,
        Key.X or Key.Escape => CampaignBattleCommand.Cancel,
        Key.Shift => CampaignBattleCommand.ToggleMega,
        _ => null
    };

    private bool HandlePokemonSelectionInput(InputEventKey key, Key code)
    {
        if (_session.Events?.PokemonSelection is not { } picker)
            return false;

        _held.Clear();
        if (key.Pressed && !key.Echo && _trainerOverlay?.StarterBusy008 != true &&
            BattleCommandFor(code) is { } command && command != CampaignBattleCommand.ToggleMega)
        {
            var result = _session.Events.SubmitPokemonSelection(picker.ExecutionId, picker.Revision, command);
            if (result.Accepted && command is CampaignBattleCommand.Confirm or CampaignBattleCommand.Cancel)
                _sourceSounds005?.PlayCaptureCue006("SE_SELECT");
            PresentBattle();
        }
        return true;
    }

    // True means the active menu owns the key, including an unbound key.
    // Only the corresponding session can accept or reject the command.
    private bool DispatchBattleKey(Key code)
    {
        var command = BattleCommandFor(code);
        if (_session.WildMenu is { } wild)
        {
            if (command is { } wildCommand)
            {
                var view = wild.Snapshot;
                _session.SubmitWildCommand(view.ExecutionId, view.Revision, wildCommand);
                PlayBattlePartyCue005(view.ExecutionId, view.Party005, _session.WildMenu?.Snapshot.Party005);
            }
            return true;
        }

        if (HandleCampaignSceneKey(code))
            return true;
        if (_session.Events?.StarterBattle?.Snapshot is { } starter)
        {
            if (command is { } starterCommand && starterCommand != CampaignBattleCommand.ToggleMega)
                _session.Events.SubmitStarterCommand(starter.ExecutionId, starter.Revision, starterCommand);
            return true;
        }

        // The field dialogue takes over for the trainer's final words.
        if (_session.Events?.TrainerBattles?.Phase == TrainerCampaignPhase098.DefeatText ||
            _trainerMenu?.Snapshot is not { } trainer)
            return false;
        if (command is { } trainerCommand)
        {
            _trainerMenu.Handle(trainer.ExecutionId, trainer.Revision, trainerCommand);
            PlayBattlePartyCue005(trainer.ExecutionId, trainer.Party005, _trainerMenu.Snapshot?.Party005);
        }
        return true;
    }

    // The last command can remove its own menu. Keep the source alive until
    // its turn has been read, even if the field has already regained control.
    private readonly record struct BattleTurnSource(
        EncounterBattleMenu067? Wild = null,
        StarterRescueSession? Starter = null,
        TrainerBattleSession? Trainer = null)
    {
        public TurnResult? LatestTurn => Wild?.Results.LastOrDefault()?.Turn
            ?? Starter?.Turns.LastOrDefault()?.Result
            ?? Trainer?.LastResolvedTurn;
    }

    private BattleTurnSource FindTurnSource(string? executionId)
    {
        if (executionId is null)
            return default;
        if (_session.WildMenu is { } wild && wild.Snapshot.ExecutionId == executionId)
            return new(Wild: wild);
        if (_session.Events?.StarterBattle is { } starter && starter.Snapshot?.ExecutionId == executionId)
            return new(Starter: starter);
        if (_trainerMenu?.Snapshot?.ExecutionId == executionId)
            return new(Trainer: _session.Events?.TrainerBattles?.ActiveSession);
        return default;
    }

    private TurnResult? LastResolvedBattleTurn() =>
        FindTurnSource(CurrentBattleSnapshot()?.ExecutionId).LatestTurn;

    private bool HandleBattleInput(Key code)
    {
        if (_battleVisual003.Busy || _trainerOverlay?.StarterBusy008 == true)
            return true;

        var before = CurrentBattleSnapshot();
        if (before?.Player is null || before.Opponent is null)
            return DispatchBattleKey(code);

        var source = FindTurnSource(before.ExecutionId);
        var previousTurn = source.LatestTurn;
        var previousWildResult = _session.WildMenu?.Results.LastOrDefault();
        var random = _session.GameState.RandomState;
        var members = _session.Party.Slots.ToArray();
        var party = _session.Party.Snapshot();
        var opponents = _session.Events?.TrainerBattles?.ActiveSession?.TrainerParty.Snapshot();

        bool handled = DispatchBattleKey(code);

        var after = CurrentBattleSnapshot();
        if (after is not null)
            after = WithEntryStats(after, party, opponents);
        var wildResult = _session.WildMenu?.Results.LastOrDefault();
        var capture = !ReferenceEquals(previousWildResult, wildResult) && wildResult is { Accepted: true }
            ? wildResult.Presentation006
            : null;

        // A guaranteed escape can consume no random numbers and produce no turn.
        if (source.Wild is not null && before.Outcome != "Escaped" && after?.Outcome == "Escaped")
            _sourceSounds005?.PlayEscapeCue101();

        var candidate = source.LatestTurn;
        TurnResult? turn = Nullable.Equals(previousTurn, candidate) ? null : candidate;
        bool statItem = turn?.PlayerItem002?.StatChange is not null;
        bool resolved = random != _session.GameState.RandomState || statItem || turn?.PlayerFormChange is not null;
        if (before.Bag005 is { Page: "BattleBagAction" } && statItem)
            _sourceSounds005?.PlayCaptureCue006("SE_SELECT");
        if (before.CaptureYesNo006 && after is not null && before.Revision != after.Revision)
            _sourceSounds005?.PlayCaptureCue006("SE_SELECT");

        if (after is not null && before.CaptureDex006 != after.CaptureDex006)
        {
            _battleVisual003.CommitCaptureDexFade006(before, after);
            _playbackRandomState = null;
            PresentBattle();
            return handled;
        }

        bool participantsChanged = after is null || before.PlayerIdentity003 != after.PlayerIdentity003 ||
            before.OpponentIdentity003 != after.OpponentIdentity003;
        if (!participantsChanged && !resolved && capture is null && !GainedExperience(members))
            return handled;

        if (!resolved)
            turn = null;
        var settlement = after is null && turn is { } result ? SettledBattleResult(before, result) : null;
        _battleVisual003.Commit(before, after, turn, capture, settlement, members, _session.Party.Slots);

        if (turn is not null && (before.Phase is "Moves" or "LockedMove" || statItem) &&
            _session.Events?.TrainerBattles?.Phase != TrainerCampaignPhase098.DefeatText &&
            after?.Phase == "Message")
            _turnSummaryOwner = after.ExecutionId;
        _playbackRandomState = null;
        PresentBattle();
        return handled;
    }

    private bool GainedExperience(IReadOnlyList<PartyPokemon?> previous)
    {
        var current = _session.Party.Slots;
        for (int slot = 0; slot < previous.Count; slot++)
        {
            if (previous[slot] is { } before && current[slot] is { } after &&
                before.Personality == after.Personality && before.Pokemon.Experience < after.Pokemon.Experience)
                return true;
        }
        return false;
    }

    private static CampaignBattleSnapshot WithEntryStats(
        CampaignBattleSnapshot after, PartyStateSnapshot party, PartyStateSnapshot? opponents)
    {
        var player = party.Slots.FirstOrDefault(member => member?.Personality == after.PlayerIdentity003);
        var foe = opponents?.Slots.FirstOrDefault(member => member?.Personality == after.OpponentIdentity003);
        return after with
        {
            PlayerEntryHp003 = player?.Hp,
            OpponentEntryHp003 = foe?.Hp,
            PlayerEntryStatus002 = player?.Status.Condition,
            OpponentEntryStatus002 = foe?.Status.Condition
        };
    }

    private CampaignBattleSnapshot SettledBattleResult(CampaignBattleSnapshot before, TurnResult result)
    {
        var final = before with
        {
            OpponentHp = result.OpponentHp,
            PlayerHp = result.PlayerHp,
            Outcome = result.Status is BattleStatus.Lost or BattleStatus.Draw ? "Lost" : result.Status.ToString()
        };
        var member = _session.Party.Slots.FirstOrDefault(mon => mon?.Personality == before.PlayerIdentity003);
        if (member is null || result.Status != BattleStatus.Won)
            return final;

        return final with
        {
            PlayerLevel = member.Pokemon.Level,
            PlayerHp = member.CurrentHp,
            PlayerMaxHp = member.MaxHp,
            PlayerExperience = BattleExperienceView001.From(member.Pokemon)
        };
    }

    private bool HandleBattleMoveMenuShortcut(Key physical, Key normalized)
    {
        if (_trainerOverlay is not { } overlay || _battleVisual003.Busy || CurrentBattleSnapshot() is not { Phase: "Moves" } moves)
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
            return HandleBattleInput(normalized);
        if (!toggle || (uint)moves.MoveSelection >= (uint)moves.Moves.Count)
            return false;
        overlay.MoveInfoOpen013 = true;
        overlay.QueueRedraw();
        return true;
    }
}

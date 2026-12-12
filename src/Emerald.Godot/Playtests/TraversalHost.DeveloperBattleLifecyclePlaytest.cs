using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private async Task VerifyDeveloperBattleLifecycle()
    {
        const string route = "MAP_ROUTE102", city = "MAP_PETALBURG_CITY";
        if (_developerScenario?.Id != DeveloperScenarioId.Battle || _session.Snapshot is not { Map: route, X: 1, Y: 7 })
            throw new InvalidOperationException("Load a fresh Battle scenario from the private launcher.");

        int returns = _session.Signals.Count(signal => signal.Kind == "WildBattleReturned");
        string first = await BeginDeveloperBattleFromPause("first");
        await PlayDeveloperBattleToField("victory", "Won", MoveId.Psybeam);
        CheckReturnCount(++returns, route, 1, 7);

        await WalkAfterBattle("Left", () => _session.Snapshot.Map == city, "cross from Route 102 after victory");
        await WalkAfterBattle("Left", () => _session.Snapshot.X == 22, "reach the Pokémon Center sign");
        await WalkAfterBattle("Up", () => _session.Snapshot.Facing == Emerald.World.Facing.Up, "face the sign after victory");
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => _session.Events?.Snapshot.Dialogue is not null, "interact with the sign after victory");
        await CaptureDeveloperViewport("developer-battle-field-interaction");
        await WaitDeveloperFrame(() =>
        {
            if (_session.SaveBlockedReason is null) return true;
            if (_session.Events?.CanConfirmDialogue == true) TrainerProofKey(Key.Z);
            return false;
        }, "finish the field interaction", 600);

        // Stage an otherwise ordinary lead one point short of the level where
        // Ralts learns Dream Eater, which is catalogued but not executable.
        var lead = _session.Party.Active!;
        uint threshold = ExperienceTables.For(SpeciesCatalog.Get(lead.Pokemon.Species).GrowthRate, 36);
        _session.Party.UpdateSlot(_session.Party.ActiveSlot,
            member => member with { Pokemon = member.Pokemon with { Level = 35, Experience = threshold - 1 } });
        var beforeLevelUp = _session.Snapshot;
        string second = await BeginDeveloperBattleFromPause("level-up");
        if (second == first) throw new InvalidOperationException("Reopening the developer menu reused the previous battle owner.");
        await PlayDeveloperBattleToField("level-up", "Won", MoveId.Psybeam, expectedNotice: "Dream Eater");
        CheckReturnCount(++returns, beforeLevelUp.Map, beforeLevelUp.X, beforeLevelUp.Y);
        if (_session.Party.Active is not { Pokemon.Level: 36 } levelled || levelled.Personality != lead.Personality ||
            SpeciesCatalog.Get(levelled.Pokemon.Species).Name != "Kirlia" ||
            !levelled.Moves.Select(move => move.MoveId).SequenceEqual(lead.Moves.Select(move => move.MoveId)))
            throw new InvalidOperationException("The unavailable move interfered with the level-up, evolution or current moves.");

        var beforeEscape = _session.Snapshot;
        if (await BeginDeveloperBattleFromPause("escape") == second)
            throw new InvalidOperationException("The next battle reused the level-up battle owner.");
        await PlayDeveloperBattleToField("escape", "Escaped");
        CheckReturnCount(++returns, beforeEscape.Map, beforeEscape.X, beforeEscape.Y);
        await WalkAfterBattle("Right", () => _session.Snapshot.X == beforeEscape.X + 1, "walk after escaping the second battle");

        void CheckReturnCount(int expected, string map, int x, int y)
        {
            if (_session.Snapshot.Map != map || _session.Snapshot.X != x || _session.Snapshot.Y != y ||
                _session.Signals.Count(signal => signal.Kind == "WildBattleReturned") != expected)
                throw new InvalidOperationException("The battle must acknowledge exactly one return to its originating tile.");
        }
    }

    private async Task<string> BeginDeveloperBattleFromPause(string label)
    {
        TrainerProofKey(Key.Enter);
        var pause = _session.Events!.Menus001!;
        if (pause.Page != "Pause") throw new InvalidOperationException("The field input did not reopen PAUSE.");
        var field = pause.Snapshot.Entries;
        for (int i = 0; i < field.Count && field[pause.Snapshot.Selection] != DeveloperText.DevOptions; i++)
            TrainerProofKey(Key.Down);
        if (field[pause.Snapshot.Selection] != DeveloperText.DevOptions)
            throw new InvalidOperationException("DEV OPTIONS is missing from the development PAUSE menu.");
        TrainerProofKey(Key.Z);
        await CaptureDeveloperViewport($"developer-battle-{label}-options");
        SelectDeveloperEntry(DeveloperText.Battle);
        SelectDeveloperEntry(DeveloperText.StartBattle);
        SelectDeveloperEntry(TraversalSession.DeveloperOpponents[0].Name);

        if (CurrentBattleSnapshot() is not { } started)
            throw new InvalidOperationException("Starting singles did not create a real encounter. " + _session.WildFailure);
        if (pause.IsOpen || _productPause || _developerFieldMenu?.Visible == true)
            throw new InvalidOperationException("The PAUSE or Developer Tools modal retained ownership after starting singles.");

        await WaitDeveloperFrame(() => _battleVisual003.Sample.Event?.Kind == BattleVisualKind003.WildEntrance ||
            (!_battleVisual003.Busy && _session.WildMenu?.Phase == "Actions"), "reach the battle entrance", 1200);
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => !_battleVisual003.Busy && _session.WildMenu?.Phase is "Actions" or "Moves",
            "accept Z and reach the battle command menu", 1200);
        await CaptureDeveloperViewport($"developer-battle-{label}-actions");
        GD.Print($"DEVELOPER_BATTLE_STARTED {label} {started.ExecutionId}");
        return started.ExecutionId;
    }

    internal async Task PlayDeveloperBattleToField(string label, string outcome, MoveId? selectedMove = null,
        string? expectedNotice = null)
    {
        bool executed = false, sawResult = false, sawNotice = false;
        int resultConfirmations = 0;
        for (int frame = 0; frame < 4800; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (_battleVisual003.WaitingForConfirmation)
            {
                var message = _battleVisual003.Sample.Event!;
                if (resultConfirmations++ == 0)
                    await CaptureDeveloperViewport($"developer-battle-{label}-message");
                TrainerProofKey(Key.Z);
                if (_battleVisual003.Sample.Event?.Id == message.Id)
                    throw new InvalidOperationException($"Z was swallowed on the visible battle message {message.MessageTag008}.");
                continue;
            }
            if (_battleVisual003.Busy) continue;
            if (_session.Evolution105 is { } evolution)
            {
                if (evolution.WaitingForConfirmation) TrainerProofKey(Key.Z);
                continue;
            }
            var battle = _session.WildMenu?.Snapshot;
            if (battle is null)
            {
                if (_session.SaveBlockedReason is not null) continue;
                if (!executed || !sawResult || (expectedNotice is not null && !sawNotice) ||
                    _trainerOverlay?.Visible == true || CurrentBattleSnapshot() is not null)
                    throw new InvalidOperationException($"The battle did not finish {outcome} through its visible result and return.");
                await CaptureDeveloperViewport($"developer-battle-{label}-field");
                GD.Print($"DEVELOPER_BATTLE_RETURNED {label} {outcome} confirmations={resultConfirmations}");
                return;
            }

            if (battle.Phase == "Actions")
            {
                if (selectedMove is null && battle.ActionSelection != 3)
                    TrainerProofKey(battle.ActionSelection < 2 ? Key.Down : Key.Right);
                else
                {
                    TrainerProofKey(Key.Z);
                    if (selectedMove is null)
                        executed = _session.WildMenu?.Results.LastOrDefault() is { Accepted: true };
                }
            }
            else if (battle.Phase == "Moves")
            {
                if (selectedMove is null) { TrainerProofKey(Key.X); continue; }
                int slot = Array.FindIndex(battle.Moves.ToArray(), move => move.Id == selectedMove);
                if (slot < 0) throw new InvalidOperationException($"The scenario lacks the selected move {selectedMove}.");
                if (battle.MoveSelection != slot)
                {
                    TrainerProofKey(BattleMenuGrid001.Toward(battle.MoveSelection, slot) switch
                    {
                        CampaignBattleCommand.Down => Key.Down, CampaignBattleCommand.Up => Key.Up,
                        CampaignBattleCommand.Left => Key.Left, CampaignBattleCommand.Right => Key.Right,
                        _ => throw new InvalidOperationException("The intended move has no navigation path.")
                    });
                    continue;
                }
                TrainerProofKey(Key.Z);
                executed = LastResolvedBattleTurn()?.Player is { Executed: true } action && action.Move == selectedMove;
                if (!executed)
                    throw new InvalidOperationException("Z did not execute the selected move. " + _session.WildMenu?.Diagnostic);
            }
            else if (battle.Phase is "Message" or "Result")
            {
                if (battle.Phase == "Result")
                {
                    if (battle.Outcome != outcome) throw new InvalidOperationException("Unexpected result " + battle.Outcome);
                    sawResult = true;
                    await CaptureDeveloperViewport($"developer-battle-{label}-result");
                    await HoldResultConfirmation();
                }
                else
                {
                    if (expectedNotice is not null && battle.Message.Contains(expectedNotice, StringComparison.Ordinal))
                    {
                        if (sawNotice) throw new InvalidOperationException("The same level-up notice was shown twice.");
                        sawNotice = true;
                        await CaptureDeveloperViewport($"developer-battle-{label}-move-unavailable");
                    }
                    TrainerProofKey(Key.Z);
                }
                if (_session.WildMenu?.Snapshot.Revision == battle.Revision)
                    throw new InvalidOperationException($"Z did not acknowledge {battle.Phase}: {battle.Message} " +
                        _session.WildBattle?.ProgressionGap);
            }
            else throw new InvalidOperationException($"Unexpected battle phase {battle.Phase}: {battle.Message}");
        }
        throw new InvalidOperationException($"Timed out during {label}. Battle={CurrentBattleSnapshot()?.Phase}, " +
            $"visual={_battleVisual003.Sample.Event?.Kind}, save={_session.SaveBlockedReason}, pause={_productPause}.");
    }

    private async Task HoldResultConfirmation()
    {
        var code = ProductControls001.Physical(_productBindings, Key.Z);
        using var down = new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = true };
        using var repeat = new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = true, Echo = true };
        using var up = new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = false };
        Input.ParseInputEvent(down);
        Input.FlushBufferedEvents();
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Input.ParseInputEvent(repeat);
            Input.FlushBufferedEvents();
        }
        finally
        {
            Input.ParseInputEvent(up);
            Input.FlushBufferedEvents();
        }
    }

    private async Task WalkAfterBattle(string direction, Func<bool> reached, string stage)
    {
        Inject(direction);
        try { await WaitDeveloperFrame(reached, stage, 600); }
        finally { Inject(null); }
        await WaitDeveloperFrame(() => _session.SaveBlockedReason is null, "settle movement: " + stage);
    }
}

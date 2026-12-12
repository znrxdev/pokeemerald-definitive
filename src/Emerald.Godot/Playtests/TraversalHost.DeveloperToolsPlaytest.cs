using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private async Task VerifyDeveloperTeam()
    {
        var initial = _session.Party.Slots[0]!;
        _session.Party.UpdateSlot(0, member => member with
        {
            CurrentHp = (ushort)(member.MaxHp - 3),
            Status = new(PrimaryStatusCondition.Poison),
            Moves = member.Moves.Select(move => move with { CurrentPp = 0 }).ToArray()
        });
        _session.Party.UpdateSlot(1, member => member with { CurrentHp = 0 });
        if (!_session.GameState.Inventory.TryRemove(ItemId.RareCandy, 1))
            throw new InvalidOperationException("The scenario needs a Rare Candy to check restocking.");

        TrainerProofKey(Key.Enter);
        var pause = _session.Events!.Menus001!;
        for (int item = 0; item < pause.Snapshot.Entries.Count && pause.Snapshot.Entries[pause.Snapshot.Selection] != DeveloperText.DevOptions; item++)
            TrainerProofKey(Key.Down);
        if (pause.Snapshot.Entries[pause.Snapshot.Selection] != DeveloperText.DevOptions)
            throw new InvalidOperationException("The scenario pause menu is missing DEV OPTIONS.");
        TrainerProofKey(Key.Z);
        await CaptureDeveloperViewport("developer-overview");
        SelectDeveloperEntry(DeveloperText.Team);
        SelectDeveloperEntry(DeveloperText.HealStatus);
        if (_session.Party.Slots[0] is not { Status.Condition: PrimaryStatusCondition.None } cured ||
            cured.CurrentHp != initial.MaxHp - 3 || cured.Moves.Any(move => move.CurrentPp != 0))
            throw new InvalidOperationException("Status healing changed HP or PP, or failed to cure Poison.");

        SelectDeveloperEntry(DeveloperText.RestorePp);
        if (!_session.Party.Slots[0]!.Moves.SequenceEqual(initial.Moves))
            throw new InvalidOperationException("Restore PP did not refill the prepared moves.");
        SelectDeveloperEntry(DeveloperText.ReviveParty);
        if (_session.Party.Slots[1] is not { } revived || revived.CurrentHp != revived.MaxHp / 2)
            throw new InvalidOperationException("Revive did not use the standard half-HP recovery.");
        SelectDeveloperEntry(DeveloperText.RefillSupplies);
        if (_session.GameState.Inventory.Count(ItemId.RareCandy) != 12)
            throw new InvalidOperationException("Supplies did not restock the scenario Bag.");
        SelectDeveloperEntry(DeveloperText.HealParty);
        if (_session.Party.Slots.OfType<PartyPokemon>().Any(member => member.CurrentHp != member.MaxHp))
            throw new InvalidOperationException("Full healing did not restore the party's HP.");
        await CaptureDeveloperViewport("developer-team");
        TrainerProofKey(Key.X);
        TrainerProofKey(Key.X);
    }

    private async Task VerifyDeveloperMap()
    {
        var destination = _session.DeveloperDestinations().Single(entry => entry.Position.Map == "MAP_ROUTE102");
        OpenDeveloperTool(DeveloperText.Map);
        await CaptureDeveloperViewport("developer-map");
        SelectDeveloperEntry(DeveloperText.FastTravel);
        SelectDeveloperEntry(destination.Name);
        await WaitDeveloperFrame(() => _session.Snapshot.Map == destination.Position.Map && _session.SaveBlockedReason is null,
            "travel through the integrated world");
        if (_session.Snapshot.X != destination.Position.X || _session.Snapshot.Y != destination.Position.Y)
            throw new InvalidOperationException("Fast travel did not settle on the selected arrival tile.");
    }

    private async Task VerifyBattleEvolution(bool trainer)
    {
        if (_developerScenario?.Id != DeveloperScenarioId.Evolution ||
            _session.Party.Active is not { Pokemon: { Species: SpeciesId.Treecko, Level: 15 } } treecko)
            throw new InvalidOperationException("Load a fresh Evolution scenario for this playtest.");
        var map = _session.Snapshot;
        var edges = new[] { 3, 12, 23, 36, 202, 216, 227, 236 }.SelectMany(x =>
            new[] { 6, 17, 31, 49, 72, 96 }.Select(y => new Vector2I(x, y))).ToArray();
        var blackEdges = new[] { 0, 8, 30, 210, 231, 239 }.SelectMany(x =>
            new[] { 0, 14, 44, 84, 102, 111 }.Select(y => new Vector2I(x, y))).ToArray();
        using var field = _viewport.GetTexture().GetImage();
        int returns = _session.Signals.Count(signal => signal.Kind == "WildBattleReturned");

        if (trainer)
        {
            TrainerProofKey(Key.Z);
            await WaitDeveloperFrame(() =>
            {
                if (CurrentBattleSnapshot() is not null) return true;
                if (_session.Events?.CanConfirmDialogue == true) TrainerProofKey(Key.Z);
                return false;
            }, "finish the trainer greeting");
        }
        else OpenDeveloperTool(DeveloperText.Battle, DeveloperText.StartBattle, TraversalSession.DeveloperOpponents[0].Name);
        await WaitDeveloperFrame(() => !_battleVisual003.Busy && CurrentBattleSnapshot()?.Phase == "Actions", "start the Treecko battle", 1500);
        using (var battle = _viewport.GetTexture().GetImage())
            if (LooksLikeField(battle)) throw new InvalidOperationException("This battle needs a pixel reference distinct from the field.");
        int resultFrames = 0;
        int evolutionFrames = 0;
        bool capturedGrovyle = false;
        for (int frame = 0; frame < 3600; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var scene = _session.Evolution105;
            if (scene is not null)
            {
                bool resultOwnsField = trainer
                    ? _session.Events?.TrainerBattles?.Phase == TrainerCampaignPhase098.Evolving105 : _session.WildOwnsInput;
                if (!_session.BattleEvolutionOwnsInput105 || !resultOwnsField ||
                    _trainerOverlay?.Visible != true || _evolutionOverlay105?.Visible != true ||
                    scene.Proposal.Before.Pokemon.Level != 16)
                    throw new InvalidOperationException("Evolution lost the originating battle or the level-16 proposal.");
                evolutionFrames++;
                using var image = _viewport.GetTexture().GetImage();
                var particles = scene.Phase == EvolutionPhase105.Transformation ? scene.Graphics?.Particles : null;
                foreach (var point in blackEdges)
                {
                    if (particles?.Any(particle => Math.Abs(particle.X - point.X) <= 4 &&
                            Math.Abs(particle.Y - point.Y) <= 4) == true) continue;
                    var pixel = image.GetPixelv(point);
                    if (pixel.R == 0 && pixel.G == 0 && pixel.B == 0) continue;
                    image.SavePng(Path.Combine(_evidence!, "evolution-backdrop-failure.png"));
                    throw new InvalidOperationException($"Evolution backdrop was {pixel} at {point} during {scene.Phase}.");
                }
                if (!capturedGrovyle && scene is { Phase: EvolutionPhase105.Congratulations, TextComplete: true })
                {
                    bool hasSprite = Enumerable.Range(88, 64).Any(x => Enumerable.Range(32, 64)
                        .Any(y => image.GetPixel(x, y) != Colors.Black));
                    if (!hasSprite || !scene.Text.Contains("Grovyle", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("The evolution result did not show the evolved sprite and message.");
                    image.SavePng(Path.Combine(_evidence!, "battle-evolution-result.png"));
                    capturedGrovyle = true;
                }
                if (scene.WaitingForConfirmation) TrainerProofKey(Key.Z);
            }
            else if (evolutionFrames > 0)
            {
                if (_session.EvolutionOwnsInput105 || _session.WildOwnsInput || _trainerOverlay?.Visible == true ||
                    _evolutionOverlay105?.Visible == true || _battleVisual003.Busy)
                    throw new InvalidOperationException("The battle or evolution reopened at the field continuation.");
                break;
            }
            else
            {
                if (_session.Party.Active?.Pokemon.Level == 16)
                {
                    resultFrames++;
                    using var image = _viewport.GetTexture().GetImage();
                    if (_trainerOverlay?.Visible != true || LooksLikeField(image) ||
                        _battleVisual003.Sample.Event?.Kind == BattleVisualKind003.Return)
                        throw new InvalidOperationException("The world appeared before battle evolution.");
                }
                var view = CurrentBattleSnapshot();
                if (!_battleVisual003.Busy && view is { Phase: "Moves" } moves)
                {
                    if (moves.Moves[moves.MoveSelection].Id != MoveId.QuickAttack) TrainerProofKey(Key.Right);
                    TrainerProofKey(Key.Z);
                    if (LastResolvedBattleTurn()?.Player is not { Executed: true, Move: MoveId.QuickAttack })
                        throw new InvalidOperationException("Treecko's Quick Attack did not execute: " +
                            (_session.WildMenu?.Diagnostic ?? view.Message));
                }
                else if (_battleVisual003.WaitingForConfirmation ||
                    (!_battleVisual003.Busy && (view?.Phase is "Actions" or "Message" or "Result" ||
                        trainer && _session.Events?.CanConfirmDialogue == true)))
                    TrainerProofKey(Key.Z);
            }
        }
        bool returned = trainer
            ? _session.Events?.TrainerBattles?.Phase == TrainerCampaignPhase098.Completed
            : _session.Signals.Count(signal => signal.Kind == "WildBattleReturned") == returns + 1;
        if (resultFrames < 15 || evolutionFrames < 15 || !capturedGrovyle || !returned ||
            _session.Party.Active is not { Pokemon: { Species: SpeciesId.Grovyle, Level: 16 } } grovyle ||
            grovyle.Personality != treecko.Personality || _session.Snapshot.Map != map.Map ||
            _session.Snapshot.X != map.X || _session.Snapshot.Y != map.Y)
            throw new InvalidOperationException($"Battle evolution did not settle once on the originating field tile. " +
                $"Battle frames={resultFrames}, evolution frames={evolutionFrames}, phase={_session.WildMenu?.Phase}, " +
                $"battle message={_session.WildMenu?.Snapshot.Message}.");

        await WaitDeveloperFrame(() =>
        {
            if (_session.SaveBlockedReason is null) return true;
            if (trainer && _session.Events?.CanConfirmDialogue == true) TrainerProofKey(Key.Z);
            return false;
        }, "leave the battle input boundary");
        OpenDeveloperTool(DeveloperText.Battle, DeveloperText.StartBattle,
            TraversalSession.DeveloperOpponents.Single(opponent => opponent.Species == SpeciesId.Grovyle).Name);
        await WaitDeveloperFrame(() => !_battleVisual003.Busy && _session.WildMenu?.Snapshot is
            { Phase: "Actions", Player: SpeciesId.Grovyle, Opponent: SpeciesId.Grovyle }, "start a post-evolution battle", 1500);
        await CaptureDeveloperViewport("battle-after-evolution");
        var geometry = System.Text.Json.JsonSerializer.SerializeToElement(_trainerOverlay!.Geometry);
        bool HasGrovyleSide(bool player, string kind) => geometry.EnumerateArray().Any(row =>
            row.TryGetProperty("kind", out var tag) && tag.GetString() == kind &&
            row.TryGetProperty("species", out var species) && species.GetInt32() == (int)SpeciesId.Grovyle &&
            row.TryGetProperty("player", out var side) && side.GetBoolean() == player);
        if (!HasGrovyleSide(false, "battler") ||
            (!HasGrovyleSide(true, "battler") && !HasGrovyleSide(true, "battler-sprite-unavailable")))
            throw new InvalidOperationException("The post-evolution battle did not resolve Grovyle by battler side.");
        TrainerProofKey(Key.Z);
        if (_session.WildMenu?.Snapshot is { Phase: "Moves" } grovyleMoves &&
            grovyleMoves.Moves[grovyleMoves.MoveSelection].Id != MoveId.QuickAttack) TrainerProofKey(Key.Right);
        TrainerProofKey(Key.Z);
        if (LastResolvedBattleTurn()?.Player is not { Executed: true, Move: MoveId.QuickAttack })
            throw new InvalidOperationException("Grovyle could not execute Quick Attack after evolution.");
        GD.Print($"BATTLE_EVOLUTION PASS {resultFrames} result frames, {evolutionFrames} evolution frames. " +
            (HasGrovyleSide(true, "battler") ? "Player back loaded." : "Player back requires local art."));

        bool LooksLikeField(Image image) => edges.Count(point => image.GetPixelv(point) == field.GetPixelv(point)) >= 40;
    }
}

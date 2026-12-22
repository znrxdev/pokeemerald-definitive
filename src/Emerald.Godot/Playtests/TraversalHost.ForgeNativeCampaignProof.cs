using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Godot;
using File = System.IO.File;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private async Task ProveForgeNativeCampaign(string mode)
    {
        string? package = _forgeLaunch?.Package.Project.Id;
        bool creekside = package is "forge-creekside-ranger" or "forge-creekside-first-aid";
        string map = creekside ? "MAP_FORGE_CREEK" : "MAP_FORGE_NATIVE_SEQUENCE";
        string label = creekside ? "creekside" : "garden";
        string guide = creekside ? "trail-keeper" : "guide";
        string ranger = creekside ? "ranger-vale" : "ranger";
        string opening = creekside ? "Wait here by the path. Ranger Vale is coming." : "Stay here. The ranger is coming.";
        if (mode == "sequence-edited")
            opening = "By the creek, wait here for Ranger Vale.";
        string closing = creekside ? "Follow the creek east to practice in the tall grass." : "The meadow is open for field practice.";
        ushort west = creekside ? (ushort)7 : (ushort)3;
        ushort east = creekside ? (ushort)8 : (ushort)5;
        ushort sceneY = creekside ? (ushort)5 : (ushort)3;
        var spawn = new MapPosition(map, creekside ? (ushort)8 : (ushort)4, checked((ushort)(sceneY + 2)));
        var events = _session.Events!;
        if (!creekside && package != "forge-native-campaign-lab" ||
            events.TrainerBattles is null || !_session.IsCampaign)
            throw new InvalidOperationException("Open a native ranger trial through the campaign host.");

        if (mode == "sequence-reload")
        {
            AssertRangerTrialComplete(creekside, guide, ranger);
            if (!File.Exists(SaveFile) || _session.WorldSnapshot.Position != new MapPosition(map, west, sceneY) &&
                _session.WorldSnapshot.Position != new MapPosition(map, east, sceneY))
                throw new InvalidOperationException("The package did not restore the trial's saved position.");
            await ForgeStep(Facing.Down);
            if (events.IsActive)
                throw new InvalidOperationException("The finished coordinate trigger started again.");
        }
        else
        {
            if (_session.WorldSnapshot.Position != spawn || File.Exists(SaveFile) ||
                !_session.Actors.Any(actor => actor.LocalId == guide) || _session.Actors.Any(actor => actor.LocalId == ranger))
                throw new InvalidOperationException("The trial needs its fresh state and conditional actors.");
            ushort x = mode == "sequence-left" ? west : east;
            uint beforeMoney = _session.GameState.Wallet.Money;
            uint beforeExp = _session.Party.Active!.Pokemon.Experience;
            int beforeBalls = _session.GameState.Inventory.Count(ItemId.GreatBall);
            if (x != spawn.X) await ForgeStep(x < spawn.X ? Facing.Left : Facing.Right);
            Inject(nameof(Facing.Up));
            await WaitForge(() => events.IsActive, "enter the trial through the coordinate trigger");
            Inject(null);
            if (mode == "sequence-expressions")
            {
                await CaptureReaction(guide, "guide");
                await AcknowledgeForgeDialogue("Stay close!", "escort-invitation", settle: false);
                Inject(nameof(Facing.Left));
                await CaptureReaction("PLAYER", "player");
                Inject(null);
            }
            await WaitForge(() => events.Snapshot.Dialogue is not null, "finish the opening choreography");

            async Task CaptureReaction(string actor, string shot)
            {
                await WaitForge(() => events.Emotes.Any(pose => pose.ObjectId == actor && pose.Age >= 6),
                    $"show expression above {actor}");
                await CaptureForgeViewport($"reaction-{shot}");
                await WaitForge(() => events.Emotes.Count == 0, $"finish expression above {actor}");
            }
            var scenePosition = new MapPosition(map, x, sceneY);
            if (_session.WorldSnapshot.Position != scenePosition ||
                !_session.Actors.Any(actor => actor.LocalId == guide && actor.X == (creekside ? 6 : 4) && actor.Y == sceneY))
                throw new InvalidOperationException("The player and guide did not complete their scripted paths.");
            Inject(nameof(Facing.Left));
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Inject(null);
            if (_session.WorldSnapshot.Position != scenePosition)
                throw new InvalidOperationException("Field input leaked into the active trial.");
            await AcknowledgeForgeDialogue(opening, $"{label}-approach", settle: false);
            await WaitForge(() => events.TrainerBattles.Phase == TrainerCampaignPhase.Intro,
                "start the ordinary trainer introduction");
            if (!_session.Actors.Any(actor => actor.LocalId == ranger && actor.X == (creekside ? 9 : 7) && actor.Y == (creekside ? 5 : 4)))
                throw new InvalidOperationException("The ranger failed to appear and approach.");
            await AcknowledgeForgeDialogue("Let's test your team.", $"{label}-ranger-intro", settle: false);
            await WinForgeTrainerBattle(events, x == west ? MoveId.MegaDrain : MoveId.QuickAttack,
                "Well done, trainer.", $"{label}-ranger");
            await AcknowledgeForgeDialogue(closing, $"{label}-trial-end");
            AssertRangerTrialComplete(creekside, guide, ranger);
            if (_session.WorldSnapshot.Position != scenePosition ||
                _session.GameState.Wallet.Money != beforeMoney + 120 ||
                _session.Party.Active!.Pokemon.Experience <= beforeExp ||
                _session.GameState.Inventory.Count(ItemId.GreatBall) != beforeBalls + 1)
                throw new InvalidOperationException("The trial did not return to the player with its ordinary EXP and rewards.");

            await SaveForgeCampaignProof();

            await WalkToRangerTrialGrass(map, x == west, creekside);
            for (int attempt = 0; attempt < 60 && _session.WildMenu is null; attempt++)
            {
                var at = _session.WorldSnapshot.Position;
                int before = _session.Snapshot.CompletedSteps;
                Facing next = (creekside ? at.X < 3 : at.X == 6) ? Facing.Right : Facing.Left;
                Inject(next.ToString());
                await WaitForge(() => _session.Snapshot.CompletedSteps >= before + 1, "make an ordinary step at the meadow");
                Inject(null);
                if (_session.WildMenu is null)
                    await WaitForge(() => _session.SaveBlockedReason is null || _session.WildMenu is not null, "settle the meadow step");
            }
            if (_session.WildMenu?.Snapshot is not { Opponent: SpeciesId.Poochyena or SpeciesId.Zigzagoon, OpponentLevel: 4 or 5 })
                throw new InvalidOperationException("Walking through native grass did not start a wild encounter from its table.");
            var grassEntry = _session.WorldSnapshot.Position;
            await PlayDeveloperBattleToField("native-meadow", "Won", MoveId.QuickAttack);
            if (_session.WorldSnapshot.Position != grassEntry)
                throw new InvalidOperationException("The native wild encounter changed the field position.");
            await ForgeStep(Facing.Left);
        }

        await CaptureForgeViewport($"forge-{mode}-final");
        File.WriteAllText(Path.Combine(_evidence!, "forge-result.json"), JsonSerializer.Serialize(new
        {
            status = "PASS", mode, position = _session.WorldSnapshot.Position, save = SaveFile
        }));
        GD.Print($"FORGE_PLAYTEST PASS {mode}");
        GetTree().Quit();
    }

    private async Task WalkToRangerTrialGrass(string map, bool west, bool creekside)
    {
        const string orchard = "MAP_FORGE_ORCHARD";
        var trialMap = _session.Catalogue.Find(map)!;
        if (creekside)
        {
            await WalkForgeRoute(trialMap, 2, 5);
            await ForgeStep(Facing.Up);
            await ForgeDialogue("Vale recorded your win. The orchard is to the east.", "creekside-trainer-defeated-branch");
            await WalkForgeRoute(trialMap, 17, 5);
            await ForgeStep(Facing.Right);
            await ForgeStep(Facing.Down);
            await WalkForgeRoute(_session.Catalogue.Find(orchard)!, 1, 7);
        }
        else
        {
            await ForgeStep(west ? Facing.Right : Facing.Left);
            Inject(nameof(Facing.Down));
            await WaitForge(() => _session.Snapshot.Facing == Facing.Down, "turn toward the practice notice");
            Inject(null);
            await WaitForge(() => _session.SaveBlockedReason is null, "settle facing at the practice notice");
            await ForgeDialogue("The ranger has recorded your win.", "garden-trainer-defeated-branch");
            await WalkForgeRoute(trialMap, 6, 6);
        }
    }

    private void AssertRangerTrialComplete(bool creekside, string guide, string ranger)
    {
        if (_forgeLaunch?.Package.Project.Id == "forge-creekside-first-aid" &&
            (!_session.WorldSnapshot.Flags.Contains(NativeWorldAdapter.FlagKey("creekside-first-aid")) ||
             !_session.WorldSnapshot.Flags.Contains(NativeWorldAdapter.FlagKey("creekside-field-kit")) ||
             _session.Party.Slots.OfType<PartyPokemon>().Any(member => member.CurrentHp != member.MaxHp)))
            throw new InvalidOperationException("The first-aid event did not keep the healed party and reward flags.");

        string stage = creekside ? "creekside-trial-stage" : "garden-stage";
        string flag = creekside ? "creekside-trial-finished" : "trial-finished";
        if (_session.WorldSnapshot.Vars.GetValueOrDefault(NativeWorldAdapter.VariableKey(stage)) != 1 ||
            !_session.WorldSnapshot.Flags.Contains(NativeWorldAdapter.FlagKey(flag)) ||
            _session.Actors.Any(actor => actor.LocalId == guide || actor.LocalId == ranger))
            throw new InvalidOperationException("The trial stage and actor departures were not committed.");
    }

    private async Task WinForgeTrainerBattle(WorldEventSession events, MoveId move, string? defeatText, string label)
    {
        bool playedMove = false;
        for (int frame = 0; frame < 4800; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (_battleVisual.WaitingForConfirmation)
            {
                TrainerProofKey(Key.Z);
                continue;
            }
            if (_battleVisual.Busy) continue;
            if (events.TrainerBattles!.Phase == TrainerCampaignPhase.DefeatText)
            {
                if (!playedMove) throw new InvalidOperationException("The trainer resolved without a selected move.");
                await WaitForge(() => events.Snapshot.Dialogue is not null, "show the trainer defeat line");
                await AcknowledgeForgeDialogue(defeatText ?? events.Snapshot.Dialogue!.RawText, $"{label}-victory", settle: false);
                return;
            }
            if (_trainerMenu?.Snapshot is not { } battle)
                throw new InvalidOperationException($"Trainer input was lost in {events.TrainerBattles.Phase}.");
            if (battle.Phase == "Actions")
            {
                if (!playedMove) await CaptureForgeViewport($"{label}-battle");
                TrainerProofKey(Key.Z);
            }
            else if (battle.Phase == "Moves")
            {
                if (battle.Moves[battle.MoveSelection].Id == move)
                {
                    TrainerProofKey(Key.Z);
                    playedMove |= events.TrainerBattles.ActiveSession!.LastResolvedTurn?.Player.Executed == true;
                }
                else TrainerProofKey(Key.Right); // General Forge start has Mega Drain and Quick Attack in that order.
            }
            else if (battle is { Phase: "Message", Message: "The turn has resolved." } &&
                     events.TrainerBattles.ActiveSession?.LastResolvedTurn is not null)
                TrainerProofKey(Key.Z);
            else
                throw new InvalidOperationException($"Unexpected trainer input phase {battle.Phase}: {battle.Message} ({label}).");
        }
        throw new InvalidOperationException($"Timed out waiting for the trainer result in {events.TrainerBattles!.Phase}.");
    }
}

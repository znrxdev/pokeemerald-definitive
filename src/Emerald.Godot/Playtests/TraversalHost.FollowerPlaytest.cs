#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;
using File = System.IO.File;

public partial class TraversalHost
{
    private bool _followerPlaytestChecked;

    private async void StartFollowerPlaytest()
    {
        if (_followerPlaytestChecked) return;
        _followerPlaytestChecked = true;
        string? mode = OS.GetCmdlineUserArgs().FirstOrDefault(arg =>
            arg.StartsWith("--follower-playtest=", StringComparison.Ordinal))?.Split('=', 2)[1];
        if (mode is null) return;

        try
        {
            var root = new DirectoryInfo(Path.GetTempPath()).Parent;
            if (mode is not ("write" or "read" or "reverse" or "edge" or "field" or "art" or "journey") || root is null ||
                !root.Name.StartsWith("EmeraldTesting-", StringComparison.Ordinal) ||
                !string.Equals(_saveDirectory, Path.Combine(root.FullName, "saves"), StringComparison.OrdinalIgnoreCase) ||
                _evidence is null || !Path.GetFullPath(_evidence).StartsWith(root.FullName + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase) || !File.Exists(SaveFile))
                throw new InvalidOperationException("Follower playtest requires a private prepared save and output.");

            Directory.CreateDirectory(_evidence);
            await FollowerWait(() => _session.SaveBlockedReason is null, "world ready");
            if (_session.Snapshot.Map != "MAP_PETALBURG_CITY" ||
                _session.GameState.IdentityOrigin != PlayerIdentityOrigin001.RestoredV2)
                throw new InvalidOperationException("Expected a compatible Petalburg test save.");

            if (mode is "write" or "art")
            {
                var identity = _session.GameState.PlayerIdentity!;
                var fixtureRandom = new Sfc32Random(984);
                var member = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Zigzagoon, 4, ref fixtureRandom) with
                {
                    OriginalTrainerId = identity.OriginalTrainerId,
                    Origin005 = _session.Party.Active!.Origin005! with { MetLevel = 4, ShinyModifier = false }
                };
                if (_session.FollowerPersonality is not null || FindFollowerArt(member) is null)
                    throw new InvalidOperationException("Expected a non-shiny Zigzagoon with integrated field art.");
                _session.Party.Add(member);
                await PickFollowerMenu("FOLLOW");
                if (_session.FollowerPersonality != member.Personality)
                    throw new InvalidOperationException("FOLLOW did not select the test member.");
                await WalkFollowerRight();
                Vector2 first = await FrameWithFollower("follower-after-first-step");
                await WalkFollowerRight();
                Vector2 second = await FrameWithFollower("follower-after-second-step");
                if (second - first != new Vector2(16, 0))
                    throw new InvalidOperationException("The follower did not move to the next tile.");
                if (mode == "art") await VerifyLocalFollowerArt();
                else await SaveFollowerPlaytest(member.Personality);
            }
            else
            {
                uint? expected = _session.Party.Slots.Single(member => member?.Pokemon.Species == SpeciesId.Zigzagoon)?.Personality;
                if (expected is null || _session.FollowerPersonality != expected)
                    throw new InvalidOperationException("Continue did not restore the selected follower.");
                await WalkFollowerRight();
                await FrameWithFollower("follower-after-continue");
                if (mode == "read")
                {
                    await PickFollowerMenu("STOP FOLLOW");
                    await WalkFollowerRight();
                    await CaptureFollowerPlaytest("follower-after-stop");
                    if (_session.FollowerPersonality is not null || _followerSprite?.Visible == true)
                        throw new InvalidOperationException("STOP FOLLOW did not clear the visible follower.");
                }
                else
                {
                    if (_session.Snapshot is not { X: 7, Y: 11 })
                        throw new InvalidOperationException("The motion run starts from the Petalburg (6,11) test save.");
                    switch (mode)
                    {
                        case "reverse": await VerifyFollowerReversals(); break;
                        case "edge": await VerifyFollowerConnectedEdge(); break;
                        case "field": await VerifyFollowerFieldActions(); break;
                        case "journey": await VerifyFollowerJourney(); break;
                    }
                }
            }

            GD.Print("FOLLOWER_PLAYTEST PASS " + mode);
            GetTree().Quit();
        }
        catch (Exception error) { Fail(error); }
    }

    private async Task SaveFollowerPlaytest(uint expected)
    {
        TrainerProofKey(Key.Enter);
        SelectFollowerPlaytestMenu("Pause", "SAVE");
        TrainerProofKey(Key.Z);
        if (_sourceSave008 == SourceSavePhase.Overwrite)
        {
            TrainerProofKey(Key.Up);
            TrainerProofKey(Key.Z);
        }
        await FollowerWait(() => _sourceSave008 == SourceSavePhase.Success, "save menu confirmation");
        using var save = JsonDocument.Parse(File.ReadAllBytes(SaveFile));
        if (save.RootElement.GetProperty("schemaVersion").GetInt32() != 17 ||
            save.RootElement.GetProperty("state").GetProperty("followerPersonality").GetUInt32() != expected)
            throw new InvalidOperationException("The menu did not save the selected identity.");
        await CaptureFollowerPlaytest("follower-saved");
    }

    private async Task VerifyLocalFollowerArt()
    {
        var sprite = _followerSprite!;
        if (sprite.RegionRect.Size != new Vector2(18, 18) || sprite.Offset != new Vector2(2, -8))
            throw new InvalidOperationException("The local Zigzagoon test sheet did not replace the integrated sheet.");
        await PickFollowerMenu("FOLLOW", "MUDKIP");
        await WalkFollowerRight();
        await FrameWithFollower("follower-local-art-switch");
        if (_followerSprite != sprite || _session.Follower?.Member.Pokemon.Species != SpeciesId.Mudkip ||
            sprite.RegionRect.Size != new Vector2(24, 30) || sprite.Offset != new Vector2(-3, -10))
            throw new InvalidOperationException("Selecting another species did not bind its local sheet and anchor.");
    }

    private async Task PickFollowerMenu(string command, string species = "ZIGZAGOON")
    {
        TrainerProofKey(Key.Enter);
        SelectFollowerPlaytestMenu("Pause", "POKéMON");
        var menu = _session.Events!.Menus001!;
        string label = menu.Snapshot.Entries.Single(entry => entry.StartsWith(species + " ", StringComparison.OrdinalIgnoreCase));
        SelectFollowerPlaytestMenu("Party", label);
        SelectFollowerPlaytestMenu("PartyAction", command, confirm: false);
        await CaptureFollowerPlaytest("follower-menu-" + command.Replace(' ', '-').ToLowerInvariant());
        TrainerProofKey(Key.Z);
        TrainerProofKey(Key.X);
        TrainerProofKey(Key.X);
        if (menu.IsOpen) throw new InvalidOperationException("The party menu did not close.");
    }

    private void SelectFollowerPlaytestMenu(string page, string label, bool confirm = true)
    {
        var menu = _session.Events!.Menus001!;
        var view = menu.Snapshot;
        if (view.Page != page || !view.Entries.Contains(label))
            throw new InvalidOperationException($"Missing menu entry {page}/{label}: {string.Join(", ", view.Entries)}");
        for (int remaining = view.Entries.Count; menu.Snapshot.Entries[menu.Snapshot.Selection] != label; remaining--)
        {
            if (remaining == 0) throw new InvalidOperationException("The menu did not move to the requested entry.");
            TrainerProofKey(Key.Down);
        }
        if (confirm) TrainerProofKey(Key.Z);
    }

    private Task WalkFollowerRight() => WalkSingleFollowerStep(Facing.Right);

    private async Task WalkSingleFollowerStep(Facing direction)
    {
        var before = _session.Snapshot;
        Inject(direction.ToString());
        await FollowerWait(() => _session.Snapshot.Phase == "Walking", "begin walking");
        Inject(null);
        await FollowerWait(() => _session.Snapshot.Phase == "Idle", "end walking");
        if (Pixel(before.To).DistanceTo(Pixel(_session.Snapshot.To)) != 16 || _session.Snapshot.Map != before.Map ||
            _session.Snapshot.CompletedSteps != before.CompletedSteps + 1)
            throw new InvalidOperationException("The player did not move exactly one tile.");
    }

    private async Task VerifyFollowerReversals()
    {
        await RenderFollowerStep(Facing.Left, "right-to-left");
        await RenderFollowerStep(Facing.Right, "left-to-right", running: true);
        await RenderFollowerStep(Facing.Up, "right-to-up");
        await RenderFollowerStep(Facing.Down, "up-to-down", running: true);
        await RenderFollowerStep(Facing.Up, "down-to-up");
        for (int i = 0; i < 4; i++)
            await RenderFollowerStep(i % 2 == 0 ? Facing.Down : Facing.Up, running: true);
    }

    private async Task ReachFollowerRoute102()
    {
        for (int i = 7; i < 15; i++) await RenderFollowerStep(Facing.Right, running: true);
        for (int i = 11; i < 17; i++) await RenderFollowerStep(Facing.Down, running: true);
        for (int i = 15; i < 29; i++) await RenderFollowerStep(Facing.Right, running: true);
        await RenderFollowerStep(Facing.Right, "petalburg-to-route102");
        if (_session.Snapshot is not { Map: "MAP_ROUTE102", X: 0, Y: 7 })
            throw new InvalidOperationException("The fixture did not cross the continuous Petalburg edge.");
    }

    private async Task VerifyFollowerConnectedEdge()
    {
        await ReachFollowerRoute102();
        await RenderFollowerStep(Facing.Down, "follower-through-the-edge");
        await RenderFollowerStep(Facing.Left, "route102-to-petalburg");
        if (_session.Snapshot is not { Map: "MAP_PETALBURG_CITY", X: 29, Y: 18 })
            throw new InvalidOperationException("The fixture did not return to Petalburg at the next lane.");
        await RenderFollowerStep(Facing.Right, "reverse-at-the-edge", running: true);
        if (_session.Snapshot is not { Map: "MAP_ROUTE102", X: 0, Y: 8 })
            throw new InvalidOperationException("The fixture did not turn straight back across the edge.");
    }

    private async Task VerifyFollowerJourney()
    {
        await ReachFollowerRoute102();
        for (int i = 0; i < 2; i++) await RenderFollowerStep(Facing.Down, running: true);
        for (int i = 0; i < 7; i++) await RenderFollowerStep(Facing.Right, running: true);

        // Give the leader one newly-supported move in the disposable test session.
        _session.Party.UpdateSlot(_session.Party.ActiveSlot,
            member => member with { Moves = [new((ushort)MoveId.BodySlam, 15, 15)] });
        await WalkSingleFollowerStep(Facing.Right);
        await VerifyFollowerTrainerBattle();
        await RenderFollowerStep(Facing.Right, running: true);
        for (int i = 0; i < 3; i++) await RenderFollowerStep(Facing.Down, running: true);
        await RenderFollowerStep(Facing.Down, "player-jumps-ledge", durationOverride: TraversalSession.LedgeJumpTicks);
        if (_session.Snapshot is not { X: 9, Y: 14 })
            throw new InvalidOperationException("The fixture did not land at the foot of the ledge.");
        await RenderFollowerStep(Facing.Right, "follower-jumps-ledge", followerJumps: true);
    }

    private async Task VerifyFollowerTrainerBattle()
    {
        if (_session.Events?.IsActive != true)
            throw new InvalidOperationException("The Route 102 trainer did not intercept the test route.");
        var selected = _session.FollowerPersonality;
        bool captured = false;
        bool usedMove = false;
        for (int frame = 0; frame < 1800; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (_session.Events.IsActive || _battleVisual003.Busy || _trainerMenu?.Snapshot is not null)
            {
                if (_followerSprite!.Visible || _session.FollowerPersonality != selected)
                    throw new InvalidOperationException("The battle did not keep the follower hidden and selected.");
                if (LastResolvedBattleTurn()?.Player is { Executed: true, Move: MoveId.BodySlam }) usedMove = true;
                if (_battleVisual003.WaitingForConfirmation) TrainerProofKey(Key.Z);
                if (_battleVisual003.Busy) continue;
                if (_trainerMenu?.Snapshot?.Phase == "Actions" && !captured)
                {
                    WriteFollowerViewport("follower-hidden-in-battle");
                    captured = true;
                }
                if (_trainerMenu?.Snapshot is not null || _session.Events.CanConfirmDialogue) TrainerProofKey(Key.Z);
            }
            else if (_session.SaveBlockedReason is null)
            {
                if (!captured || !usedMove || !_followerSprite!.Visible || _session.FollowerPersonality != selected)
                    throw new InvalidOperationException("Expected a completed Body Slam turn and a restored field companion.");
                WriteFollowerViewport("follower-after-battle");
                return;
            }
        }
        throw new InvalidOperationException("The follower battle did not return to the field.");
    }

    private async Task VerifyFollowerFieldActions()
    {
        for (int i = 7; i < 12; i++) await RenderFollowerStep(Facing.Right, running: true);
        for (int i = 11; i < 14; i++) await RenderFollowerStep(Facing.Down, running: true);
        await RenderBlockedFollowerStep(Facing.Down, "Object");

        Inject("Up");
        await FollowerWait(() => _session.Snapshot.Phase == "Turning", "turn to the follower");
        Inject(null);
        await FollowerWait(() => _session.Snapshot.Phase == "Idle", "face the follower");
        float groundOffset = _followerSprite!.Offset.Y;
        TrainerProofKey(Key.Z);
        if (_session.FollowerReactionElapsed == 0 || _session.Follower?.Pose.Facing != Facing.Down)
            throw new InvalidOperationException("The action key did not make the follower turn and react.");
        await CaptureFollowerPlaytest("follower-reacting");
        if (!_followerSprite.Visible || _followerSprite.Offset.Y >= groundOffset)
            throw new InvalidOperationException("The reaction did not render above the actor's ground anchor.");

        for (int i = 12; i > 9; i--) await RenderFollowerStep(Facing.Left, running: true);
        await RenderBlockedFollowerStep(Facing.Left, "Terrain");
        await RenderFollowerStep(Facing.Up, running: true);
        for (int i = 9; i < 15; i++) await RenderFollowerStep(Facing.Right, running: true);
        for (int i = 13; i < 17; i++) await RenderFollowerStep(Facing.Down, running: true);
        for (int i = 15; i < 20; i++) await RenderFollowerStep(Facing.Right, running: true);

        await RenderFollowerDoor(Facing.Up, "MAP_PETALBURG_CITY_POKEMON_CENTER_1F", "enter");
        await WalkSingleFollowerStep(Facing.Up);
        await CaptureFollowerPlaytest("follower-inside-building");
        if (_followerSprite is not { Visible: true })
            throw new InvalidOperationException("The follower did not return on foot inside the building.");
        await RenderFollowerStep(Facing.Down);
        await RenderFollowerDoor(Facing.Down, "MAP_PETALBURG_CITY", "exit");
        await WalkSingleFollowerStep(Facing.Right);
        await FrameWithFollower("follower-outside-building");
    }

    private async Task RenderBlockedFollowerStep(Facing direction, string reason)
    {
        var before = _session.Snapshot;
        var position = _followerSprite!.Position;
        Inject(direction.ToString());
        try
        {
            for (int frame = 0; frame < 45; frame++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                if (!_followerSprite.Visible || _followerSprite.Position != position ||
                    _session.Snapshot.CompletedSteps != before.CompletedSteps)
                    throw new InvalidOperationException("A blocked player step disturbed the follower.");
                if (_session.Snapshot is { Phase: "Blocked", LastOutcome: var actual })
                {
                    if (actual != reason) throw new InvalidOperationException($"Expected {reason} collision; got {actual}.");
                    WriteFollowerViewport($"follower-blocked-{reason.ToLowerInvariant()}");
                    Inject(null);
                    await FollowerWait(() => _session.Snapshot.Phase == "Idle", "settle blocked step");
                    return;
                }
            }
            throw new InvalidOperationException($"Did not observe the expected {reason} collision.");
        }
        finally { Inject(null); }
    }

    private async Task RenderFollowerDoor(Facing direction, string map, string label)
    {
        bool hid = false;
        var selected = _session.FollowerPersonality;
        Inject(direction.ToString());
        try
        {
            for (int frame = 0; frame < 150; frame++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                if (_session.Snapshot.Phase == "Walking") Inject(null);
                if (_session.WarpSnapshot.InputLocked)
                {
                    Inject(null);
                    if (_followerSprite!.Visible) throw new InvalidOperationException("The follower was drawn during a door warp.");
                    if (!hid) WriteFollowerViewport($"follower-door-{label}");
                    hid = true;
                }
                if (hid && _session.Snapshot.Map == map && _session.SaveBlockedReason is null)
                {
                    if (_followerSprite!.Visible || _session.FollowerPersonality != selected)
                        throw new InvalidOperationException("The warp did not preserve the follower preference and clear the old trail.");
                    return;
                }
            }
            throw new InvalidOperationException($"The door did not settle in {map}; {_session.WarpSnapshot}.");
        }
        finally { Inject(null); }
    }

    private async Task RenderFollowerStep(Facing direction, string? capture = null, bool running = false,
        int? durationOverride = null, bool followerJumps = false)
    {
        var before = _session.Snapshot;
        var target = Pixel(before.To);
        var start = _followerSprite!.Position;
        bool released = false;
        bool captured = false;
        bool moved = false;
        if (running) SetFollowerRunKey(true);
        Inject(direction.ToString());
        try
        {
            for (int frame = 0; frame < 90; frame++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var world = _session.Snapshot;
                if (_followerSprite is not { Texture: not null } sprite || !sprite.IsVisibleInTree())
                {
                    WriteFollowerViewport($"follower-hidden-{capture ?? direction.ToString()}");
                    throw new InvalidOperationException($"Follower hidden in {world.Map}/{world.Phase} at " +
                        $"{world.RemainingTicks}/{world.DurationTicks}; lifecycle={_session.Lifecycle?.Phase}; " +
                        $"event={_session.Events?.Snapshot.Phase}, domain={_session.Follower?.Pose}.");
                }
                if (world.Phase is "Walking" or "Transition" or "LedgeJump" && world.StepId == before.StepId + 1)
                {
                    if (!released)
                    {
                        Inject(null);
                        released = true;
                        int duration = durationOverride ?? (running ? TraversalSession.RunTicks : TraversalSession.WalkTicks);
                        if (world.DurationTicks != duration)
                            throw new InvalidOperationException($"Expected a {duration}-tick follower step.");
                    }
                    if (sprite.Position != start && sprite.Position != target) moved = true;
                    if (capture is not null && !captured && world.RemainingTicks <= world.DurationTicks / 2)
                    {
                        if (followerJumps && (_session.Follower?.Pose.Jumping != true ||
                            FindFollowerArt(_session.Follower.Value.Member) is not { } art ||
                            sprite.Offset.Y >= art.Actor.Height / 2f - art.AnchorY))
                            throw new InvalidOperationException("The follower did not render the ledge jump over its ground anchor.");
                        WriteFollowerViewport($"follower-mid-{capture}");
                        captured = true;
                    }
                }
                if (world.CompletedSteps == before.CompletedSteps + 1 && world.Phase == "Idle")
                {
                    if (!moved || sprite.Position != target || !_actorLayer.YSortEnabled ||
                        sprite.GetParent() != _avatar.GetParent() || sprite.ZIndex != _avatar.ZIndex)
                        throw new InvalidOperationException($"Follower step {direction} lacked shared depth or intermediate motion.");
                    if (capture is not null && !captured)
                        throw new InvalidOperationException($"No intermediate viewport frame for {capture}.");
                    return;
                }
            }
            throw new InvalidOperationException($"No continuous follower step {direction} from {before.Map} ({before.X},{before.Y}).");
        }
        finally
        {
            Inject(null);
            if (running) SetFollowerRunKey(false);
        }
    }

    private void SetFollowerRunKey(bool pressed)
    {
        var key = ProductControls001.Physical(_productBindings, Key.X);
        using var input = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed };
        Input.ParseInputEvent(input);
        Input.FlushBufferedEvents();
    }

    private async Task<Vector2> FrameWithFollower(string name)
    {
        await CaptureFollowerPlaytest(name);
        if (_followerSprite is not { Visible: true, Texture: not null } sprite ||
            _avatar.Position - sprite.Position != new Vector2(16, 0))
            throw new InvalidOperationException("The rendered follower must be one tile behind the player.");
        return sprite.Position;
    }

    private async Task FollowerWait(Func<bool> condition, string stage)
    {
        for (int frame = 0; frame < 180; frame++)
        {
            if (condition()) return;
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        throw new InvalidOperationException("Follower playtest timed out: " + stage);
    }

    private async Task CaptureFollowerPlaytest(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        WriteFollowerViewport(name);
    }

    private void WriteFollowerViewport(string name)
    {
        using var image = _viewport.GetTexture().GetImage();
        if (image.SavePng(Path.Combine(_evidence!, name + ".png")) != Error.Ok)
            throw new IOException("Could not write the follower playtest frame.");
    }
}
#endif

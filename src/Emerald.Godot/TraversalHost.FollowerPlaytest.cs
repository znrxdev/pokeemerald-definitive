#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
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
            if (mode is not ("write" or "read") || root is null ||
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

            if (mode == "write")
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
                    save.RootElement.GetProperty("state").GetProperty("followerPersonality").GetUInt32() != member.Personality)
                    throw new InvalidOperationException("The menu did not save the selected identity.");
                await CaptureFollowerPlaytest("follower-saved");
            }
            else
            {
                uint? expected = _session.Party.Slots.Single(member => member?.Pokemon.Species == SpeciesId.Zigzagoon)?.Personality;
                if (expected is null || _session.FollowerPersonality != expected)
                    throw new InvalidOperationException("Continue did not restore the selected follower.");
                await WalkFollowerRight();
                await FrameWithFollower("follower-after-continue");
                await PickFollowerMenu("STOP FOLLOW");
                await WalkFollowerRight();
                await CaptureFollowerPlaytest("follower-after-stop");
                if (_session.FollowerPersonality is not null || _followerSprite?.Visible == true)
                    throw new InvalidOperationException("STOP FOLLOW did not clear the visible follower.");
            }

            GD.Print("FOLLOWER_PLAYTEST PASS " + mode);
            GetTree().Quit();
        }
        catch (Exception error) { Fail(error); }
    }

    private async Task PickFollowerMenu(string command)
    {
        TrainerProofKey(Key.Enter);
        SelectFollowerPlaytestMenu("Pause", "POKéMON");
        var menu = _session.Events!.Menus001!;
        string label = menu.Snapshot.Entries.Single(entry => entry.StartsWith("ZIGZAGOON ", StringComparison.OrdinalIgnoreCase));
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

    private async Task WalkFollowerRight()
    {
        var before = _session.Snapshot;
        Inject("Right");
        await FollowerWait(() => _session.Snapshot.Phase == "Walking", "begin walking");
        Inject(null);
        await FollowerWait(() => _session.Snapshot.Phase == "Idle", "end walking");
        if (_session.Snapshot.X != before.X + 1 || _session.Snapshot.Y != before.Y ||
            _session.Snapshot.CompletedSteps != before.CompletedSteps + 1)
            throw new InvalidOperationException("The player did not move exactly one tile.");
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
        using var image = _viewport.GetTexture().GetImage();
        if (image.SavePng(Path.Combine(_evidence!, name + ".png")) != Error.Ok)
            throw new IOException("Could not write the follower playtest frame.");
    }
}
#endif

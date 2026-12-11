using Emerald.Application;
using Emerald.Battle;
using Emerald.World;
using Godot;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private async Task ProveRoute104TrainerSight()
    {
        const string trainerId = "route104-cindy";
        const string map = "MAP_ROUTE104";
        var before = new MapPosition(map, 10, 42);
        var approach = new MapPosition(map, 11, 42);
        var events = _session.Events!;
        var trainer = _session.Catalogue.Find(map)!.Objects.Single(actor => actor.LocalId == trainerId);
        if (_forgeLaunch?.Package.Project.Id != "legacy-route104" || _session.WorldSnapshot.Position != before ||
            trainer.NormalTrainerSightRange != 3 || events.IsActive)
            throw new InvalidOperationException("Start the published Cindy sight encounter just outside her view.");
        uint experience = _session.Party.Active!.Pokemon.Experience;
        uint money = _session.GameState.Wallet.Money;

        Inject(nameof(Facing.Right));
        await WaitForge(() => events.IsActive, "step into Cindy's sight");
        Inject(null);
        if (_session.WorldSnapshot.Position != approach ||
            !events.Sounds!.Requests.Any(cue => cue.Identity == "SE_PIN"))
            throw new InvalidOperationException("Cindy did not notice the player from the expected tile.");
        await CaptureForgeViewport("route104-cindy-noticed");
        await AcknowledgeForgeDialogue("I have a Pokemon that will surprise you.", "route104-cindy-approach", settle: false);
        if (!_session.Actors.Any(actor => actor.LocalId == trainerId && actor.X == 11 && actor.Y == 43))
            throw new InvalidOperationException("Cindy did not approach the player.");
        await WinForgeTrainerBattle(events, MoveId.MegaDrain, "You have won this match.", "route104-cindy");
        await WaitForge(() => _session.SaveBlockedReason is null && !events.RequiresNeutralInput, "finish Cindy's trainer event");
        if (_session.WorldSnapshot.Position != approach || _session.Party.Active!.Pokemon.Experience <= experience ||
            _session.GameState.Wallet.Money != money + 1400 ||
            !_session.WorldSnapshot.Flags.Contains("FLAG_FORGE_TRAINER_legacy-route104:route104-cindy"))
            throw new InvalidOperationException("Cindy's victory failed to settle the position, EXP, money or defeat flag.");

        await ForgeStep(Facing.Left);
        await ForgeStep(Facing.Right);
        if (events.IsActive || _session.WorldSnapshot.Position != approach)
            throw new InvalidOperationException("Cindy started another battle after defeat.");
        Inject(nameof(Facing.Down));
        await WaitForge(() => _session.Snapshot.Facing == Facing.Down, "turn to face Cindy again");
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle the turn beside Cindy");
        await ForgeDialogue("We have battled before. I will keep training.", "route104-cindy-revisit");
        await SaveForgeCampaignProof();
        GD.Print("FORGE_PLAYTEST PASS route104-sight");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();
    }
}

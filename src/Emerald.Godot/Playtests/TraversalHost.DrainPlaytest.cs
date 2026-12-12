using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private async Task ProveRoute104Drain()
    {
        var at = new MapPosition("MAP_ROUTE104", 29, 7);
        var events = _session.Events!;
        if (_forgeLaunch?.Package.Project.Id != "legacy-route104" || _session.WorldSnapshot.Position != at ||
            _session.Party.Active?.Pokemon.Species != SpeciesId.Treecko)
            throw new InvalidOperationException("Start the published Route 104 Forge package one tile north of Ivan.");

        int slot = _session.Party.ActiveSlot;
        _session.Party.UpdateSlot(slot, member => member with
        {
            CurrentHp = (ushort)(member.MaxHp - 12),
            Moves =
            [
                member.Moves.Single(move => move.MoveId == (int)MoveId.MegaDrain),
                new MoveState((int)MoveId.MudSport, MoveCatalog.Get(MoveId.MudSport).Pp, MoveCatalog.Get(MoveId.MudSport).Pp)
            ]
        });
        uint beforeExp = _session.Party.Active!.Pokemon.Experience;
        uint beforeMoney = _session.GameState.Wallet.Money;
        await WaitForForgeTrack("MUS_ROUTE104");
        TrainerProofKey(Key.Z);
        await AcknowledgeForgeDialogue("The water here attracts all sorts of Pokemon.", "drain-ivan-intro", settle: false);
        await WaitForge(FightReady, "open Ivan's Fight command", 1200);
        await WaitForForgeTrack("MUS_VS_TRAINER");

        var campaign = events.TrainerBattles!;
        var trainer = campaign.ActiveSession!;
        var battle = trainer.Battle;
        TrainerProofKey(Key.Z);
        if (_trainerMenu?.Snapshot is not { Phase: "Moves" } moves ||
            moves.Moves[moves.MoveSelection].Id != MoveId.MegaDrain)
            throw new InvalidOperationException("Treecko needs Mega Drain in its first move slot.");
        ushort beforeHp = battle.PlayerHp, opponentHp = battle.OpponentHp;
        byte beforePp = battle.PlayerPp[MoveId.MegaDrain];
        var beforeRandom = campaign.RandomState;
        await CaptureForgeViewport("drain-ivan-selection");
        TrainerProofKey(Key.Z);
        var turn = trainer.LastResolvedTurn;
        if (turn?.Player is not { Move: MoveId.MegaDrain, Executed: true } resolved ||
            resolved.DrainHealHp != Math.Min(12, Math.Max(1, (opponentHp - turn.Value.OpponentHp) / 2)) ||
            turn.Value.PlayerHp != beforeHp + resolved.DrainHealHp ||
            battle.PlayerPp[MoveId.MegaDrain] != beforePp - 1 || trainer.Phase == TrainerBattlePhase.Won ||
            campaign.Phase != TrainerCampaignPhase098.Active || beforeRandom == campaign.RandomState)
            throw new InvalidOperationException($"Mega Drain did not resolve through Ivan's battle. {events.Snapshot.LastResult}");

        await WaitForge(FightReady, "send out the next Magikarp", 1800);
        var beforeRejected = _trainerMenu!.Snapshot!;
        TrainerProofKey(Key.Z);
        TrainerProofKey(Key.Right);
        TrainerProofKey(Key.Z);
        var rejected = _trainerMenu.Snapshot;
        if (rejected is not { Phase: "Message" } || !rejected.Message.Contains("unavailable", StringComparison.Ordinal) ||
            rejected.ExecutionId != beforeRejected.ExecutionId || rejected.PlayerHp != beforeRejected.PlayerHp ||
            rejected.OpponentHp != beforeRejected.OpponentHp || rejected.RandomState != beforeRejected.RandomState ||
            !rejected.Moves.SequenceEqual(beforeRejected.Moves) || trainer.LastResolvedTurn != turn ||
            _battleVisual003.Busy || campaign.Wallet.Money != beforeMoney)
            throw new InvalidOperationException("A rejected move did not preserve the active turn and presentation owner.");
        await CaptureForgeViewport("drain-unsupported-move");
        TrainerProofKey(Key.Z);
        await WaitForge(FightReady, "acknowledge the rejected move and return to Fight");

        await WinForgeTrainerBattle(events, MoveId.MegaDrain, "You have won this match.", "drain-ivan");
        await AcknowledgeForgeDialogue("My Magikarp need more practice.", "drain-ivan-after");
        await WaitForForgeTrack("MUS_ROUTE104");
        if (_session.WorldSnapshot.Position != at || _session.Party.Active!.Pokemon.Experience <= beforeExp ||
            _session.GameState.Wallet.Money <= beforeMoney ||
            !_session.WorldSnapshot.Flags.Contains("FLAG_FORGE_TRAINER_legacy-route104:route104-ivan"))
            throw new InvalidOperationException("Ivan's completed battle did not retain its rewards and field position.");
        await ForgeDialogue("We have battled before. I will keep training.", "drain-ivan-revisit");
        await ForgeStep(Facing.Left);
        if (_session.WorldSnapshot.Position != (at with { X = 28 }))
            throw new InvalidOperationException("The player could not move after Ivan's battle.");
        await CaptureForgeViewport("drain-field-restored");
        GD.Print("FORGE_PLAYTEST PASS drain-trainer");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();

        bool FightReady()
        {
            if (_battleVisual003.WaitingForConfirmation) TrainerProofKey(Key.Z);
            return events.TrainerBattles?.Phase == TrainerCampaignPhase098.Active &&
                !_battleVisual003.Busy && _trainerMenu?.Snapshot?.Phase == "Actions";
        }
    }

    private async Task ProveWoodsWildDrain()
    {
        const string map = "MAP_PETALBURG_WOODS";
        var at = new MapPosition(map, 22, 34);
        if (_forgeLaunch?.Package.Project.Id != "legacy-route104" || _session.WorldSnapshot.Position != at ||
            _session.Party.Active?.Pokemon.Species != SpeciesId.Treecko)
            throw new InvalidOperationException("Start the real Woods package on the grass at (22,34).");
        await WaitForForgeTrack("MUS_PETALBURG_WOODS");
        _session.Party.UpdateSlot(_session.Party.ActiveSlot, member => member with
        {
            CurrentHp = (ushort)(member.MaxHp - 16),
            Moves = new[] { MoveId.Absorb, MoveId.MegaDrain, MoveId.GigaDrain }.Select(move =>
            {
                byte pp = MoveCatalog.Get(move).Pp;
                return new MoveState((int)move, pp, pp);
            }).ToArray()
        });
        for (int attempt = 0; attempt < 160 && _session.WildBattle is null; attempt++)
        {
            var direction = _session.WorldSnapshot.Position.X == at.X ? Facing.Right : Facing.Left;
            long previous = _session.Snapshot.StepId;
            Inject(direction.ToString());
            await WaitForge(() => _session.Snapshot.StepId > previous, "step through the original Woods grass");
            Inject(null);
            await WaitForge(() => _session.WildBattle is not null || _session.SaveBlockedReason is null,
                "settle the grass step or start its encounter");
        }
        var encounter = _session.WildBattle ?? throw new InvalidOperationException("The Woods land table did not start a wild battle.");
        var position = _session.WorldSnapshot.Position;
        uint exp = _session.Party.Active!.Pokemon.Experience;
        await WaitForge(() =>
        {
            if (_battleVisual003.WaitingForConfirmation) TrainerProofKey(Key.Z);
            return !_battleVisual003.Busy && _session.WildMenu?.Phase == "Actions";
        }, "enter the wild battle from grass", 1200);
        await PlayDeveloperBattleToField("woods-wild-drain", "Won", MoveId.MegaDrain);
        var drain = _session.LastWildResults.FirstOrDefault(result =>
            result is { Accepted: true, Turn.Player.Move: MoveId.MegaDrain })?.Turn?.Player;
        if (_session.WorldSnapshot.Position != position || drain?.DrainHealHp is not > 0 ||
            _session.Party.Active!.Pokemon.Experience <= exp)
            throw new InvalidOperationException($"Wild Mega Drain against {encounter.Battle.Opponent.Species} failed to heal, award EXP or return to the grass tile.");
        await ForgeStep(Facing.Left);
        if (_session.WorldSnapshot.Position.X != position.X - 1)
            throw new InvalidOperationException("The field did not accept movement after the wild battle.");
        await WaitForForgeTrack("MUS_PETALBURG_WOODS");
        GD.Print("FORGE_PLAYTEST PASS drain-wild");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();
    }
}

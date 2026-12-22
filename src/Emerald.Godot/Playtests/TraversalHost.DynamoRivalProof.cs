using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveDynamoRival(bool reload)
    {
        const string route = "MAP_ROUTE110";
        const string package = "legacy-route104";
        string stage = NativeWorldAdapter.VariableKey(package + ":route110-rival-state");
        var events = _session.Events!;
        if (!_session.WorldSnapshot.Flags.Contains("FLAG_DELIVERED_DEVON_GOODS"))
            throw new InvalidOperationException("Use the saved Museum handoff, before the rival.");
        if (reload)
        {
            if (_session.GameState.Inventory.Count(ItemId.DowsingMachine) != 1 || _session.WorldSnapshot.Position.Map != route ||
                _session.WorldSnapshot.Vars.GetValueOrDefault(stage) != 1)
                throw new InvalidOperationException("The rival reward did not persist.");
            await ForgeStep(Facing.Down);
            await ForgeStep(Facing.Up);
            if (events.IsActive) throw new InvalidOperationException("The rival started twice.");
            await CaptureForgeViewport("dynamo-rival-reloaded");
            return;
        }

        await PositionOfflineInteriorFixture(new(route, 34, 57));
        const MoveId testMove = MoveId.Thunderbolt;
        byte pp = MoveCatalog.Get(testMove).Pp;
        _session.Party.UpdateSlot(_session.Party.ActiveSlot, pokemon => pokemon with
        {
            CurrentHp = pokemon.MaxHp,
            Moves = [new MoveState((int)testMove, pp, pp)]
        });
        Inject(nameof(Facing.Up));
        await WaitForge(() => events.IsActive, "trigger the rival at the original approach");
        Inject(null);
        await ResolveDynamoRival();
        await ForgeStep(Facing.Down);
        await ForgeStep(Facing.Up);
        if (events.IsActive) throw new InvalidOperationException("The rival started twice.");
        await SaveForgeCampaignProof(overwrite: true);
    }

    private async Task ResolveDynamoRival()
    {
        const string package = "legacy-route104";
        string stage = NativeWorldAdapter.VariableKey(package + ":route110-rival-state");
        const MoveId testMove = MoveId.Thunderbolt;
        var events = _session.Events!;
        var trainers = events.TrainerBattles!;
        await AdvanceMuseumUntil(() => trainers.Phase == TrainerCampaignPhase.Active, "start the rival battle");
        string rival = _session.PlayerGender == 0 ? "may" : "brendan";
        string starter = new[] { "treecko", "torchic", "mudkip" }[_session.WorldSnapshot.Vars.GetValueOrDefault("VAR_STARTER_MON")];
        if (trainers.Request?.TrainerSymbol != NativeWorldAdapter.AuthoredTrainerKey(package, $"route110-{rival}-{starter}"))
            throw new InvalidOperationException("The trainer did not match the test save's avatar and starter.");
        if (trainers.ActiveSession!.TrainerParty.Count != 3)
            throw new InvalidOperationException("The rival did not bring three opponents.");
        await WinForgeTrainerBattle(events, testMove, defeatText: null, "dynamo-rival");
        await AdvanceMuseumUntil(() => !events.IsActive && _session.SaveBlockedReason is null && !events.RequiresNeutralInput,
            "receive the rival reward and restore field input");
        if (_session.GameState.Inventory.Count(ItemId.DowsingMachine) != 1 || _session.WorldSnapshot.Vars.GetValueOrDefault(stage) != 1)
            throw new InvalidOperationException("The rival did not deliver Itemfinder.");
    }
}

using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private async Task VerifyDeveloperCaptureAndDefeat()
    {
        var origin = _session.Snapshot;
        int owned = _session.Party.Count;
        ushort balls = _session.GameState.Inventory.Count(ItemId.MasterBall);
        await BeginDeveloperBattleFromPause("capture");
        if (_session.WildMenu!.Phase == "Moves") TrainerProofKey(Key.X);
        TrainerProofKey(Key.Right);
        TrainerProofKey(Key.Z);
        TrainerProofKey(Key.Right);
        var bag = _session.WildMenu.Snapshot.BattleBag!;
        int target = Array.FindIndex(bag.Items!.ToArray(), item => item.Id == ItemId.MasterBall);
        if (target < 0) throw new InvalidOperationException("The isolated capture scenario lacks a Master Ball.");
        for (int row = bag.BagSelection; row < target; row++) TrainerProofKey(Key.Down);
        TrainerProofKey(Key.Z);
        TrainerProofKey(Key.Z);
        bool sawCaptureResult = false;
        await WaitDeveloperFrame(() =>
        {
            if (_battleVisual003.Busy) return false;
            var view = _session.WildMenu?.Snapshot;
            if (view is null) return _session.SaveBlockedReason is null;
            if (view is { Phase: "Result", Outcome: "Captured" }) sawCaptureResult = true;
            if (view.Phase is "CaptureNameQuestion" or "CapturePlacement")
            {
                TrainerProofKey(Key.X);
                if (_session.WildMenu?.Snapshot is { Phase: "Result", Outcome: "Captured" }) sawCaptureResult = true;
            }
            else if (view.Phase is "CaptureDexNotice" or "CaptureDex") TrainerProofKey(Key.Z);
            return false;
        }, "capture through the ordinary Bag and callbacks", 1600);
        if (!sawCaptureResult || _session.Party.Count != owned + 1 ||
            _session.GameState.Inventory.Count(ItemId.MasterBall) != balls - 1 ||
            (_session.Snapshot.Map, _session.Snapshot.X, _session.Snapshot.Y) != (origin.Map, origin.X, origin.Y))
            throw new InvalidOperationException($"Capture did not settle its result, party, or location. " +
                $"Result={sawCaptureResult}, party={_session.Party.Count}/{owned + 1}, " +
                $"Master Balls={_session.GameState.Inventory.Count(ItemId.MasterBall)}/{balls - 1}.");
        await CaptureDeveloperViewport("battle-captured-and-returned");

        for (int slot = 0; slot < PartyState.MaxPartySize; slot++)
            if (_session.Party.Slots[slot] is not null)
                _session.Party.UpdateSlot(slot, member => member with
                {
                    CurrentHp = slot < 2 ? (ushort)1 : (ushort)0,
                    Moves = [new((int)MoveId.Growl, MoveCatalog.Get(MoveId.Growl).Pp, MoveCatalog.Get(MoveId.Growl).Pp)]
                });
        _session.Party.SelectActive(0);
        await BeginDeveloperBattleFromPause("forced-switch");
        await WaitDeveloperFrame(() =>
        {
            if (_battleVisual003.Busy) return false;
            if (_session.WildMenu?.Phase == "Forced") return true;
            if (_session.WildMenu?.Phase is "Actions" or "Moves") TrainerProofKey(Key.Z);
            return false;
        }, "first battler faints and requests a replacement", 1600);
        await CaptureDeveloperViewport("battle-forced-switch");
        TrainerProofKey(Key.Right);
        TrainerProofKey(Key.Z);
        TrainerProofKey(Key.Z);
        await WaitDeveloperFrame(() => !_battleVisual003.Busy && _session.Party.ActiveSlot == 1 &&
            _session.WildMenu?.Phase == "Actions", "send out the selected replacement", 1200);
        await WaitDeveloperFrame(() =>
        {
            if (_battleVisual003.Busy) return false;
            if (_session.WildMenu?.Phase is "Actions" or "Moves") TrainerProofKey(Key.Z);
            if (_session.Events?.CanConfirmDialogue == true) TrainerProofKey(Key.Z);
            return _session.Whiteout?.Phase == "Completed" && _session.SaveBlockedReason is null;
        }, "confirm defeat and complete the usual whiteout recovery", 1600);
        if (_session.Snapshot.Map != "MAP_PETALBURG_CITY_POKEMON_CENTER_1F" ||
            _session.Party.Slots.OfType<PartyPokemon>().Any(member => member.CurrentHp != member.MaxHp))
            throw new InvalidOperationException("Defeat did not recover at the configured Pokémon Center.");
        OpenDeveloperTool(DeveloperText.System);
        await CaptureDeveloperViewport("battle-defeat-field-restored");
        CloseDeveloperField();
    }

    private async Task VerifyOrdinaryFieldEncounters()
    {
        for (int index = 0; index < 2; index++)
        {
            for (int frame = 0; frame < 4200 && _session.WildMenu is null; frame++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var field = _session.Snapshot;
                if (field.RemainingTicks == 0 && field.Map == "MAP_ROUTE101")
                    Inject(field.X > 14 ? "Left" : "Right");
            }
            Inject(null);
            if (_session.WildMenu is null || _session.WildObservations.LastOrDefault()?.Map != "MAP_ROUTE101")
                throw new InvalidOperationException("Grass steps did not begin an ordinary game encounter.");
            var origin = _session.Snapshot;
            await WaitDeveloperFrame(() => !_battleVisual003.Busy && _session.WildMenu?.Phase == "Actions",
                "enter an encounter from grass", 1200);
            await PlayDeveloperBattleToField(index == 0 ? "ordinary-win" : "ordinary-escape", index == 0 ? "Won" : "Escaped",
                index == 0 ? MoveId.QuickAttack : null);
            var returned = _session.Snapshot;
            if ((returned.Map, returned.X, returned.Y) != (origin.Map, origin.X, origin.Y))
                throw new InvalidOperationException("Ordinary encounter returned to a different tile.");
        }
    }
}

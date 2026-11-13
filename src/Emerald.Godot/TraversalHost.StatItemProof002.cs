#if DEBUG
using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;

public partial class TraversalHost
{
    private static readonly ItemId[] StatProofItems002 = [ItemId.XAttack, ItemId.XDefense, ItemId.XSpeed];
    private bool _statItemReady002, _statItemFramePending002, _statItemAlternate002;
    private readonly List<EncounterActionResult> _statItemTurns002 = [];
    private readonly HashSet<(ItemId Item, int Tick)> _statItemFrames002 = [];
    private readonly List<object> _statItemImages002 = [];

    private void DriveStatItemProof002()
    {
        if (!_statItemReady002)
        {
            if (_session.SaveBlockedReason is not null) return;
            if (_session.Snapshot.Map != "MAP_ROUTE101" || _session.Party.Active?.Pokemon.Species != SpeciesId.Treecko)
                throw new InvalidOperationException("The stat item proof requires the private Route 101 Continue fixture.");
            foreach (ItemId item in StatProofItems002)
                if (_session.GameState.Inventory.Count(item) != 0 || !_session.GameState.Inventory.TryAdd(item, 1))
                    throw new InvalidOperationException("Unexpected controlled stat item inventory.");
            _session.Party.UpdateSlot(_session.Party.ActiveSlot, mon => mon with { CurrentHp = mon.MaxHp });
            _statItemReady002 = true;
        }

        bool press = _route102ProofFrames % 8 == 0;
        if (_session.WildMenu is not { } wild)
        {
            if (_session.Events?.IsActive == true || _session.WildRequiresNeutralInput ||
                _session.Events?.RequiresNeutralInput == true || _session.WarpSnapshot.InputLocked)
            {
                Inject(null);
                return;
            }
            int target = _statItemAlternate002 ? 15 : 14;
            if (_session.Snapshot is { RemainingTicks: 0, Y: 12 } position && position.X == target)
            {
                _statItemAlternate002 = !_statItemAlternate002;
                target = _statItemAlternate002 ? 15 : 14;
            }
            Inject(StoryReplay066.Toward(_session,target,12)?.ToString());
            return;
        }

        Inject(null);
        if (wild.Results.Count > _statItemTurns002.Count)
        {
            var result = wild.Results[_statItemTurns002.Count];
            var expected = StatProofItems002[_statItemTurns002.Count];
            if (!result.Accepted || result.Turn is not { PlayerItem002: { Active: true, StatChange: { Before: 6, After: 8 } } item } ||
                item.Item != expected || _session.GameState.Inventory.Count(expected) != 0)
                throw new InvalidOperationException("USE did not commit the expected active stat item.");
            _statItemTurns002.Add(result);
        }
        if (_battleVisual003.Busy)
        {
            var sample = _battleVisual003.Sample;
            if (sample.Event?.StatChange002 is not null && sample.Tick is 0 or 4 or 28 or 58 or 84 or 85)
            {
                var item = StatProofItems002[_statItemTurns002.Count - 1];
                if (_statItemFrames002.Add((item, sample.Tick)))
                {
                    CaptureStatItemFrame002(item, sample);
                    return;
                }
            }
            if (press && _battleVisual003.WaitingForConfirmation) TrainerProofKey(Key.Z);
            return;
        }

        var battle = wild.Snapshot;
        if (_statItemTurns002.Count == StatProofItems002.Length)
        {
            if (battle.Phase != "Actions" || _statItemImages002.Count != StatProofItems002.Length * 6)
                throw new InvalidOperationException("The stat playback did not return to the normal action menu.");
            Directory.CreateDirectory(_evidence!);
            using var result = File.Open(Path.Combine(_evidence!, "stat-items002-result.json"), FileMode.CreateNew);
            JsonSerializer.Serialize(result, new
            {
                Status = "PASS_DIRECTED_SOURCE_STAT_ITEMS", Cap = Engine.MaxFps, Turns = _statItemTurns002,
                Player = _session.Party.Active, Images = _statItemImages002, Random = _session.GameState.RandomState,
                Setup = "Private Continue fixture, restore active HP, add one of each X item; ordinary movement and Battle input"
            }, new JsonSerializerOptions { WriteIndented = true });
            GD.Print("STAT_ITEMS002 PASS");
            FinishPokedexProcess002();
            return;
        }
        if (!press) return;
        if (battle.Phase == "Actions")
        {
            TrainerProofKey(battle.ActionSelection == 1 ? Key.Z : Key.Right);
            return;
        }
        if (battle.Phase != "Bag" || battle.Bag005 is not { } bag)
            throw new InvalidOperationException("X item prompted for a target outside the singles Bag.");
        var next = StatProofItems002[_statItemTurns002.Count];
        int index = bag.Items.ToList().FindIndex(row => row.Id == next);
        if (index < 0) throw new InvalidOperationException("X item is absent from the source Items pocket.");
        if (bag.Page == "BattleBagAction")
        {
            if (!bag.Entries.SequenceEqual(new[] { "USE", "CANCEL" }) || bag.BagSelection != index)
                throw new InvalidOperationException("The source Battle Bag omitted the X-item USE action.");
            Capture("stat-use-" + next);
            TrainerProofKey(Key.Z);
        }
        else TrainerProofKey(bag.Selection == index ? Key.Z : bag.Selection < index ? Key.Down : Key.Up);
    }

    private async void CaptureStatItemFrame002(ItemId item, BattleVisualSample003 sample)
    {
        _statItemFramePending002 = true;
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Directory.CreateDirectory(_evidence!);
            string name = $"{item}-{sample.Tick:D3}.png";
            using var frame = _viewport.GetTexture().GetImage();
            if (frame.SavePng(Path.Combine(_evidence!, name)) != Error.Ok)
                throw new IOException("Unable to write stat item proof frame.");
            _statItemImages002.Add(new
            {
                Item = item, sample.Tick, Image = name, sample.Event!.Id,
                Geometry = JsonSerializer.SerializeToElement(_trainerOverlay!.Geometry),
                Random = _session.GameState.RandomState
            });
        }
        catch (Exception exception) { Fail(exception); }
        finally { _statItemFramePending002 = false; }
    }
}
#endif

using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveDynamoGymSwitches(bool reload)
    {
        var field = _session.Catalogue.Find("MAP_MAUVILLE_CITY_GYM")!;
        var first = field.CoordEvents.Single(trigger => trigger.Script.EndsWith(":gym-switch-1", StringComparison.Ordinal));
        var second = field.CoordEvents.Single(trigger => trigger.Script.EndsWith(":gym-switch-2", StringComparison.Ordinal));
        bool Set(string flag) => _session.WorldSnapshot.Flags.Contains(NativeWorldAdapter.FlagKey(flag));
        async Task StepTo(WorldCoordEvent trigger)
        {
            var current = field with
            {
                Cells = field.Cells.Select(cell => _session.EffectiveCell(cell.X, cell.Y) ?? cell).ToArray()
            };
            await WalkForgeRoute(current, trigger.X, trigger.Y);
        }

        if (!reload)
        {
            if (Set("gym-barriers-alternate")) throw new InvalidOperationException("Start from the default gate state.");
            await CaptureForgeViewport("gym-gates-default");
            await StepTo(first);
            if (!Set("gym-switch-1") || !Set("gym-barriers-alternate"))
                throw new InvalidOperationException("The first switch did not change the gate state.");
            await CaptureForgeViewport("gym-gates-alternate");
            await SaveForgeCampaignProof();
        }
        else
        {
            if (!Set("gym-switch-1") || !Set("gym-barriers-alternate"))
                throw new InvalidOperationException("The first switch did not persist.");
            await ForgeStep(Facing.Right);
            await ForgeStep(Facing.Left);
            if (!Set("gym-barriers-alternate")) throw new InvalidOperationException("Re-entering the same switch toggled it again.");
            await StepTo(second);
            if (Set("gym-switch-1") || !Set("gym-switch-2") || Set("gym-barriers-alternate"))
                throw new InvalidOperationException("A distinct switch did not restore the default gate state.");
            await CaptureForgeViewport("gym-gates-restored");
        }
        GD.Print($"FORGE_PLAYTEST PASS dynamo-gym-switches{(reload ? "-reload" : "")}");
        GetTree().Quit();
    }
}

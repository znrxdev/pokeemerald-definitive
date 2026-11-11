using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private readonly HashSet<string> _ambientFacingInView002 = new(StringComparer.Ordinal);

    private void AdvanceAmbientFacing002()
    {
        if (!IsCampaign || Events is { IsActive: true } or { RequiresNeutralInput: true } ||
            Events?.Menus001?.IsOpen == true || _lifecycle?.Snapshot.InputLocked == true || _warpNeutral)
            return;
        // Existing World has a logical focus rather than the original pixel
        // camera's delayed tile crossing. Do not claim native global RNG timing
        // at culling boundaries. Iterate map declarations, not lexical local IDs.
        var map = Catalogue.Find(_world.CurrentMap)!;
        foreach (var definition in map.Objects)
        {
            if (_objects.Find(definition.LocalId) is not { } actor || !SourceNpcFacing002.IsPair(actor.MovementType))
                continue;
            bool visible = SourceNpcFacing002.InView(actor.X, actor.Y, _world.Position.X, _world.Position.Y) ||
                SourceNpcFacing002.InView(actor.Definition.X, actor.Definition.Y, _world.Position.X, _world.Position.Y);
            if (!visible)
            {
                if (_ambientFacingInView002.Remove(definition.LocalId)) actor.ResetFacingForRespawn002();
                continue;
            }
            _ambientFacingInView002.Add(definition.LocalId);
            if (actor.TickFacing002(ref GameState.Random, _world.Position, IsRunningStep002, definition.NormalTrainerSightRange))
                _signals.Add(new(_tick, _step, "AmbientFacingChanged", map.Id, actor.X, actor.Y,
                    $"{definition.LocalId}:{actor.Facing}:{actor.MovementType}"));
        }
    }
}

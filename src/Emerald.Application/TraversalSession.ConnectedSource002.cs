using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    void IEventWarpService.CommitConnectedSourceStep002(string execution, MapPosition destinationInSourceFrame)
    {
        if (Events is not { IsActive: true } events || events.Snapshot.ExecutionId != execution || _warpTicks != 0)
            throw new InvalidOperationException("A live source event must own a connected held step.");
        var destination = WorldConnectionCoordinates002.Resolve(Catalogue, destinationInSourceFrame.Map,
            destinationInSourceFrame.X, destinationInSourceFrame.Y)
            ?? throw new NotSupportedException("Source step has no imported connected destination.");
        var target = Catalogue.Find(destination.Map)!;
        bool entering = destination.Map != _world.CurrentMap;
        if (entering)
        {
            // Validate every fallible entry dependency before World or actor ownership changes.
            if (_warpResources is null || !_warpResources(target).Ready)
                throw new NotSupportedException("Connected source map resources unavailable.");
            _lifecycle?.ValidateEntry(target.Id);
            _objects.ValidateConnectedEntry002(target.Id, ObjectDefinitions002(target), events.ReferencedMovementActors002);
        }
        _world.CommitConnectedSourceStep002(destinationInSourceFrame);
        if (!entering)
            return;
        EnterMap(preserveSourceMovement002: true);
        WarpSignal("SourceConnectedMapCommitted", $"{execution}; frame={destinationInSourceFrame.Map}; {target.Id}({destination.X},{destination.Y}); movement tokens retained");
    }
}

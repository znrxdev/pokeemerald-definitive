using Emerald.Content;

namespace Emerald.Forge.Core;

public static partial class ForgeWorkspace
{
    public static NativeProject PutActor(NativeProject project, string mapId, NativeActor actor, string? previousId = null)
    {
        var map = Map(project, mapId);
        var previous = previousId ?? actor.Id;
        if (previousId is not null && !map.Actors.Any(item => item.Id == previous))
            throw new KeyNotFoundException($"Unknown actor '{previous}'.");
        if (map.Actors.Any(item => item.Id != previous && item.Id.Equals(actor.Id, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"Actor ID '{actor.Id}' is already in use.");
        var events = previous == actor.Id ? map.Events : map.Events.Select(item =>
            item with { Actions = RenameActorReferences(item.Actions, previous, actor.Id) }).ToArray();
        return ReplaceMap(project, map with { Actors = PutById(map.Actors, item => item.Id, previous, actor), Events = events });
    }

    public static NativeProject RemoveActor(NativeProject project, string mapId, string id)
    {
        var map = Map(project, mapId);
        if (!map.Actors.Any(item => item.Id == id)) throw new KeyNotFoundException($"Unknown actor '{id}'.");
        return ReplaceMap(project, map with { Actors = map.Actors.Where(item => item.Id != id).ToArray() });
    }

    public static NativeProject PutEvent(NativeProject project, string mapId, NativeEvent entry)
    {
        var map = Map(project, mapId);
        return ReplaceMap(project, map with { Events = PutById(map.Events, item => item.Id, entry.Id, entry) });
    }

    public static NativeProject RemoveEvent(NativeProject project, string mapId, string id)
    {
        var map = Map(project, mapId);
        if (!map.Events.Any(item => item.Id == id)) throw new KeyNotFoundException($"Unknown event '{id}'.");
        if (map.Actors.Any(item => item.Event == id) || map.StepTriggers?.Any(item => item.Event == id) == true)
            throw new InvalidOperationException($"Reassign the actors and step triggers that use event '{id}' before removing it.");
        return ReplaceMap(project, map with { Events = map.Events.Where(item => item.Id != id).ToArray() });
    }

    private static T[] PutById<T>(T[] items, Func<T, string> id, string previous, T replacement) =>
        items.Any(item => id(item) == previous) ? items.Select(item => id(item) == previous ? replacement : item).ToArray() :
        [.. items, replacement];

    private static NativeAction[] RenameActorReferences(NativeAction[] actions, string previous, string replacement) =>
        actions.Select(action => action switch
        {
            FaceActorAction face when face.Actor == previous => face with { Actor = replacement },
            IfFlagAction condition => condition with
            {
                Then = RenameActorReferences(condition.Then, previous, replacement),
                Otherwise = condition.Otherwise is { } other ? RenameActorReferences(other, previous, replacement) : null
            },
            IfVariableAction condition => condition with
            {
                Then = RenameActorReferences(condition.Then, previous, replacement),
                Otherwise = condition.Otherwise is { } other ? RenameActorReferences(other, previous, replacement) : null
            },
            GiveItemAction { IfFull: { } other } gift => gift with { IfFull = RenameActorReferences(other, previous, replacement) },
            _ => action
        }).ToArray();
}

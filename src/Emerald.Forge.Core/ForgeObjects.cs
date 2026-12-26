using Emerald.Content;

namespace Emerald.Forge.Core;

public static partial class ForgeWorkspace
{
    public static IReadOnlyList<string> BadgeNames { get; } = Array.AsReadOnly(new[]
    {
        "Stone Badge", "Knuckle Badge", "Dynamo Badge", "Heat Badge",
        "Balance Badge", "Feather Badge", "Mind Badge", "Rain Badge"
    });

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
        var entry = map.OnTransition;
        if (previous != actor.Id && entry is not null)
            entry = entry with
            {
                Placements = entry.Placements.Select(p => p.Actor == previous ? p with { Actor = actor.Id } : p).ToArray(),
                AvatarGraphics = entry.AvatarGraphics is { } graphics && graphics.Actor == previous
                    ? graphics with { Actor = actor.Id } : entry.AvatarGraphics
            };
        return ReplaceMap(project, map with
        {
            Actors = PutById(map.Actors, item => item.Id, previous, actor), Events = events, OnTransition = entry
        });
    }

    public static NativeProject RemoveActor(NativeProject project, string mapId, string id)
    {
        var map = Map(project, mapId);
        if (!map.Actors.Any(item => item.Id == id)) throw new KeyNotFoundException($"Unknown actor '{id}'.");
        return ReplaceMap(project, map with { Actors = map.Actors.Where(item => item.Id != id).ToArray() });
    }

    public static NativeProject PutTrainer(NativeProject project, NativeTrainerDefinition trainer) =>
        project with { Trainers = PutById(project.Trainers ?? [], item => item.Id, trainer.Id, trainer) };

    public static NativeProject SetMapEntry(NativeProject project, string mapId, NativeMapEntry? entry)
    {
        var map = Map(project, mapId);
        return ReplaceMap(project, map with { OnTransition = entry });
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
        if (map.Events.Any(entry => entry.Id == id && entry.Story?.Step is not null))
            throw new InvalidOperationException($"Campaign tiles still trigger event '{id}'.");
        if (map.Actors.Any(item => item.Event == id) || map.StepTriggers?.Any(item => item.Event == id) == true ||
            map.InteractPoints?.Any(item => item.Event == id) == true)
            throw new InvalidOperationException($"Reassign the actors and triggers that use event '{id}' before removing it.");
        return ReplaceMap(project, map with { Events = map.Events.Where(item => item.Id != id).ToArray() });
    }

    private static T[] PutById<T>(T[] items, Func<T, string> id, string previous, T replacement) =>
        items.Any(item => id(item) == previous) ? items.Select(item => id(item) == previous ? replacement : item).ToArray() :
        [.. items, replacement];

    private static NativeAction[] RenameActorReferences(NativeAction[] actions, string previous, string replacement)
    {
        NativeAction[]? RenameBranch(NativeAction[]? branch) =>
            branch is null ? null : RenameActorReferences(branch, previous, replacement);

        return actions.Select(action => action switch
        {
            JumpLedgeAction jump when jump.Actor == previous => jump with { Actor = replacement },
            FaceActorAction face when face.Actor == previous => face with { Actor = replacement },
            FacePlayerAction face when face.Actor == previous => face with { Actor = replacement },
            RestoreFacingAction face when face.Actor == previous => face with { Actor = replacement },
            HealPartyAction heal when heal.Nurse == previous => heal with { Nurse = replacement },
            EmoteAction emote when emote.Actor == previous => emote with { Actor = replacement },
            CameraFocusAction focus when focus.Actor == previous => focus with { Actor = replacement },
            SetActorPositionAction place when place.Actor == previous => place with { Actor = replacement },
            MoveActorAction walk when walk.Actor == previous => walk with { Actor = replacement },
            ParallelMovementAction group => group with
            {
                Movements = group.Movements.Select(m => m.Actor == previous ? m with { Actor = replacement } : m).ToArray()
            },
            SetActorVisibleAction show when show.Actor == previous => show with { Actor = replacement },
            ChoiceAction choice => choice with
            {
                Options = choice.Options.Select(option => option with
                {
                    Actions = RenameActorReferences(option.Actions, previous, replacement)
                }).ToArray()
            },
            ChoosePokemonAction choice => choice with
            {
                Options = choice.Options.Select(option => option with
                {
                    Actions = RenameActorReferences(option.Actions, previous, replacement)
                }).ToArray(),
                IfCancelled = RenameBranch(choice.IfCancelled)
            },
            WildBattleAction battle => battle with
            {
                OnWin = RenameBranch(battle.OnWin),
                OnLoss = RenameBranch(battle.OnLoss),
                OnOpponentFlee = RenameBranch(battle.OnOpponentFlee),
                OnEscape = RenameBranch(battle.OnEscape),
                OnCapture = RenameBranch(battle.OnCapture)
            },
            PayMoneyAction { IfInsufficient: { } funds } payment => payment with
                { IfInsufficient = RenameActorReferences(funds, previous, replacement) },
            RemoveItemAction { IfInsufficient: { } other } removal => removal with
            {
                IfInsufficient = RenameActorReferences(other, previous, replacement)
            },
            IfAction condition => condition with
            {
                Then = RenameActorReferences(condition.Then, previous, replacement),
                Otherwise = condition.Otherwise is { } other ? RenameActorReferences(other, previous, replacement) : null
            },
            IfTrainerDefeatedAction condition => condition with
            {
                Then = RenameActorReferences(condition.Then, previous, replacement),
                Otherwise = condition.Otherwise is { } other ? RenameActorReferences(other, previous, replacement) : null
            },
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
            ExchangeItemAction { IfUnavailable: { } other } exchange => exchange with { IfUnavailable = RenameActorReferences(other, previous, replacement) },
            GivePokemonAction { IfUnavailable: { } other } gift => gift with { IfUnavailable = RenameActorReferences(other, previous, replacement) },
            TradePokemonAction trade => trade with
            {
                IfCancelled = RenameBranch(trade.IfCancelled),
                IfUnavailable = RenameBranch(trade.IfUnavailable)
            },
            NicknamePokemonAction { IfUnavailable: { } other } nickname => nickname with { IfUnavailable = RenameActorReferences(other, previous, replacement) },
            _ => action
        }).ToArray();
    }
}

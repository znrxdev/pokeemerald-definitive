using System.Globalization;
using Emerald.Content;

namespace Emerald.Forge.Core;

public enum EventBranchKind
{
    Then, Otherwise, BagFull, Insufficient, Option, Arrival, Unavailable, Cancelled, Win, Loss, Escape, Capture, OpponentFlee
}
public readonly record struct EventBranch(int Action, EventBranchKind Kind, string? OptionId = null);

public static partial class ForgeWorkspace
{
    /// <summary>Cambia un diálogo usando la misma ruta relativa que devuelve el validador, por ejemplo 0/otherwise/2.</summary>
    public static NativeProject SetDialogue(NativeProject project, string mapId, string eventId, string path, string text)
    {
        var map = Map(project, mapId);
        string location = $"maps/{mapId}/events/{eventId}/{path}";
        NativeContentException InvalidPath() => new([new ContentDiagnostic("dialogue-path", location,
            $"Project '{project.Id}' requires a dialogue action here. Use a zero-based path such as 2, 0/then/1, or 0/option:yes/1.")]);

        var entry = map.Events.SingleOrDefault(item => item.Id == eventId) ?? throw InvalidPath();
        string[] parts = path.Split('/');
        var branches = new List<EventBranch>();
        var actions = entry.Actions;
        for (int part = 0; part < parts.Length; part += 2)
        {
            if (!int.TryParse(parts[part], NumberStyles.None, CultureInfo.InvariantCulture, out int index) ||
                index >= actions.Length)
                throw InvalidPath();
            if (part == parts.Length - 1)
            {
                if (actions[index] is not SayAction say)
                    throw InvalidPath();

                var edited = ReplaceDialogue(actions, index, text, entry.CampaignDialogue ?? say.TextId);
                return PutEvent(project, mapId, entry with
                {
                    Actions = ReplaceEventActions(entry.Actions, branches, edited)
                });
            }

            const string optionPrefix = "option:";
            string segment = parts[part + 1];
            string? optionId = segment.StartsWith(optionPrefix, StringComparison.Ordinal)
                ? segment[optionPrefix.Length..]
                : null;
            var kind = segment switch
            {
                "then" => EventBranchKind.Then,
                "otherwise" => EventBranchKind.Otherwise,
                "arrival" => EventBranchKind.Arrival,
                "ifFull" => EventBranchKind.BagFull,
                "ifInsufficient" => EventBranchKind.Insufficient,
                "ifUnavailable" => EventBranchKind.Unavailable,
                "ifCancelled" => EventBranchKind.Cancelled,
                "onWin" => EventBranchKind.Win,
                "onLoss" => EventBranchKind.Loss,
                "onOpponentFlee" => EventBranchKind.OpponentFlee,
                "onEscape" => EventBranchKind.Escape,
                "onCapture" => EventBranchKind.Capture,
                _ when NativeContentValidation.IsId(optionId) => EventBranchKind.Option,
                _ => throw InvalidPath()
            };
            actions = EventBranchActions(actions[index], kind, optionId) ?? throw InvalidPath();
            branches.Add(new(index, kind, optionId));
        }
        throw InvalidPath();
    }

    public static NativeAction[] ReplaceDialogue(NativeAction[] actions, int index, string text, string? campaignDialogue)
    {
        if ((uint)index >= actions.Length || actions[index] is not SayAction dialogue)
            throw new ArgumentException("Choose a dialogue action.");
        var edited = (NativeAction[])actions.Clone();
        string pages = DialoguePages(text);
        // Los enlaces de campaña conservan los escapes originales. El control de desplazamiento \l queda explícito.
        if (campaignDialogue is not null)
            pages = pages.Replace("\n", @"\n", StringComparison.Ordinal).Replace("\f", @"\p", StringComparison.Ordinal);
        edited[index] = dialogue with { Text = pages };
        return edited;
    }

    public static string DialoguePages(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n\n", "\f", StringComparison.Ordinal);

    public static NativeAction[]? EventBranchActions(NativeAction action, EventBranchKind branch, string? optionId = null) =>
        (action, branch) switch
    {
        (WarpAction transfer, EventBranchKind.Arrival) => transfer.Arrival,
        (ChoiceAction choice, EventBranchKind.Option) when optionId is not null =>
            choice.Options.SingleOrDefault(option => option.Id == optionId)?.Actions,
        (ChoosePokemonAction choice, EventBranchKind.Option) when optionId is not null =>
            choice.Options.SingleOrDefault(option => option.Id == optionId)?.Actions,
        (ChoosePokemonAction choice, EventBranchKind.Cancelled) => choice.IfCancelled ?? [],
        (WildBattleAction battle, EventBranchKind.Win) => battle.OnWin ?? [],
        (WildBattleAction battle, EventBranchKind.Loss) => battle.OnLoss ?? [],
        (WildBattleAction battle, EventBranchKind.OpponentFlee) => battle.OnOpponentFlee ?? [],
        (WildBattleAction battle, EventBranchKind.Escape) => battle.OnEscape ?? [],
        (WildBattleAction battle, EventBranchKind.Capture) => battle.OnCapture ?? [],
        (IfAction condition, EventBranchKind.Then) => condition.Then,
        (IfAction condition, EventBranchKind.Otherwise) => condition.Otherwise ?? [],
        (PayMoneyAction payment, EventBranchKind.Insufficient) => payment.IfInsufficient ?? [],
        (RemoveItemAction removal, EventBranchKind.Insufficient) => removal.IfInsufficient ?? [],
        (ExchangeItemAction exchange, EventBranchKind.Unavailable) => exchange.IfUnavailable ?? [],
        (GivePokemonAction gift, EventBranchKind.Unavailable) => gift.IfUnavailable ?? [],
        (TradePokemonAction trade, EventBranchKind.Unavailable) => trade.IfUnavailable ?? [],
        (TradePokemonAction trade, EventBranchKind.Cancelled) => trade.IfCancelled ?? [],
        (NicknamePokemonAction nickname, EventBranchKind.Unavailable) => nickname.IfUnavailable ?? [],
        (IfFlagAction flag, EventBranchKind.Then) => flag.Then,
        (IfFlagAction flag, EventBranchKind.Otherwise) => flag.Otherwise ?? [],
        (IfVariableAction variable, EventBranchKind.Then) => variable.Then,
        (IfVariableAction variable, EventBranchKind.Otherwise) => variable.Otherwise ?? [],
        (IfTrainerDefeatedAction defeated, EventBranchKind.Then) => defeated.Then,
        (IfTrainerDefeatedAction defeated, EventBranchKind.Otherwise) => defeated.Otherwise ?? [],
        (GiveItemAction item, EventBranchKind.BagFull) => item.IfFull ?? [],
        _ => null
    };

    public static NativeAction[] ReplaceEventActions(NativeAction[] original, IReadOnlyList<EventBranch> path,
        NativeAction[] replacement)
    {
        // Copiar solo los antecesores del cambio conserva las otras ramas y la versión de Deshacer.
        return Replace(original, 0);

        NativeAction[] Replace(NativeAction[] parent, int depth)
        {
            if (depth == path.Count)
                return replacement;
            EventBranch step = path[depth];
            var action = parent[step.Action];
            var branch = EventBranchActions(action, step.Kind, step.OptionId) ??
                throw new InvalidOperationException("Invalid event branch.");
            var children = Replace(branch, depth + 1);
            var changed = (NativeAction[])parent.Clone();
            changed[step.Action] = (action, step.Kind) switch
            {
                (WarpAction transfer, EventBranchKind.Arrival) => transfer with { Arrival = children },
                (ChoiceAction choice, EventBranchKind.Option) => choice with
                {
                    Options = choice.Options.Select(option =>
                        option.Id == step.OptionId ? option with { Actions = children } : option).ToArray()
                },
                (ChoosePokemonAction choice, EventBranchKind.Option) => choice with
                {
                    Options = choice.Options.Select(option =>
                        option.Id == step.OptionId ? option with { Actions = children } : option).ToArray()
                },
                (ChoosePokemonAction choice, EventBranchKind.Cancelled) => choice with { IfCancelled = children },
                (WildBattleAction battle, EventBranchKind.Win) => battle with { OnWin = children },
                (WildBattleAction battle, EventBranchKind.Loss) => battle with { OnLoss = children },
                (WildBattleAction battle, EventBranchKind.OpponentFlee) => battle with { OnOpponentFlee = children },
                (WildBattleAction battle, EventBranchKind.Escape) => battle with { OnEscape = children },
                (WildBattleAction battle, EventBranchKind.Capture) => battle with { OnCapture = children },
                (IfAction condition, EventBranchKind.Then) => condition with { Then = children },
                (IfAction condition, EventBranchKind.Otherwise) => condition with { Otherwise = children },
                (PayMoneyAction payment, EventBranchKind.Insufficient) => payment with { IfInsufficient = children },
                (RemoveItemAction removal, EventBranchKind.Insufficient) => removal with { IfInsufficient = children },
                (ExchangeItemAction exchange, EventBranchKind.Unavailable) => exchange with { IfUnavailable = children },
                (GivePokemonAction gift, EventBranchKind.Unavailable) => gift with { IfUnavailable = children },
                (TradePokemonAction trade, EventBranchKind.Unavailable) => trade with { IfUnavailable = children },
                (TradePokemonAction trade, EventBranchKind.Cancelled) => trade with { IfCancelled = children },
                (NicknamePokemonAction nickname, EventBranchKind.Unavailable) => nickname with { IfUnavailable = children },
                (IfFlagAction flag, EventBranchKind.Then) => flag with { Then = children },
                (IfFlagAction flag, EventBranchKind.Otherwise) => flag with { Otherwise = children },
                (IfVariableAction variable, EventBranchKind.Then) => variable with { Then = children },
                (IfVariableAction variable, EventBranchKind.Otherwise) => variable with { Otherwise = children },
                (IfTrainerDefeatedAction defeated, EventBranchKind.Then) => defeated with { Then = children },
                (IfTrainerDefeatedAction defeated, EventBranchKind.Otherwise) => defeated with { Otherwise = children },
                (GiveItemAction item, EventBranchKind.BagFull) => item with { IfFull = children },
                _ => throw new InvalidOperationException("Invalid event branch.")
            };
            return changed;
        }
    }
}

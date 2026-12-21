using System.Text.Json.Serialization;
using Emerald.Core;

namespace Emerald.Content;

public enum NativeComparison { Equal, NotEqual, LessThan, LessThanOrEqual, GreaterThan, GreaterThanOrEqual }

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ItemCountCondition), "itemCount")]
[JsonDerivedType(typeof(PartyCountCondition), "partyCount")]
[JsonDerivedType(typeof(FieldMoveCondition), "fieldMove")]
[JsonDerivedType(typeof(HasSpeciesCondition), "hasSpecies")]
[JsonDerivedType(typeof(HasReceivedPokemonCondition), "hasReceivedPokemon")]
[JsonDerivedType(typeof(BadgeCountCondition), "badgeCount")]
[JsonDerivedType(typeof(HasBadgeCondition), "hasBadge")]
[JsonDerivedType(typeof(FlagCondition), "flag")]
[JsonDerivedType(typeof(VariableCondition), "variable")]
[JsonDerivedType(typeof(TrainerDefeatedCondition), "trainerDefeated")]
[JsonDerivedType(typeof(AllCondition), "all")]
[JsonDerivedType(typeof(AnyCondition), "any")]
[JsonDerivedType(typeof(NotCondition), "not")]
public abstract record NativeCondition;
public sealed record ItemCountCondition(ushort Item, [property: JsonRequired] NativeComparison Operator, [property: JsonRequired] ushort Value) : NativeCondition;
public sealed record BadgeCountCondition([property: JsonRequired] NativeComparison Operator, [property: JsonRequired] ushort Value) : NativeCondition;
public enum FieldMove { Cut = 15, RockSmash = 249 }
public sealed record FieldMoveCondition(FieldMove Move) : NativeCondition;
public sealed record HasBadgeCondition(ushort Badge) : NativeCondition;
public sealed record FlagCondition(string Flag) : NativeCondition;
public sealed record VariableCondition(string Variable, [property: JsonRequired] NativeComparison Operator, [property: JsonRequired] ushort Value) : NativeCondition;
public sealed record TrainerDefeatedCondition(string Trainer) : NativeCondition;
public sealed record AllCondition(NativeCondition[] Conditions) : NativeCondition;
public sealed record AnyCondition(NativeCondition[] Conditions) : NativeCondition;
public sealed record NotCondition(NativeCondition Condition) : NativeCondition;
public sealed record IfAction(NativeCondition Condition, NativeAction[] Then, NativeAction[]? Otherwise = null) : NativeAction;
public sealed record PayMoneyAction(uint Amount, NativeAction[]? IfInsufficient = null) : NativeAction;
public sealed record RemoveItemAction(ushort Item, ushort Quantity, NativeAction[]? IfInsufficient = null) : NativeAction;
public sealed record ExchangeItemAction(ushort OutgoingItem, ushort OutgoingQuantity, ushort IncomingItem,
    ushort IncomingQuantity, NativeAction[]? IfUnavailable = null) : NativeAction;

public static partial class NativeContentValidation
{
    public const int MaxConditionDepth = 8;
    public const int MaxConditionNodes = 64;

    private static void ValidateCondition(NativeCondition? root, string path,
        IReadOnlyDictionary<string, NativeTrainerDefinition> trainers, Action<string, string, string> error)
    {
        int remaining = MaxConditionNodes;
        Visit(root, path, 1);

        void Visit(NativeCondition? condition, string at, int depth)
        {
            if (--remaining < 0 || depth > MaxConditionDepth)
            {
                error("condition-budget", at, $"Use at most {MaxConditionNodes} nodes and {MaxConditionDepth} levels per condition.");
                return;
            }
            switch (condition)
            {
                case AllCondition all: Group(all.Conditions, at, depth); break;
                case AnyCondition any: Group(any.Conditions, at, depth); break;
                case NotCondition not: Visit(not.Condition, at + "/condition", depth + 1); break;
                case ItemCountCondition item when item.Item != 0 && ItemCatalog.IsDefined((ItemId)item.Item) && Enum.IsDefined(item.Operator):
                case PartyCountCondition partyCount when partyCount.Value is >= 0 and <= PartyState.MaxPartySize && Enum.IsDefined(partyCount.Operator):
                case FieldMoveCondition move when Enum.IsDefined(move.Move):
                case HasSpeciesCondition species when SpeciesCatalog.TryGetMetadata(species.Species, out _):
                case HasReceivedPokemonCondition gift when IsPokemonReceipt(gift.Receipt):
                case HasBadgeCondition { Badge: >= 1 and <= 8 }:
                case BadgeCountCondition count when count.Value <= 8 && Enum.IsDefined(count.Operator):
                case FlagCondition flag when IsId(flag.Flag):
                case VariableCondition variable when IsId(variable.Variable) && Enum.IsDefined(variable.Operator):
                case TrainerDefeatedCondition trainer when trainer.Trainer != null && trainers.ContainsKey(trainer.Trainer):
                    break;
                default:
                    error("condition", at, "Choose a valid condition value: item, flag, variable, trainer, badge, party count (0–6), species or gift receipt.");
                    break;
            }
        }

        void Group(NativeCondition[]? children, string at, int depth)
        {
            if (children is null || children.Length == 0 || children.Length > remaining)
            {
                error("condition-group", at, "Add at least one condition and stay within the condition budget.");
                return;
            }
            for (int i = 0; i < children.Length && remaining >= 0; i++)
                Visit(children[i], $"{at}/conditions/{i}", depth + 1);
        }
    }
}

using Emerald.Content;

namespace Emerald.World;

// El adaptador ya ha resuelto los identificadores de progreso al montar el mapa.
// Solo se consulta el estado actual cuando el intérprete alcanza la condición.
internal static class NativeConditionEvaluator
{
    private static readonly string[] Badges = Enumerable.Range(1, 8)
        .Select(number => FormattableString.Invariant($"FLAG_BADGE{number:D2}_GET")).ToArray();

    internal static bool Matches(NativeCondition condition, WorldState world, IAuthoredPartyEvents? party)
    {
        switch (condition)
        {
            case AllCondition all:
                foreach (var child in all.Conditions)
                    if (!Matches(child, world, party)) return false;
                return true;
            case AnyCondition any:
                foreach (var child in any.Conditions)
                    if (Matches(child, world, party)) return true;
                return false;
            case NotCondition not:
                return !Matches(not.Condition, world, party);
            case ItemCountCondition item:
                var count = party?.CountItem(item.Item) ?? throw new InvalidOperationException("Missing campaign inventory.");
                return Compare(count, item.Operator, item.Value);
            case PartyCountCondition partyCount:
                int members = Party().Count;
                return Compare(members, partyCount.Operator, partyCount.Value);
            case FieldMoveCondition move:
                return Party().FieldMoveUser(move.Move) is not null;
            case HasSpeciesCondition species:
                return Party().HasSpecies(species.Species);
            case HasReceivedPokemonCondition gift:
                return Party().ReceivedPokemon(gift.Receipt).HasValue;
            case HasBadgeCondition badge:
                return world.HasFlag(Badges[badge.Badge - 1]);
            case BadgeCountCondition total:
                int obtained = 0;
                foreach (string flag in Badges)
                    if (world.HasFlag(flag)) obtained++;
                return Compare(obtained, total.Operator, total.Value);
            case FlagCondition flag:
                return world.HasFlag(flag.Flag);
            case VariableCondition variable:
                return Compare(world.GetVar(variable.Variable), variable.Operator, variable.Value);
            default:
                throw new InvalidDataException("Unknown native condition.");
        }

        IAuthoredPartyEvents Party() => party ?? throw new InvalidOperationException("Missing campaign party.");
    }

    private static bool Compare(int actual, NativeComparison comparison, int expected) => comparison switch
    {
        NativeComparison.Equal => actual == expected,
        NativeComparison.NotEqual => actual != expected,
        NativeComparison.LessThan => actual < expected,
        NativeComparison.LessThanOrEqual => actual <= expected,
        NativeComparison.GreaterThan => actual > expected,
        NativeComparison.GreaterThanOrEqual => actual >= expected,
        _ => throw new InvalidDataException($"Unknown comparison {comparison}.")
    };
}

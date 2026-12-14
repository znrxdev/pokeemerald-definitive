using System.Text.Json.Serialization;
using Emerald.Battle;
using Emerald.Core;

namespace Emerald.Content;

public sealed record PartyCountCondition([property: JsonRequired] NativeComparison Operator,
    [property: JsonRequired] int Value) : NativeCondition;
public sealed record HasSpeciesCondition(ushort Species) : NativeCondition;
public sealed record HasReceivedPokemonCondition(string Receipt) : NativeCondition;
public sealed record GivePokemonAction(ushort Species, byte Level, string Receipt,
    NativeAction[]? IfUnavailable = null) : NativeAction;
public sealed record NicknamePokemonAction(string Receipt, NativeAction[]? IfUnavailable = null) : NativeAction;

public static partial class NativeContentValidation
{
    private static bool CanCreatePokemon(ushort species, byte level)
    {
        if (level is < 1 or > 100 || !SpeciesCatalog.TryGetMetadata(species, out _))
            return false;
        if (SpeciesCatalog.Get((SpeciesId)species).PerfectIVCount != 0)
            return false;

        try
        {
            _ = SourceProgressionRules067.InitialMoves((SpeciesId)species, level);
            return true;
        }
        catch (KeyNotFoundException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }
}

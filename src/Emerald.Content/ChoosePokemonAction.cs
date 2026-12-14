using System.Text.Json.Serialization;

namespace Emerald.Content;

/// <summary>El jugador elige una opción. Su rama decide las acciones posteriores.</summary>
public sealed record ChoosePokemonAction(PokemonSelectionOption[] Options, NativeAction[]? IfCancelled = null, int InitialSelection = 0) : NativeAction
{
    public const int MinOptions = 1;
    public const int MaxOptions = 3;
}

public sealed record PokemonSelectionOption(string Id, ushort Species, [property: JsonRequired] byte Level,
    NativeAction[] Actions);

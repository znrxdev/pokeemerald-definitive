namespace Emerald.Application;

public sealed partial class ApplicationGameState
{
    // Null is unknown legacy preference history, not a claim about the old save.
    public PokedexSettings? PokedexPreferences { get; private set; }
    internal void RememberPokedexPreferences(PokedexSettings preferences)
    {
        ValidatePokedexPreferences(preferences);
        PokedexPreferences=preferences;
    }
    internal static void ValidatePokedexPreferences(PokedexSettings preferences)
    {
        if(preferences is null || !Enum.IsDefined(preferences.Mode) || !Enum.IsDefined(preferences.Order))
            throw new InvalidDataException("Invalid Pokédex preferences.");
        // Campaign currently has no persisted nationalMagic/unlock producer.
        if(preferences.Mode!=PokedexMode.Regional)
            throw new InvalidDataException("National Pokédex preferences require a represented source unlock.");
    }
}

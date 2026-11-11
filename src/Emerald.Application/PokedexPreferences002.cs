namespace Emerald.Application;

public sealed partial class ApplicationGameState
{
    // Null is unknown legacy preference history, not a claim about the old save.
    public PokedexSettings002? PokedexPreferences002 { get; private set; }
    internal void RememberPokedexPreferences002(PokedexSettings002 preferences)
    {
        ValidatePokedexPreferences002(preferences);
        PokedexPreferences002=preferences;
    }
    internal static void ValidatePokedexPreferences002(PokedexSettings002 preferences)
    {
        if(preferences is null || !Enum.IsDefined(preferences.Mode) || !Enum.IsDefined(preferences.Order))
            throw new InvalidDataException("Invalid Pokédex preferences.");
        // Campaign currently has no persisted nationalMagic/unlock producer.
        if(preferences.Mode!=PokedexMode002.Regional)
            throw new InvalidDataException("National Pokédex preferences require a represented source unlock.");
    }
}

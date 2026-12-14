namespace Emerald.World;
public sealed class SourceWorldStateService
{
    private readonly WorldState _world;
    public SourceWorldStateService(WorldState world) => _world = world ?? throw new ArgumentNullException(nameof(world));
    internal void RevealCinematicPlayer() => _world.SetPlayerHidden(false);

    public bool ReadFlag(string identifier)
    {
        ValidateFlag(identifier);
        return _world.HasFlag(identifier);
    }
    public void SetFlag(string identifier) { ValidateFlag(identifier); _world.SetFlag(identifier); }
    public void ClearFlag(string identifier) { ValidateFlag(identifier); _world.ClearFlag(identifier); }
    public int ReadVariable(string identifier)
    {
        ValidateVariable(identifier);
        return _world.GetVar(identifier);
    }
    public void SetVariable(string identifier, int value) { ValidateVariable(identifier); _world.SetVar(identifier, value); }
    public void RestorePlayerVisibility(string map,bool hidden){if(_world.CurrentMap==map)_world.SetPlayerHidden(hidden);}
    public bool CompareVariable(string identifier, int expected)
        => ReadVariable(identifier) == expected;
    public static void ValidateFlag(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier) || !identifier.StartsWith("FLAG_", StringComparison.Ordinal))
            throw new InvalidOperationException($"Unsupported source flag identifier '{identifier}'.");
    }
    public static void ValidateVariable(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier) || !identifier.StartsWith("VAR_", StringComparison.Ordinal)&&identifier is not("GAME_STAT_GAME_STAT_RESTED_AT_HOME" or "GAME_STAT_GAME_STAT_USED_CLOCK" or "GAME_STAT_GAME_STAT_USED_POKECENTER" or "GAME_STAT_GAME_STAT_PLANTED_BERRIES"))
            throw new InvalidOperationException($"Unsupported source variable identifier '{identifier}'.");
    }
}


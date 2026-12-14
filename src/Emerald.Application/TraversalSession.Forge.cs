using Emerald.Core;
using Emerald.World;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    public void PrepareForgeCampaign(MapPosition spawn, Func<PartyPokemon, bool> hasFollowerArt)
    {
        if (!IsForgeMap(Catalogue.Find(spawn.Map)))
            throw new ArgumentException("Start the Forge playtest on a map from its package.", nameof(spawn));
        var scenario = DeveloperScenario.All.Single(entry => entry.Id == DeveloperScenarioId.General);
        // Una prueba nueva de un mapa adaptado necesita los actores de entrada de la campaña.
        PrepareDeveloperScenario(scenario with { Spawn = spawn, Facing = Facing.Down }, hasFollowerArt,
            runMapEntry: Catalogue.Find(spawn.Map)?.AdaptedByPackage is not null);
        var follower = Party.Slots.OfType<PartyPokemon>().FirstOrDefault(member => hasFollowerArt(member));
        if (follower is not null) SetFollower(follower.Personality);
    }

    /// <summary>Applies an explicit package launch position to the settled session, including a loaded save.</summary>
    public void ApplyForgeSpawn(MapPosition spawn)
    {
        var map = Catalogue.Find(spawn.Map);
        if (!IsCampaign || !IsForgeMap(map) || SaveBlockedReason is not null)
            throw new InvalidOperationException("Forge spawn requires a settled campaign test session and an authored map.");
        RelocateDeveloperPlayer(spawn, Facing.Down,
            runMapEntry: map?.AdaptedByPackage is not null && _world.CurrentMap != spawn.Map);
    }

    // Solo ajusta la partida aislada de un mapa de pruebas sin geometría de campaña.
    public void SetForgeTestBadge(int number, bool obtained)
    {
        RequireDeveloperField();
        if (Catalogue.Find(_world.CurrentMap)?.AuthoredPackageId is null || number is < 1 or > 8)
            throw new InvalidOperationException("Use a valid badge on a Forge test map.");
        string flag = FormattableString.Invariant($"FLAG_BADGE{number:D2}_GET");
        if (obtained) _world.SetFlag(flag);
        else _world.ClearFlag(flag);
    }

    private static bool IsForgeMap(WorldMap? map) =>
        map?.AuthoredPackageId is not null || map?.AdaptedByPackage is not null;
}

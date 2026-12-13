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
        PrepareDeveloperScenario(scenario with { Spawn = spawn, Facing = Facing.Down }, hasFollowerArt);
        var follower = Party.Slots.OfType<PartyPokemon>().FirstOrDefault(member => hasFollowerArt(member));
        if (follower is not null) SetFollower(follower.Personality);
    }

    /// <summary>Applies an explicit package launch position to the settled session, including a loaded save.</summary>
    public void ApplyForgeSpawn(MapPosition spawn)
    {
        var map = Catalogue.Find(spawn.Map);
        if (!IsCampaign || !IsForgeMap(map) || SaveBlockedReason is not null)
            throw new InvalidOperationException("Forge spawn requires a settled campaign test session and an authored map.");
        RelocateDeveloperPlayer(spawn, Facing.Down);
    }

    private static bool IsForgeMap(WorldMap? map) =>
        map?.AuthoredPackageId is not null || map?.AdaptedByPackage is not null;
}

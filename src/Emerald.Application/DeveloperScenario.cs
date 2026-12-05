using Emerald.Core;
using Emerald.Battle;
using Emerald.World;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application;

public enum DeveloperScenarioId { General, Followers, Evolution, Battle, Exploration, SurveyRematch, Mega }

public sealed record DeveloperScenario(DeveloperScenarioId Id, string Name, string Details, string SaveSlot,
    MapPosition Spawn, Facing Facing)
{
    public static IReadOnlyList<DeveloperScenario> All { get; } = Array.AsReadOnly(new[]
    {
        new DeveloperScenario(DeveloperScenarioId.General, DeveloperText.GeneralScenario, DeveloperText.GeneralScenarioDetails,
            "dev-general.json", new("MAP_PETALBURG_CITY", 20, 17), Facing.Up),
        new DeveloperScenario(DeveloperScenarioId.Followers, DeveloperText.Followers, DeveloperText.FollowerScenarioDetails,
            "dev-followers.json", new("MAP_PETALBURG_CITY", 6, 11), Facing.Right),
        new DeveloperScenario(DeveloperScenarioId.Evolution, DeveloperText.EvolutionScenario, DeveloperText.EvolutionScenarioDetails,
            "dev-evolution.json", new("MAP_PETALBURG_CITY", 20, 17), Facing.Up),
        new DeveloperScenario(DeveloperScenarioId.Battle, DeveloperText.Battle, DeveloperText.BattleScenarioDetails,
            "dev-battle.json", new("MAP_ROUTE102", 1, 7), Facing.Right),
        new DeveloperScenario(DeveloperScenarioId.Exploration, DeveloperText.ExplorationScenario, DeveloperText.ExplorationScenarioDetails,
            "dev-exploration.json", new("MAP_PETALBURG_CITY", 28, 17), Facing.Right),
        new DeveloperScenario(DeveloperScenarioId.SurveyRematch, DeveloperText.SurveyScenario, DeveloperText.SurveyScenarioDetails,
            "dev-survey-rematch.json", new("MAP_SURVEY_CAMP", 17, 13), Facing.Up),
        new DeveloperScenario(DeveloperScenarioId.Mega, DeveloperText.MegaScenario, DeveloperText.MegaScenarioDetails,
            "dev-mega.json", new("MAP_PETALBURG_CITY", 20, 17), Facing.Up)
    });
}

public sealed record DeveloperOpponent(string Name, string Details, SpeciesId Species, byte Level, IReadOnlyList<MoveId> Moves);
public sealed record DeveloperDestination(string Name, MapPosition Position);

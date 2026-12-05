using Emerald.Core;
using Emerald.Battle;
using Emerald.World;
using MapPosition = Emerald.World.MapPosition;

namespace Emerald.Application;

public enum DeveloperScenarioId { General, Followers, Evolution, Battle, Exploration, SurveyRematch }

public sealed record DeveloperScenario(DeveloperScenarioId Id, string Name, string Details, string SaveSlot,
    MapPosition Spawn, Facing Facing)
{
    public static IReadOnlyList<DeveloperScenario> All { get; } = Array.AsReadOnly(new[]
    {
        new DeveloperScenario(DeveloperScenarioId.General, "Partida general", "Equipo, objetos, dinero y acceso al PC.",
            "dev-general.json", new("MAP_PETALBURG_CITY", 20, 17), Facing.Up),
        new DeveloperScenario(DeveloperScenarioId.Followers, "Seguidores", "Prueba FOLLOW entre Petalia, Ruta 102 y sus edificios.",
            "dev-followers.json", new("MAP_PETALBURG_CITY", 6, 11), Facing.Right),
        new DeveloperScenario(DeveloperScenarioId.Evolution, "Evoluciones", "Iniciales al nivel 15. Usa un caramelo desde F10 o gana un combate.",
            "dev-evolution.json", new("MAP_PETALBURG_CITY", 20, 17), Facing.Up),
        new DeveloperScenario(DeveloperScenarioId.Battle, "Combate", "Equipo y oponentes para probar efectos en combates individuales.",
            "dev-battle.json", new("MAP_ROUTE102", 1, 7), Facing.Right),
        new DeveloperScenario(DeveloperScenarioId.Exploration, "Exploración", "Cruza a Ruta 102 o viaja a mapas integrados desde F10.",
            "dev-exploration.json", new("MAP_PETALBURG_CITY", 28, 17), Facing.Right),
        new DeveloperScenario(DeveloperScenarioId.SurveyRematch, "Revancha de Noa", "Habla con Noa para aceptar su revancha en Survey Camp.",
            "dev-survey-rematch.json", new("MAP_SURVEY_CAMP", 17, 13), Facing.Up)
    });
}

public sealed record DeveloperOpponent(string Name, string Details, SpeciesId Species, byte Level, IReadOnlyList<MoveId> Moves);
public sealed record DeveloperDestination(string Name, MapPosition Position);

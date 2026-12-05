using Godot;
using Emerald.Application;

public partial class OverworldSessionOwner : Node
{
    // El dominio puede sobrevivir a la sustitución del nodo visual mientras hay una continuación pendiente.
    public TraversalSession? Session { get; set; }
    public PlayerProfile? NewGameProfile {get;set;}
    public GameOptions? Options {get;set;}
    public GameKeyBindings001? Bindings {get;set;}
    public bool RequestedContinue {get;set;}
    public bool DeveloperModeUnlocked { get; set; }
    public bool RequestedDeveloperScenarios { get; set; }
    public DeveloperScenario? DeveloperScenario { get; set; }
    public bool RestoreDeveloperScenario { get; set; }
}

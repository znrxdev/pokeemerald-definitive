using Godot;
using Emerald.Application;

public partial class OverworldSessionOwner : Node
{
    // El dominio puede sobrevivir a la sustitución del nodo visual mientras hay una continuación pendiente.
    public TraversalSession? Session { get; set; }
}

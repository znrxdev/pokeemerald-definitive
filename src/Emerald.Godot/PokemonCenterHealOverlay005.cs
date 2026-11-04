using Emerald.Application;
using Godot;

/// <summary>
/// Draws only original field-effect pixels. The host positions this Node2D
/// in source screen coordinates within the World viewport and preserves the
/// source OBJ priority2 (behind higher priority actors, above the terrain).
/// It owns no simulation clock, party, script completion or audio playback.
/// </summary>
public partial class PokemonCenterHealOverlay005 : Node2D
{
    private PokemonCenterHealSnapshot005? _view;
    private Vector2 _sourceOrigin;
    private readonly Dictionary<string,Texture2D> _textures = [];
    public override void _Ready() => TextureFilter = TextureFilterEnum.Nearest;
    public void Present(PokemonCenterHealSnapshot005? snapshot, Vector2 sourceScreenOrigin = default)
    {
        _view = snapshot; _sourceOrigin = sourceScreenOrigin;
        Visible = snapshot is {Active:true}; QueueRedraw();
    }
    private Texture2D Texture(string name)
    {
        if (!_textures.TryGetValue(name,out var texture))
            _textures[name] = texture = GD.Load<Texture2D>("res://HealingOriginal005/"+name+".png")
                ?? throw new InvalidDataException("Missing original healing resource: "+name);
        return texture;
    }
    public override void _Draw()
    {
        if (_view is not {Active:true} view) return;
        // Lower Y sprites sort behind higher Y at equal source OBJ priority.
        if (view.MonitorVisible)
            DrawTexture(Texture("monitor-"+view.MonitorFrame),_sourceOrigin+new Vector2(view.MonitorCenterX-12,view.MonitorCenterY-8));
        string ball = view.PaletteMode == 0 ? "ball-base" : $"ball-mode{view.PaletteMode}-phase{view.PaletteCounter}";
        foreach (var pose in view.Balls)
            DrawTexture(Texture(ball),_sourceOrigin+new Vector2(pose.CenterX-4,pose.CenterY-4));
    }
}

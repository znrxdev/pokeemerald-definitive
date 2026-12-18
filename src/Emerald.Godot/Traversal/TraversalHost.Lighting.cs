using Godot;

public partial class TraversalHost
{
    private ColorRect? _darkness;
    private ShaderMaterial? _lightMask;
    private int _lastRadius;

    private void UpdateFieldLighting()
    {
        if (_session.FieldLightRadius is not { } radius)
        {
            if (_darkness != null) _darkness.Visible = false;
            return;
        }
        if (_darkness == null)
        {
            // World coordinates follow camera movements while the UI remains above the mask.
            var shader = new Shader { Code = """
                shader_type canvas_item;
                uniform float radius;
                void fragment() {
                    float d = length(floor(UV * 1024.0) - vec2(512.0));
                    COLOR = vec4(0.01, 0.02, 0.045, smoothstep(radius - 3.0, radius + 2.0, d));
                }
                """ };
            _lightMask = new ShaderMaterial { Shader = shader };
            _darkness = new ColorRect
            {
                Name = "FieldDarkness", ZIndex = 80, Size = new(1024, 1024),
                Material = _lightMask, MouseFilter = MouseFilterEnum.Ignore
            };
            _viewport.AddChild(_darkness);
        }
        _darkness.Visible = true;
        _darkness.Position = _avatar.Position - new Vector2(512, 522);
        if (radius == _lastRadius) return;
        _lightMask!.SetShaderParameter("radius", (float)radius);
        _lastRadius = radius;
    }
}

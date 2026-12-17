using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private ShaderMaterial? _dexFieldBackground, _dexFieldSprites;
    private readonly Dictionary<CanvasItem, (Material? Material, bool Parent)> _dexFieldMaterials = [];

    private void PresentPokedexField(CampaignMenuView? view)
    {
        var dex=view?.PokedexFieldTransition;
        var item=view?.KeyItemFieldTransition;
        if (dex is null && item is null)
        {
            RestorePokedexFieldPalette();
            return;
        }
        if (_dexFieldBackground is null)
        {
            var shader = GD.Load<Shader>("res://SourcePaletteBlack002.gdshader");
            _dexFieldBackground = new() { Shader = shader };
            _dexFieldSprites = new() { Shader = shader };
            TreeExiting += DisposePokedexFieldPalette;
        }
        if (_dexFieldMaterials.Count == 0)
            foreach (var root in _viewport.GetChildren())
                BindWorldPalette(root, ReferenceEquals(root, _actorLayer) ? _dexFieldSprites! : _dexFieldBackground);
        _dexFieldBackground.SetShaderParameter("coefficient", dex?.BackgroundFade ?? item!.BackgroundFade);
        _dexFieldSprites!.SetShaderParameter("coefficient", dex?.SpriteFade ?? item!.SpriteFade);
    }

    private void BindWorldPalette(Node node, Material palette)
    {
        // The modal menu already projects BG and OBJ through NativePaletteCanvas005.
        if (ReferenceEquals(node, _servicesOverlay)) return;
        if (node is CanvasItem canvas)
        {
            _dexFieldMaterials.Add(canvas, (canvas.Material, canvas.UseParentMaterial));
            canvas.UseParentMaterial = false;
            canvas.Material = palette;
        }
        foreach (var child in node.GetChildren()) BindWorldPalette(child, palette);
    }

    private void RestorePokedexFieldPalette()
    {
        foreach (var (canvas, saved) in _dexFieldMaterials)
        {
            if (!GodotObject.IsInstanceValid(canvas)) continue;
            canvas.Material = saved.Material;
            canvas.UseParentMaterial = saved.Parent;
        }
        _dexFieldMaterials.Clear();
    }

    private void DisposePokedexFieldPalette()
    {
        RestorePokedexFieldPalette();
        _dexFieldBackground?.Dispose();
        _dexFieldSprites?.Dispose();
    }
}

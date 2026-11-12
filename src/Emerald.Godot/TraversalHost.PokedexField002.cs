using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private ShaderMaterial? _dexFieldBackground002, _dexFieldSprites002;
    private readonly Dictionary<CanvasItem, (Material? Material, bool Parent)> _dexFieldMaterials002 = [];

    private void PresentPokedexField002(CampaignMenuView001? view)
    {
        var dex=view?.PokedexFieldTransition002;
        var item=view?.KeyItemFieldTransition002;
        if (dex is null && item is null)
        {
            RestorePokedexFieldPalette002();
            return;
        }
        if (_dexFieldBackground002 is null)
        {
            var shader = GD.Load<Shader>("res://SourcePaletteBlack002.gdshader");
            _dexFieldBackground002 = new() { Shader = shader };
            _dexFieldSprites002 = new() { Shader = shader };
            TreeExiting += DisposePokedexFieldPalette002;
        }
        if (_dexFieldMaterials002.Count == 0)
            foreach (var root in _viewport.GetChildren())
                BindWorldPalette002(root, ReferenceEquals(root, _actorLayer) ? _dexFieldSprites002! : _dexFieldBackground002);
        _dexFieldBackground002.SetShaderParameter("coefficient", dex?.BackgroundFade ?? item!.BackgroundFade);
        _dexFieldSprites002!.SetShaderParameter("coefficient", dex?.SpriteFade ?? item!.SpriteFade);
    }

    private void BindWorldPalette002(Node node, Material palette)
    {
        // The modal menu already projects BG and OBJ through NativePaletteCanvas005.
        if (ReferenceEquals(node, _servicesOverlay001)) return;
        if (node is CanvasItem canvas)
        {
            _dexFieldMaterials002.Add(canvas, (canvas.Material, canvas.UseParentMaterial));
            canvas.UseParentMaterial = false;
            canvas.Material = palette;
        }
        foreach (var child in node.GetChildren()) BindWorldPalette002(child, palette);
    }

    private void RestorePokedexFieldPalette002()
    {
        foreach (var (canvas, saved) in _dexFieldMaterials002)
        {
            if (!GodotObject.IsInstanceValid(canvas)) continue;
            canvas.Material = saved.Material;
            canvas.UseParentMaterial = saved.Parent;
        }
        _dexFieldMaterials002.Clear();
    }

    private void DisposePokedexFieldPalette002()
    {
        RestorePokedexFieldPalette002();
        _dexFieldBackground002?.Dispose();
        _dexFieldSprites002?.Dispose();
    }
}

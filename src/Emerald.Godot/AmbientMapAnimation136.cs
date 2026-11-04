using Godot;
using Emerald.MapImport;

/// <summary>Presentación del programa importado; usa la cadencia física existente de 60 Hz.</summary>
public partial class AmbientMapAnimation136 : Node
{
    [Export] public string MapName { get; set; } = "";
    public MapAnimationState State { get; private set; } = null!;
    private ImageTexture _texture = null!;
    private Image _image = null!;
    public override void _Ready()
    {
        var map = MapResourceBuilder.Read(MapName);
        var original = GD.Load<Texture2D>($"res://Imported/{MapName}/atlas.png").GetImage();
        original.Convert(Image.Format.Rgba8); _image = original;
        State = new(map, _image.GetWidth(), _image.GetData()); _texture = ImageTexture.CreateFromImage(_image);
        var root = GetParent<Node2D>();
        var tiles = (TileSet)root.GetNode<TileMapLayer>("BG3").TileSet.Duplicate(true);
        ((TileSetAtlasSource)tiles.GetSource(0)).Texture = _texture;
        foreach (int bg in new[] { 1, 2, 3 })root.GetNode<TileMapLayer>("BG" + bg).TileSet = tiles;
    }
    public void ResetAnimation()
    {
        State.Reset(); Refresh();
    }
    public void AdvanceTick()
    {
        State.Advance(); Refresh();
    }
    private void Refresh()
    {
        _image.SetData(_image.GetWidth(), _image.GetHeight(), false, Image.Format.Rgba8, State.AtlasRgba);
        _texture.Update(_image);
    }
    public override void _PhysicsProcess(double delta) => AdvanceTick();
    public override void _ExitTree()
    {
        _texture?.Dispose();
        _image?.Dispose();
    }
}

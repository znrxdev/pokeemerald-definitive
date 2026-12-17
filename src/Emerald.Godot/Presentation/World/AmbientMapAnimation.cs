using Godot;
using Emerald.MapImport;

/// <summary>Presentación del programa importado; usa la cadencia física existente de 60 Hz.</summary>
public partial class AmbientMapAnimation : Node
{
    [Export] public string MapName { get; set; } = "";
    public MapAnimationState State { get; private set; } = null!;
    private ImageTexture _texture = null!;
    private Image _image = null!;
    internal bool SuppressUpload {get;set;}
    internal long UploadedFrames {get;private set;}
    public override void _Ready()
    {
        var map = MapResourceBuilder.Read(MapName);
        var original = GD.Load<Texture2D>(MapResourceBuilder.AtlasTexturePath(map)).GetImage();
        original.Convert(Image.Format.Rgba8); _image = original;
        State = new(MapResourceBuilder.ArtworkSource(map), _image.GetWidth(), _image.GetData()); _texture = ImageTexture.CreateFromImage(_image);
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
        if(State.Advance().Length>0)Refresh();
    }
    private void Refresh()
    {
        if(SuppressUpload)return;
        _image.SetData(_image.GetWidth(), _image.GetHeight(), false, Image.Format.Rgba8, State.AtlasRgba);
        // Pixel-only update: keep the TileSet resource and its geometry caches.
        // ImageTexture.Update also emits Changed, invalidating every tile layer.
        // Dimensions, format and mipmaps remain the validated initial values.
        RenderingServer.Texture2DUpdate(_texture.GetRid(),_image,0);
        UploadedFrames++;
    }
    internal byte[] ReadGpuAtlas()
    {
        using var image=_texture.GetImage();
        return image.GetData();
    }
    public override void _PhysicsProcess(double delta) => AdvanceTick();
    public override void _ExitTree()
    {
        _texture?.Dispose();
        _image?.Dispose();
    }
}

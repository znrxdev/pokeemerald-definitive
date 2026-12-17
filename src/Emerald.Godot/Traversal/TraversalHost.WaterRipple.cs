using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private static readonly string[] RipplePlaneNames = ["obj-0", "bg3", "obj-1", "bg2", "obj-2", "bg1", "obj-3"];
    private bool _rippleCapturePending;

    private async void CaptureRippleForBattle(string owner)
    {
        _rippleCapturePending = true;
        try
        {
            var images = await CaptureRipplePlanes();
            try
            {
                if (CurrentBattleSnapshot()?.ExecutionId == owner)
                    _trainerOverlay!.SetRipplePlanes(images);
            }
            finally
            {
                foreach (var image in images) image.Dispose();
            }
        }
        catch (Exception ex) { Fail(ex); }
        finally { _rippleCapturePending = false; }
    }

    private async Task<Image[]> CaptureRipplePlanes()
    {
        var masks = new Dictionary<CanvasItem, uint>();
        var viewports = new List<SubViewport>();
        var images = new List<Image>();
        const int margin = SourceWaterRipple.VerticalMargin;
        try
        {
            var transform = _viewport.CanvasTransform;
            foreach (var root in _nodes.Values.Where(node => node.Visible))
                for (int bg = 1; bg <= 3; bg++)
                {
                    uint mask = 1u << (12 + (7 - 2 * bg));
                    TagRipplePlane(root.GetNode<TileMapLayer>("BG" + bg), mask, masks);
                    if (root.GetNodeOrNull<TileMapLayer>($"OriginalMapBorder/BG{bg}") is { } border)
                        TagRipplePlane(border, mask, masks);
                }
            foreach (var sprite in _actorLayer.GetChildren().OfType<CanvasItem>().Where(item => item.Visible))
            {
                int z = sprite.ZIndex + (sprite.ZAsRelative ? _actorLayer.ZIndex : 0);
                int band = z <= 0 ? 0 : z <= 10 ? 2 : z <= 20 ? 4 : 6;
                TagRipplePlane(sprite, 1u << (12 + band), masks);
            }

            for (int i = 0; i < RipplePlaneNames.Length; i++)
            {
                bool background = i % 2 != 0;
                var camera = transform;
                if (background) camera.Origin += new Vector2(0, margin);
                var capture = new SubViewport
                {
                    Name = "RipplePlane" + i,
                    World2D = _viewport.FindWorld2D(),
                    TransparentBg = true,
                    Size = new Vector2I(240, background ? 160 + 2 * margin : 160),
                    CanvasCullMask = 1u << (12 + i),
                    CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest,
                    RenderTargetClearMode = SubViewport.ClearMode.Always
                };
                viewports.Add(capture);
                _viewport.AddChild(capture);
                capture.CanvasTransform = camera;
                capture.GlobalCanvasTransform = _viewport.GlobalCanvasTransform;
                capture.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            }
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            foreach (var viewport in viewports) images.Add(viewport.GetTexture().GetImage());
            return images.ToArray();
        }
        catch
        {
            foreach (var image in images) image.Dispose();
            throw;
        }
        finally
        {
            foreach (var (item, original) in masks) item.VisibilityLayer = original;
            foreach (var viewport in viewports) viewport.QueueFree();
        }
    }

    private static void TagRipplePlane(CanvasItem item, uint mask, IDictionary<CanvasItem, uint> masks)
    {
        foreach (var child in item.GetChildren().OfType<CanvasItem>())
            TagRipplePlane(child, mask, masks);
        for (var current = item; current is not null; current = current.GetParent() as CanvasItem)
        {
            masks.TryAdd(current, current.VisibilityLayer);
            current.VisibilityLayer |= mask;
        }
    }
}

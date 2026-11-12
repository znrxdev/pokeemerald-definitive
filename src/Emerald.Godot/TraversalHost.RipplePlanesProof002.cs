#if DEBUG
using Godot;
using System.Text.Json;

public partial class TraversalHost
{
    private async void ProveRipplePlanes002()
    {
        _finishing = true;
        SetPhysicsProcess(false);
        var masks = new Dictionary<CanvasItem, uint>();
        var viewports = new List<SubViewport>();
        const int margin = 33;
        string[] order = ["obj-0", "bg3", "obj-1", "bg2", "obj-2", "bg1", "obj-3"];
        try
        {
            var rng = _session.GameState.RandomState;
            string save = ProfileProofSaveHash002();
            var transform = _viewport.CanvasTransform;
            foreach (var root in _nodes.Values.Where(node => node.Visible))
                for (int bg = 1; bg <= 3; bg++)
                {
                    uint mask = 1u << (12 + (7 - 2 * bg));
                    TagRipplePlane002(root.GetNode<TileMapLayer>("BG" + bg), mask, masks);
                    if (root.GetNodeOrNull<TileMapLayer>($"OriginalMapBorder/BG{bg}") is { } border)
                        TagRipplePlane002(border, mask, masks);
                }
            foreach (var sprite in _actorLayer.GetChildren().OfType<CanvasItem>().Where(item => item.Visible))
            {
                int z = sprite.ZIndex + (sprite.ZAsRelative ? _actorLayer.ZIndex : 0);
                int band = z <= 0 ? 0 : z <= 10 ? 2 : z <= 20 ? 4 : 6;
                TagRipplePlane002(sprite, 1u << (12 + band), masks);
            }

            for (int i = 0; i < order.Length; i++)
            {
                bool background = i % 2 != 0;
                var camera = transform;
                if (background) camera.Origin += new Vector2(0, margin);
                var capture = new SubViewport
                {
                    Name = "RippleProof" + i,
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
            Directory.CreateDirectory(_evidence!);
            using (var field = _viewport.GetTexture().GetImage())
                SaveRippleProofPlane002(field, "field");
            for (int i = 0; i < order.Length; i++)
                using (var plane = viewports[i].GetTexture().GetImage())
                    SaveRippleProofPlane002(plane, order[i]);

            if (_session.GameState.RandomState != rng || ProfileProofSaveHash002() != save)
                throw new InvalidOperationException("The plane capture changed the owner RNG or input save.");
            using var report = System.IO.File.Open(Path.Combine(_evidence!, "ripple-planes002.json"), FileMode.CreateNew);
            JsonSerializer.Serialize(report, new
            {
                Status = "CAPTURED_DIRECTED_PREPARED_SURF", _session.Snapshot.Map, _session.Snapshot.X, _session.Snapshot.Y,
                _session.IsSurfing002, Scroll = new { transform.Origin.X, transform.Origin.Y }, Margin = margin,
                RenderOrder = order, RNG = rng, InputSha256 = save, CappedFps = Engine.MaxFps
            }, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex) { Fail(ex); return; }
        finally
        {
            foreach (var (item, original) in masks) item.VisibilityLayer = original;
            foreach (var viewport in viewports) viewport.QueueFree();
        }
        GD.Print("RIPPLE_PLANES002 CAPTURED");
        FinishPokedexProcess002();
    }

    private static void TagRipplePlane002(CanvasItem item, uint mask, IDictionary<CanvasItem, uint> masks)
    {
        foreach (var child in item.GetChildren().OfType<CanvasItem>())
            TagRipplePlane002(child, mask, masks);
        for (var current = item; current is not null; current = current.GetParent() as CanvasItem)
        {
            masks.TryAdd(current, current.VisibilityLayer);
            current.VisibilityLayer |= mask;
        }
    }

    private void SaveRippleProofPlane002(Image image, string name)
    {
        if (image.SavePng(Path.Combine(_evidence!, $"ripple-{name}.png")) != Error.Ok)
            throw new IOException("Unable to save source plane " + name);
    }
}
#endif

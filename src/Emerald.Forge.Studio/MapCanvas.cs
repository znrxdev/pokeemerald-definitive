using Emerald.Content;
using Godot;

namespace Emerald.Forge.Studio;

internal enum CanvasTool { Brush, Rectangle, Inspect }

internal sealed record MapStroke(NativePoint Start, NativePoint End, NativePoint[] Cells, bool Rectangle);

internal sealed partial class MapCanvas : Control
{
    private static readonly float[] ZoomLevels = [0.25f, 0.5f, 1, 2, 3, 4, 6, 8, 12];
    private static readonly Color BackgroundGrid = new("263441");
    private static readonly Color WanderBounds = new("6de0ff");
    private static readonly Color PatrolPath = new("d5b6ff");
    private ImageTexture? _texture;
    private Vector2 _mapSize;
    private Vector2 _pan;
    private int _zoomIndex = 3;
    private bool _fitOnResize;
    private MouseButton _panButton;
    private NativePoint? _start;
    private NativePoint _lastPoint;
    private NativePoint? _hover;
    private NativePoint? _selection;
    private NativeActor[] _trainerSightActors = [];
    private NativeActor[] _movingActors = [];
    private (NativeRegion Area, bool Fits)? _footprint;
    private readonly HashSet<NativePoint> _stroke = [];

    public CanvasTool Tool { get; set; } = CanvasTool.Brush;
    public bool CanPaint { get; set; }
    public bool HasMap => _texture is not null;
    internal Texture2D? PreviewTexture => _texture;
    public float Zoom => ZoomLevels[_zoomIndex];
    public event Action<NativePoint?>? PointHovered;
    public event Action<NativePoint>? PointSelected;
    public event Action<MapStroke>? StrokeFinished;
    public event Action? ZoomChanged;

    private Vector2 Origin => ((Size - _mapSize * Zoom) / 2 + _pan).Round();

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        FocusMode = FocusModeEnum.Click;
        MouseExited += () => SetHover(null);
        Resized += () =>
        {
            if (_fitOnResize)
                Fit();
            else
                QueueRedraw();
        };
    }

    public void Display(ForgeImage? image, bool resetView)
    {
        if (image is null)
        {
            _texture = null;
            _mapSize = Vector2.Zero;
        }
        else
        {
            using Image pixels = Image.CreateFromData(image.Width, image.Height, false, Image.Format.Rgba8, image.Rgba);
            if (_texture is not null && _mapSize == new Vector2(image.Width, image.Height))
                _texture.Update(pixels);
            else
                _texture = ImageTexture.CreateFromImage(pixels);
            _mapSize = new Vector2(image.Width, image.Height);
        }

        if (resetView)
        {
            _start = null;
            _selection = null;
            _stroke.Clear();
            SetHover(null);
            Fit();
        }

        QueueRedraw();
    }

    public void Fit()
    {
        if (!HasMap)
            return;
        _fitOnResize = Size.X <= 128 || Size.Y <= 128;
        float max = Mathf.Min((Size.X - 64) / _mapSize.X, (Size.Y - 64) / _mapSize.Y);
        _zoomIndex = Math.Max(0, Array.FindLastIndex(ZoomLevels, step => step <= Math.Min(4, max)));
        _pan = Vector2.Zero;
        ZoomChanged?.Invoke();
        QueueRedraw();
    }

    public void StepZoom(int step) => ZoomFrom(step, Size / 2);

    public void SelectCell(NativePoint? point)
    {
        _selection = point;
        QueueRedraw();
    }

    public Vector2 PointCenter(NativePoint point) => Origin + new Vector2(point.X + .5f, point.Y + .5f) * (NativeContentJson.CellSize * Zoom);

    public void PreviewFootprint(NativeRegion? region, bool fits = true)
    {
        _footprint = region is { } area ? (area, fits) : null;
        QueueRedraw();
    }

    public void SetTrainerSightActors(NativeActor[] actors)
    {
        _trainerSightActors = actors;
        QueueRedraw();
    }

    public void SetMovingActors(NativeActor[] actors)
    {
        _movingActors = actors;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), StudioTheme.Page);
        for (int y = 20; y < Size.Y; y += 20)
        for (int x = 20; x < Size.X; x += 20)
            DrawRect(new Rect2(x, y, 1, 1), BackgroundGrid);

        if (_texture is null)
            return;
        var area = new Rect2(Origin, _mapSize * Zoom);
        DrawRect(area.Grow(3), new Color("090e15"));
        DrawTextureRect(_texture, area, false);
        DrawRect(area.Grow(1), StudioTheme.Line, false, 1);
        foreach (NativeActor actor in _movingActors)
            DrawMovement(actor);
        foreach (NativeActor actor in _trainerSightActors)
        {
            if (actor.TrainerSight is not { } sight) continue;
            NativePoint direction = actor.Facing switch
            {
                NativeFacing.Up => new(0, -1),
                NativeFacing.Left => new(-1, 0),
                NativeFacing.Right => new(1, 0),
                _ => new(0, 1)
            };
            NativePoint end = actor.At;
            for (int step = 1; step <= sight.Range; step++)
            {
                var cell = new NativePoint(actor.At.X + direction.X * step, actor.At.Y + direction.Y * step);
                if (cell.X < 0 || cell.Y < 0 || cell.X * NativeContentJson.CellSize >= _mapSize.X ||
                    cell.Y * NativeContentJson.CellSize >= _mapSize.Y) break;
                end = cell;
                DrawOutline(RectBetween(cell, cell), new Color("ffb454"));
            }
            if (end != actor.At)
                DrawLine(PointCenter(actor.At), PointCenter(end), new Color("ffb454"), Math.Max(1, Zoom));
        }
        if (_start is { } start)
        {
            if (Tool == CanvasTool.Rectangle)
                DrawOutline(RectBetween(start, _lastPoint), StudioTheme.Accent);
            else
                foreach (NativePoint point in _stroke)
                    DrawOutline(RectBetween(point, point), StudioTheme.Accent);
        }

        if (_selection is { } selection)
            DrawOutline(RectBetween(selection, selection), StudioTheme.Accent, fill: false);
        if (_hover is { } hover && hover != _selection)
            DrawOutline(RectBetween(hover, hover), Colors.White, fill: false);
        if (_footprint is { } preview)
        {
            var region = preview.Area;
            DrawOutline(RectBetween(new(region.X, region.Y), new(region.X + region.Width - 1, region.Y + region.Height - 1)),
                preview.Fits ? StudioTheme.Accent : StudioTheme.Error);
        }
    }

    private void DrawMovement(NativeActor actor)
    {
        if (actor.Movement is not { } movement || actor.At != ClampCell(actor.At))
            return;
        if (movement.Kind is NativeActorMovementKind.WalkSequenceDownRightUpLeft or NativeActorMovementKind.WalkSequenceDownLeftUpRight)
        {
            DrawPatrol(actor.At, movement);
            return;
        }
        var range = movement.Kind switch
        {
            NativeActorMovementKind.WanderAround => new NativePoint(movement.RangeX, movement.RangeY),
            NativeActorMovementKind.WanderHorizontal => new NativePoint(movement.RangeX, 0),
            NativeActorMovementKind.WanderVertical => new NativePoint(0, movement.RangeY),
            _ => default
        };
        if (range == default) return;
        var first = ClampCell(new(actor.At.X - range.X, actor.At.Y - range.Y));
        var last = ClampCell(new(actor.At.X + range.X, actor.At.Y + range.Y));
        Rect2 bounds = RectBetween(first, last);
        DrawRect(bounds, new Color(WanderBounds, .13f));
        DrawRect(bounds, WanderBounds, false, 1.5f);
    }

    private void DrawPatrol(NativePoint start, NativeActorMovement movement)
    {
        int horizontal = movement.Kind == NativeActorMovementKind.WalkSequenceDownRightUpLeft ? movement.RangeX : -movement.RangeX;
        var opposite = new NativePoint(start.X + horizontal, start.Y + movement.RangeY);
        var inBounds = ClampCell(opposite);
        if (opposite != inBounds)
        {
            DrawOutline(RectBetween(start, inBounds), StudioTheme.Error, fill: false);
            return;
        }
        Vector2[] corners = [PointCenter(start), PointCenter(new(start.X, opposite.Y)), PointCenter(opposite),
            PointCenter(new(opposite.X, start.Y)), PointCenter(start)];
        DrawPolyline(corners, PatrolPath, 2, antialiased: true);
        for (int i = 1; i < corners.Length; i++)
        {
            Vector2 step = corners[i] - corners[i - 1];
            float size = Mathf.Min(5, step.Length() / 3);
            Vector2 tip = corners[i - 1] + step / 2;
            Vector2 backward = -step.Normalized() * size;
            Vector2 side = backward.Orthogonal() * .7f;
            DrawPolyline([tip + backward + side, tip, tip + backward - side], PatrolPath, 2, antialiased: true);
        }
    }

    private NativePoint ClampCell(NativePoint point) => new(
        Math.Clamp(point.X, 0, (int)_mapSize.X / NativeContentJson.CellSize - 1),
        Math.Clamp(point.Y, 0, (int)_mapSize.Y / NativeContentJson.CellSize - 1));

    public override void _GuiInput(InputEvent input)
    {
        if (!HasMap)
            return;

        if (input is InputEventMouseMotion motion)
        {
            if (_panButton != MouseButton.None)
                _pan += motion.Relative;
            SetHover(PointAt(motion.Position));
            if (_start.HasValue && _hover is { } point)
                ExtendStroke(point);
            QueueRedraw();
            AcceptEvent();
        }
        else if (input is InputEventMouseButton mouse)
        {
            if (mouse.Pressed && mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
                ZoomFrom(mouse.ButtonIndex == MouseButton.WheelUp ? 1 : -1, mouse.Position);
            else if (mouse.Pressed && (mouse.ButtonIndex == MouseButton.Middle || (mouse.ButtonIndex == MouseButton.Left && Input.IsPhysicalKeyPressed(Key.Space))))
                _panButton = mouse.ButtonIndex;
            else if (mouse.ButtonIndex == _panButton)
                _panButton = MouseButton.None;
            else if (mouse.ButtonIndex == MouseButton.Left && mouse.Pressed && PointAt(mouse.Position) is { } point)
                StartAt(point);
            else if (mouse.ButtonIndex == MouseButton.Left && !mouse.Pressed && _start is { } start)
                Finish(start, PointAt(mouse.Position) ?? _lastPoint);
            else
                return;
            AcceptEvent();
        }
    }

    private void StartAt(NativePoint point)
    {
        GrabFocus();
        _selection = point;
        PointSelected?.Invoke(point);
        if (CanPaint && Tool != CanvasTool.Inspect)
        {
            _start = point;
            _lastPoint = point;
            _stroke.Add(point);
        }
        QueueRedraw();
    }

    private void ExtendStroke(NativePoint point)
    {
        if (Tool == CanvasTool.Brush)
        {
            // Fill the grid positions between sampled pointer events so fast strokes stay continuous.
            int dx = point.X - _lastPoint.X;
            int dy = point.Y - _lastPoint.Y;
            int steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
            for (int step = 1; step <= steps; step++)
                _stroke.Add(new NativePoint(_lastPoint.X + (int)MathF.Round(dx * step / (float)steps),
                    _lastPoint.Y + (int)MathF.Round(dy * step / (float)steps)));
        }

        _lastPoint = point;
    }

    private void Finish(NativePoint start, NativePoint end)
    {
        ExtendStroke(end);
        var stroke = new MapStroke(start, end, [.. _stroke], Tool == CanvasTool.Rectangle);
        _start = null;
        _stroke.Clear();
        StrokeFinished?.Invoke(stroke);
        QueueRedraw();
    }

    private NativePoint? PointAt(Vector2 position)
    {
        Vector2 local = (position - Origin) / Zoom;
        if (local.X < 0 || local.Y < 0 || local.X >= _mapSize.X || local.Y >= _mapSize.Y)
            return null;
        return new NativePoint((int)local.X / NativeContentJson.CellSize, (int)local.Y / NativeContentJson.CellSize);
    }

    private Rect2 RectBetween(NativePoint first, NativePoint second)
    {
        float cell = NativeContentJson.CellSize * Zoom;
        return new Rect2(Origin + new Vector2(Math.Min(first.X, second.X), Math.Min(first.Y, second.Y)) * cell,
            new Vector2(Math.Abs(first.X - second.X) + 1, Math.Abs(first.Y - second.Y) + 1) * cell);
    }

    private void DrawOutline(Rect2 rect, Color color, bool fill = true)
    {
        if (fill)
            DrawRect(rect, new Color(color, .24f));
        DrawRect(rect, color, false, 1);
    }

    private void SetHover(NativePoint? point)
    {
        if (_hover == point)
            return;
        _hover = point;
        PointHovered?.Invoke(point);
        QueueRedraw();
    }

    private void ZoomFrom(int step, Vector2 anchor)
    {
        int next = Math.Clamp(_zoomIndex + step, 0, ZoomLevels.Length - 1);
        if (next == _zoomIndex || !HasMap)
            return;
        Vector2 imageOffset = (anchor - Origin) / Zoom;
        _zoomIndex = next;
        _pan = anchor - imageOffset * Zoom - (Size - _mapSize * Zoom) / 2;
        SetHover(null);
        QueueRedraw();
        ZoomChanged?.Invoke();
    }
}

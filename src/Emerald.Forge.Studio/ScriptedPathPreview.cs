using Emerald.Content;
using Godot;

namespace Emerald.Forge.Studio;

/// <summary>Proyección de la ruta sobre la textura existente. No ejecuta ni bloquea el evento.</summary>
internal sealed class ScriptedPathPreview
{
    private readonly List<(Vector2 Point, int Segment, bool Blocked)> _points = [];
    private Vector2 _start;
    public string? Warning { get; private set; }
    public bool CrossesEdge { get; private set; }
    public bool AtBoundary { get; private set; }

    public static NativePoint Start(NativeMap map, string actor, IEnumerable<NativeAction> previous)
    {
        var origin = map.Actors.FirstOrDefault(npc => npc.Id == actor)?.At ?? map.Spawn;
        var start = new Vector2(origin.X, origin.Y);
        foreach (var step in previous)
        {
            if (step is SetActorPositionAction place && place.Actor == actor)
            {
                start = new Vector2(place.Position.X, place.Position.Y);
                continue;
            }
            var action = step switch
            {
                MoveActorAction move when move.Actor == actor => move,
                ParallelMovementAction group => group.Movements.FirstOrDefault(move => move.Actor == actor),
                _ => null
            };
            if (action is null) continue;
            foreach (var segment in action.Segments)
                start += Delta(segment.Direction) * segment.Tiles;
        }
        return new NativePoint((int)start.X, (int)start.Y);
    }

    public void Project(NativeMap map, NativePoint origin, IEnumerable<MovementSegment> path, string? connectedMap)
    {
        _points.Clear();
        Warning = null;
        CrossesEdge = AtBoundary = false;
        _start = new Vector2(origin.X + 0.5f, origin.Y + 0.5f);
        Vector2 cursor = _start;
        int part = 0;
        foreach (var segment in path)
        {
            Vector2 direction = Delta(segment.Direction);
            for (int step = 0; step < segment.Tiles; step++)
            {
                cursor += direction;
                NativePoint tile = new(Mathf.FloorToInt(cursor.X), Mathf.FloorToInt(cursor.Y));
                bool inside = map.Contains(tile);
                CrossesEdge |= !inside;
                AtBoundary |= inside && (tile.X == 0 || tile.Y == 0 || tile.X == map.Width - 1 || tile.Y == map.Height - 1);
                bool blocked = inside ? !NativeContentValidation.IsWalkable(map, tile) : connectedMap is null ||
                    map.Connections.Length > 0 && !map.Connections.Any(link => link.Map == connectedMap &&
                        (link.Direction switch
                        {
                            NativeFacing.Left => tile.X < 0,
                            NativeFacing.Right => tile.X >= map.Width,
                            NativeFacing.Up => tile.Y < 0,
                            NativeFacing.Down => tile.Y >= map.Height,
                            _ => false
                        }));
                if (blocked)
                    Warning = "Estimated route crosses a blocked tile or map edge. Verify the actual start in Build & Play.";
                _points.Add((cursor, part, blocked));
            }
            part++;
        }
    }

    private static Vector2 Delta(NativeFacing facing) => facing switch
    {
        NativeFacing.Down => Vector2.Down,
        NativeFacing.Up => Vector2.Up,
        NativeFacing.Left => Vector2.Left,
        NativeFacing.Right => Vector2.Right,
        _ => throw new ArgumentOutOfRangeException(nameof(facing))
    };

    public void Draw(Control canvas, Texture2D? texture, int selected)
    {
        var bounds = new Rect2(_start, Vector2.Zero);
        foreach (var point in _points)
            bounds = bounds.Expand(point.Point);
        bounds = bounds.Grow(1.6f);
        float scale = Mathf.Min(42f, Mathf.Min(canvas.Size.X / bounds.Size.X, canvas.Size.Y / bounds.Size.Y));
        Vector2 offset = (canvas.Size / 2 - bounds.GetCenter() * scale).Round();
        canvas.DrawRect(new Rect2(Vector2.Zero, canvas.Size), StudioTheme.Page);
        if (texture is not null)
            canvas.DrawTextureRect(texture, new Rect2(offset, texture.GetSize() * (scale / NativeContentJson.CellSize)),
                false, new Color(0.75f, 0.78f, 0.83f));

        Vector2 start = offset + _start * scale;
        Vector2 from = start;
        foreach (var (point, part, blocked) in _points)
        {
            var to = offset + point * scale;
            var color = blocked ? StudioTheme.Error : part == selected ? new Color("ffe998") : StudioTheme.Accent;
            canvas.DrawLine(from, to, StudioTheme.Page, 7);
            canvas.DrawLine(from, to, color, 3);
            var heading = (to - from).Normalized();
            var middle = to.Lerp(from, 0.4f);
            if (scale >= 15)
            {
                canvas.DrawLine(middle, middle - heading * 5 + heading.Orthogonal() * 4, color, 3);
                canvas.DrawLine(middle, middle - heading * 5 - heading.Orthogonal() * 4, color, 3);
            }
            canvas.DrawCircle(to, 3, color);
            from = to;
        }
        canvas.DrawCircle(start, 6, StudioTheme.Page);
        canvas.DrawCircle(start, 4, Colors.White);
        canvas.DrawCircle(from, 7, StudioTheme.Page);
        canvas.DrawCircle(from, 5, StudioTheme.Accent);
    }
}

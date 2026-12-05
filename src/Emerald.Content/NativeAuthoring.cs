using System.Text.Json.Serialization;

namespace Emerald.Content;

public readonly record struct NativeRegion(int X, int Y, int Width, int Height)
{
    public bool Contains(NativePoint point) => point.X >= X && point.X < (long)X + Width &&
        point.Y >= Y && point.Y < (long)Y + Height;

    public bool Intersects(NativeRegion other) => X < (long)other.X + other.Width && other.X < (long)X + Width &&
        Y < (long)other.Y + other.Height && other.Y < (long)Y + Height;
}

public sealed record NativeAuthoringCatalog(int SchemaVersion, NativePrefab[] Prefabs, NativeTerrainBrush[] TerrainBrushes);
public sealed record NativeMapAuthoring(NativePrefabInstance[] Prefabs, NativeBrushArea[] Terrain, NativeCellOverride[] Overrides);
public sealed record NativePrefabInstance(string Id, string Prefab, NativePoint At);
public sealed record NativeBrushArea(string Brush, NativePoint[] Cells);
public sealed record NativeCellOverride(NativePoint At, string? Layer = null, string? Tile = null,
    NativeTerrain? Terrain = null, byte? Elevation = null);

public enum NativeAttachmentKind { Door, Actor }
public sealed record NativePrefabAttachment(string Id, NativeAttachmentKind Kind, NativePoint At, NativeFacing Facing);

public sealed record NativePrefab(string Id, string Name, string Category, string Tileset,
    int Width, int Height, NativePoint Anchor, NativeLayer[] Layers, NativeTerrain?[] Navigation,
    byte?[]? Elevations, NativePrefabAttachment[] Attachments, string Provenance);

public enum NativeBrushKind { Uniform, Edges }
public sealed record NativeTerrainTileRule(int Mask, string Tile);
public sealed record NativeTerrainBrush(string Id, string Name, string Category, string Tileset,
    NativeBrushKind Kind, NativeTerrain? Navigation, NativeTerrainTileRule[] Tiles, string Provenance)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ConnectionGroup { get; init; }
}

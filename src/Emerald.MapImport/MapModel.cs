using System.Text.Json;

namespace Emerald.MapImport;

public sealed record SourceHash(string Path, string Sha256, long Bytes);
public sealed record TileReference(ushort Raw, int TileId, int Palette, bool FlipH, bool FlipV);
public sealed record Metatile(int Id, string Tileset, ushort RawAttributes, int Behavior, int LayerType, TileReference[] Tiles)
{
    internal static int DecodeBehavior(ushort rawAttributes) => rawAttributes & 0xff;
    internal static int DecodeLayer(ushort rawAttributes) => rawAttributes >> 12;
}

public sealed record MapCell(int X, int Y, ushort Raw, int MetatileId, int Collision, int Elevation);
public sealed record DrawCell(int X, int Y, int Background, ushort RawTile, int AtlasIndex, bool FlipH, bool FlipV);
public sealed record AtlasEntry(int Index, int TileId, int Palette, string Source, int LocalTile);
public sealed record SourceGap(int AtlasIndex, int TileId, int Palette, string Reason);
public sealed record AnimationTrack(string Callback, string Name, int DestinationTile, int TileCount,
    int PeriodTicks, int PhaseTick, string[] Frames, string Policy, AnimationProgram? Program = null);
public sealed record AnimationUpload(int Tick, int Frame, int DestinationTile);
public sealed record AnimationProgram(int CounterMax, AnimationUpload[] Uploads, byte[][] IndexedFrames);
public sealed record TilesetInfo(string Id, bool IsSecondary, string TilesPath, int TileCount, string MetatilesPath, string AttributesPath, string Callback);

/// <summary>Contrato neutral v1. La colisión/elevación son datos, no física Godot ni reglas nuevas de World.</summary>
public sealed record ImportedMap(int ContractVersion, string Name, int Width, int Height,
    string LayoutVersion, int PrimaryTileOffset, int PrimaryMetatileCount, int PrimaryPaletteCount,
    JsonElement Header, JsonElement Layout, ushort[] Border, TilesetInfo[] Tilesets,
    MapCell[] Cells, Metatile[] Metatiles, DrawCell[] DrawCells, AtlasEntry[] Atlas,
    ushort[][] PaletteBgr555, AnimationTrack[] Animations, SourceHash[] Sources, SourceGap[] SourceGaps,
    string AnimationPolicy, string ColorPolicy);

public sealed record ImportResult(ImportedMap Map, int AtlasWidth, int AtlasHeight, byte[] AtlasRgba);

public static class MapJson
{
    public static JsonSerializerOptions Options { get; } = new() { WriteIndented = true };
}

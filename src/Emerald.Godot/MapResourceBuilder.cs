using Godot;
using Emerald.MapImport;
using System.Text.Json;
using System.Text.RegularExpressions;

public static class MapResourceBuilder
{
    public static ImportedMap Read(string name)
    {
        var json = Godot.FileAccess.GetFileAsString($"res://Imported/{name}/map.json");
        return JsonSerializer.Deserialize<ImportedMap>(json) ?? throw new InvalidDataException("Imported map contract unavailable.");
    }
    private static string ArtworkName(ImportedMap map)
    {
        if (!map.Header.TryGetProperty("project_atlas_map", out var value)) return map.Name;
        string name = value.GetString() ?? "";
        if (!Regex.IsMatch(name, "^[A-Z][A-Za-z0-9_]*$") || name == map.Name)
            throw new InvalidDataException("Invalid integrated atlas provider.");
        return name;
    }

    public static string AtlasTexturePath(ImportedMap map) => $"res://Imported/{ArtworkName(map)}/atlas.png";

    public static ImportedMap ArtworkSource(ImportedMap map)
    {
        string name = ArtworkName(map);
        if (name == map.Name) return map;
        var source = Read(name);
        if (source.Name != name || ArtworkName(source) != name)
            throw new InvalidDataException("The atlas provider must own its textures.");
        return source;
    }

    public static void Build(string name)
    {
        var map = Read(name);
        var texture = GD.Load<Texture2D>(AtlasTexturePath(map)) ?? throw new InvalidDataException("Atlas texture unavailable.");
        var tileSet = new TileSet { TileSize = new Vector2I(8,8) };
        tileSet.AddCustomDataLayer();tileSet.SetCustomDataLayerName(0,"GlobalTileId");tileSet.SetCustomDataLayerType(0,Variant.Type.Int);
        tileSet.AddCustomDataLayer();tileSet.SetCustomDataLayerName(1,"PaletteBank");tileSet.SetCustomDataLayerType(1,Variant.Type.Int);
        var atlas = new TileSetAtlasSource { Texture = texture, TextureRegionSize = new Vector2I(8,8) };tileSet.AddSource(atlas,0);
        foreach (var entry in map.Atlas)
        {
            var coords = new Vector2I(entry.Index % 32,entry.Index / 32);atlas.CreateTile(coords);
            var data = atlas.GetTileData(coords,0);data.SetCustomData("GlobalTileId",entry.TileId);data.SetCustomData("PaletteBank",entry.Palette);
        }
        string setPath = $"res://Imported/{name}/tileset.tres";
        if (ResourceSaver.Save(tileSet,setPath) != Error.Ok)throw new IOException("Could not save TileSet.");
        tileSet.TakeOverPath(setPath);
        var root = new Node2D { Name = name,TextureFilter = CanvasItem.TextureFilterEnum.Nearest };
        root.SetMeta("metadata_resource",$"res://Imported/{name}/map.json");root.SetMeta("width",map.Width);root.SetMeta("height",map.Height);root.SetMeta("source_gap_count",map.SourceGaps.Length);
        foreach (int background in new[]{3,2,1})
        {
            var layer = new TileMapLayer { Name="BG"+background,TileSet=tileSet,ZIndex=(3-background)*10,
                CollisionEnabled=false,NavigationEnabled=false,OcclusionEnabled=false,TextureFilter=CanvasItem.TextureFilterEnum.Nearest };
            root.AddChild(layer);layer.Owner=root;
            foreach (var cell in map.DrawCells.Where(c => c.Background == background))
            {
                int transform = (cell.FlipH ? (int)TileSetAtlasSource.TransformFlipH : 0) | (cell.FlipV ? (int)TileSetAtlasSource.TransformFlipV : 0);
                layer.SetCell(new Vector2I(cell.X,cell.Y),0,new Vector2I(cell.AtlasIndex%32,cell.AtlasIndex/32),transform);
            }
        }
        if (ArtworkSource(map).Animations.Any(track => track.Program is not null))
        {
            var animation = new AmbientMapAnimation136 { Name="AmbientAnimation136", MapName=name };
            root.AddChild(animation);animation.Owner=root;
        }
        var scene = new PackedScene();if (scene.Pack(root) != Error.Ok || ResourceSaver.Save(scene,$"res://Imported/{name}/{name}.tscn") != Error.Ok)throw new IOException("Could not save TileMapLayer scene.");
        Canonicalize(setPath);Canonicalize($"res://Imported/{name}/{name}.tscn");
        root.Free();GD.Print($"MAP_RESOURCE_BUILT {name} layers=3 cells={map.DrawCells.Length} gaps={map.SourceGaps.Length}");
    }
    private static void Canonicalize(string path)
    {
        string file = ProjectSettings.GlobalizePath(path),text = System.IO.File.ReadAllText(file);
        // Los identificadores de editor no forman parte del contrato del mapa; se estabilizan para comparar outputs.
        text = Regex.Replace(text," unique_id=\\d+",string.Empty);
        text = Regex.Replace(text," uid=\"[^\"]+\"",string.Empty);
        var declarations = Regex.Matches(text,"^\\[(ext_resource|sub_resource)\\b[^\\r\\n]*? id=\"([^\"]+)\"",RegexOptions.Multiline).ToArray();
        for (int i=0;i<declarations.Length;i++)
        {
            string oldId=declarations[i].Groups[2].Value,newId="r"+i;
            text=text.Replace($"id=\"{oldId}\"",$"id=\"{newId}\"",StringComparison.Ordinal)
                .Replace($"ExtResource(\"{oldId}\")",$"ExtResource(\"{newId}\")",StringComparison.Ordinal)
                .Replace($"SubResource(\"{oldId}\")",$"SubResource(\"{newId}\")",StringComparison.Ordinal);
        }
        System.IO.File.WriteAllText(file,text.Replace("\r\n","\n",StringComparison.Ordinal));
    }
}

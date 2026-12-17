using System.Text.Json;
using Emerald.MapImport;
if (args.Length != 2)throw new ArgumentException("Expected source-bundle evidence-output");
var checks = new List<object>();var failures = new List<string>();
void Check(string category,string name,Func<bool> test)
{
    try { bool pass = test();checks.Add(new { category,name,status=pass ? "PASS":"FAIL" });if (!pass)failures.Add(name); }
    catch (Exception ex) { checks.Add(new { category,name,status="FAIL",error=ex.ToString() });failures.Add(name); }
}
bool Reject(Action action)
{
    try { action();return false; }catch (Exception ex)when (ex is InvalidDataException or FileNotFoundException or DirectoryNotFoundException) { return true; }
}
var root = args[0];var town = MapImporter.Import(new SourceBundle(root),"LittlerootTown",true);
var route = MapImporter.Import(new SourceBundle(root),"Route101");
Check("A","Non-PNG rejected",() => Reject(() => PngCodec.ReadIndexed([0,1,2,3])));
Check("A","Truncated word rejected",() => Reject(() => MapImporter.Words([1])));
Check("A","Bundle traversal rejected",() => Reject(() => new SourceBundle(root).Bytes("../escape.bin")));
Check("B","Town dimensions from fixed source contract",() => town.Map.Width == 20 && town.Map.Height == 20);
Check("C","400 town cells",() => town.Map.Cells.Length == 400);
Check("D","Manual raw-prefix fixture",() => town.Map.Cells.Take(12).Select(x => x.Raw).SequenceEqual(new ushort[] {1492,1493,1492,1493,1492,1493,1492,1493,1492,13781,12289,12289}));
Check("D","Independent packed value fixture 0xF955",() => MapImporter.DecodeCell(2,3,0xf955) == new MapCell(2,3,0xf955,341,2,15));
Check("D","Little-endian fixture",() => MapImporter.Words([0xd4,0x05,0xd5,0x05]).SequenceEqual(new ushort[]{1492,1493}));
Check("E","Namespace is source-defined, not file-size heuristic",() => town.Map.PrimaryTileOffset == 512 && town.Map.PrimaryMetatileCount == 512 && town.Map.PrimaryPaletteCount == 6);
Check("E","Declared tileset identity",() => town.Map.Tilesets[0].Id == "gTileset_General" && town.Map.Tilesets[1].Id == "gTileset_Petalburg" && town.Map.Tilesets[1].TileCount == 159);
Check("F","Eight slots per source metatile",() => town.Map.Metatiles.All(m => m.Tiles.Length == 8));
Check("F","All used IDs resolve exactly once",() => town.Map.Cells.Select(c => c.MetatileId).Distinct().Order().SequenceEqual(town.Map.Metatiles.Select(m => m.Id)));
Check("G","Both flips and palette fixture",() => MapImporter.DecodeTile(0xfc01) == new TileReference(0xfc01,1,15,true,true));
Check("G","Single flip fixtures",() => MapImporter.DecodeTile(0x0412).FlipH && !MapImporter.DecodeTile(0x0412).FlipV && MapImporter.DecodeTile(0x0812).FlipV && !MapImporter.DecodeTile(0x0812).FlipH);
Check("H","Independent source layer mapping",() => Enumerable.Range(0,8).Select(i => MapImporter.BackgroundFor(0,i)).SequenceEqual(new[]{2,2,2,2,1,1,1,1}) && Enumerable.Range(0,8).Select(i => MapImporter.BackgroundFor(1,i)).SequenceEqual(new[]{3,3,3,3,2,2,2,2}) && Enumerable.Range(0,8).Select(i => MapImporter.BackgroundFor(2,i)).SequenceEqual(new[]{3,3,3,3,1,1,1,1}));
Check("H","4800 microtiles including explicit fill",() => town.Map.DrawCells.Length == 4800 && town.Map.DrawCells.Select(c => (c.Background,c.X,c.Y)).Distinct().Count() == 4800);
Check("H","Unsupported layer rejected",() => Reject(() => MapImporter.BackgroundFor(3,0)));
Check("I","Packed collision roundtrip",() => town.Map.Cells.All(c => ((c.Raw ^ c.MetatileId ^ (c.Collision << 10) ^ (c.Elevation << 12)) == 0)));
Check("J","Known source elevation sample",() => town.Map.Cells[10].Elevation == 3 && town.Map.Cells[0].Elevation == 0 && town.Map.Cells[0].Collision == 1);
Check("K","Attributes preserved without losing unused bits",() => town.Map.Metatiles.All(m => m.Behavior == (m.RawAttributes & 255) && m.LayerType == m.RawAttributes >> 12));
Check("K","Header events preserved",() => town.Map.Header.GetProperty("object_events").GetArrayLength() == 8 && town.Map.Header.GetProperty("warp_events").GetArrayLength() == 3 && town.Map.Header.GetProperty("bg_events").GetArrayLength() == 4 && town.Map.Header.GetProperty("connections").GetArrayLength() == 1);
Check("K","Warp direct fixture",() => town.Map.Header.GetProperty("warp_events")[2].GetProperty("x").GetInt32() == 7 && town.Map.Header.GetProperty("warp_events")[2].GetProperty("y").GetInt32() == 16);
Check("K","Animation metadata and declared sequence",() => town.Map.Animations.Length == 5 && town.Map.Animations.Single(a => a.DestinationTile == 508).Frames.Select(Path.GetFileName).SequenceEqual(new[]{"0.png","1.png","0.png","2.png"}));
const string flowerTrack = "QueueAnimTiles_General_Flower";
var selective = MapImporter.Import(new SourceBundle(root), "Route101",
    timedAnimationTracks: new HashSet<string>(StringComparer.Ordinal) { flowerTrack });
Check("K", "Selected source track keeps other atlas animation tracks static", () =>
    selective.Map.Animations.Where(track => track.Program is not null).Select(track => track.Name).SequenceEqual([flowerTrack]) &&
    selective.Map.Animations.Single(track => track.Name == flowerTrack).Program!.Uploads[1] == new AnimationUpload(16, 1, 508));
Check("K", "Unknown timed source track is rejected", () =>
    Reject(() => MapImporter.Import(new SourceBundle(root), "Route101",
        timedAnimationTracks: new HashSet<string>(StringComparer.Ordinal) { "UnknownTrack" })));
var second = MapImporter.Import(new SourceBundle(root),"LittlerootTown",true);
Check("L","IR byte determinism",() => JsonSerializer.Serialize(town.Map,MapJson.Options) == JsonSerializer.Serialize(second.Map,MapJson.Options));
Check("L","Atlas byte determinism",() => PngCodec.WriteRgba(town.AtlasWidth,town.AtlasHeight,town.AtlasRgba).SequenceEqual(PngCodec.WriteRgba(second.AtlasWidth,second.AtlasHeight,second.AtlasRgba)));
Check("M","All draw references exist",() => town.Map.DrawCells.All(c => c.AtlasIndex >= 0 && c.AtlasIndex < town.Map.Atlas.Length));
Check("M","Missing palette references are explicitly classified",() => town.Map.Atlas.Where(a => a.Palette >= town.Map.PaletteBgr555.Length).All(a => town.Map.SourceGaps.Any(g => g.AtlasIndex == a.Index)) && town.Map.SourceGaps.Length == 8);
Check("M","Strict mode rejects incomplete source",() => Reject(() => MapImporter.Import(new SourceBundle(root),"LittlerootTown")));
Check("M","Gap IDs reproduce prior independent source audit",() => town.Map.SourceGaps.Select(g => g.TileId).Order().SequenceEqual(new[]{800,801,802,803,816,817,818,819}));
Check("N","Palettes use global bank source",() => town.Map.PaletteBgr555[6].SequenceEqual(MapImporter.ReadPalette(File.ReadAllText(Path.Combine(root,"data/tilesets/secondary/petalburg/palettes/06.pal")))));
Check("N","Direct JASC fixture quantizes and expands",() => MapImporter.Expand5(31) == 255 && MapImporter.Expand5(5) == 41 && MapImporter.ReadPalette(File.ReadAllText(Path.Combine(root,"data/tilesets/primary/general/palettes/00.pal")))[0] == (3 | (5 << 5) | (10 << 10)));
Check("N","Missing source fails explicitly",() => Reject(() => MapImporter.Import(new SourceBundle(root),"MissingMapForTest")));
Check("O","Route101 independent header and layout",() => route.Map.Name == "Route101" && route.Map.Cells.Length == 400 && route.Map.Header.GetProperty("connections").GetArrayLength() == 2 && route.Map.Header.GetProperty("object_events").GetArrayLength() == 6);
Check("O","Route101 fixed prefix and differing geometry",() => route.Map.Cells[7].Raw == 1495 && route.Map.Cells[8].Raw == 12760 && !route.Map.Cells.Select(c => c.Raw).SequenceEqual(town.Map.Cells.Select(c => c.Raw)));
Check("P", "Source boundary, link targets and deterministic provenance", () => { SourceChecks.Run(); return true; });
Check("P", "Animation schedule, capacity, atlas and reset", () => { AnimationChecks.Run(selective); return true; });
Check("P", "Indexed PNG filters, CRC and frame conversion", () => { PngChecks.Run(); return true; });
Check("P", "Adapter geometry and event contracts", () => { AdapterChecks.Run(town.Map); return true; });
var result = new { status=failures.Count == 0 ? "PASS":"FAIL", checks, failures, maps=new[]{town.Map.Name,route.Map.Name},scope="Structured importer tests; visual oracle and Godot runtime recorded separately." };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);File.WriteAllText(args[1],JsonSerializer.Serialize(result,MapJson.Options));Console.WriteLine(JsonSerializer.Serialize(result,MapJson.Options));
return failures.Count == 0 ? 0 : 1;

using System.Security.Cryptography;
using System.Text.Json;

namespace Emerald.MapImport;

/// <summary>Imports original field sprites using the existing indexed decoder,
/// source bundle provenance and native RGB555 palette conversion.</summary>
public static class GrassFieldEffectAssets001
{
    public static void Build(string sourceRoot, string outputDirectory)
    {
        var source = new SourceBundle(sourceRoot);
        string output = Path.GetFullPath(outputDirectory);
        if (Directory.Exists(output)) throw new IOException("Preserve prior grass assets: " + output);
        Directory.CreateDirectory(output);
        var palette = MapImporter.ReadPalette(source.Text("graphics/field_effects/palettes/general_1.pal"));
        var outputs = new List<object>();
        foreach (var item in new[] { (Name: "tall", Count: 5), (Name: "long", Count: 4) })
        {
            var indexed = PngCodec.ReadIndexed(source.Bytes("graphics/field_effects/pics/" + item.Name + "_grass.png"));
            if (indexed.Width != item.Count * 16 || indexed.Height != 16) throw new InvalidDataException("Original grass geometry changed.");
            byte[] rgba = PngCodec.FrameRgba(indexed, palette, 0, 0, indexed.Width, indexed.Height);
            byte[] png = PngCodec.WriteRgba(indexed.Width, indexed.Height, rgba);
            string name = item.Name + "-grass.png";
            using (var file = new FileStream(Path.Combine(output, name), FileMode.CreateNew, FileAccess.Write))
            { file.Write(png); file.Flush(true); }
            // Keep transparent palette0 exact; Godot's alpha-border fix would
            // rewrite hidden RGB channels and defeats independent byte checks.
            File.WriteAllText(Path.Combine(output, name + ".import"),
                "[remap]\nimporter=\"texture\"\ntype=\"CompressedTexture2D\"\n\n[deps]\nsource_file=\"res://GrassFieldEffects001/" + name + "\"\n\n[params]\ncompress/mode=0\nmipmaps/generate=false\nprocess/fix_alpha_border=false\nprocess/premult_alpha=false\n");
            outputs.Add(new { Path = name, Width = indexed.Width, Height = indexed.Height, Frames = item.Count,
                Sha256 = Convert.ToHexString(SHA256.HashData(png)), RgbaSha256 = Convert.ToHexString(SHA256.HashData(rgba)) });
        }
        source.Text("src/data/field_effects/field_effect_objects.h");
        source.Text("src/field_effect_helpers.c");
        source.Text("src/event_object_movement.c");
        source.Text("src/metatile_behavior.c");
        source.Text("include/constants/metatile_behaviors.h");
        File.WriteAllText(Path.Combine(output, "manifest.json"), JsonSerializer.Serialize(new
        {
            Schema = 1, Kind = "SOURCE_GRASS_FIELD_EFFECTS_001", SourceRoot = Path.GetFullPath(sourceRoot),
            Sources = source.Sources, Outputs = outputs, SourceExecuted = false,
            Palette = "FLDEFF_PAL_TAG_GENERAL_1; nativeRGB555; index0transparent", Frames = "original horizontal16x16 frames"
        }, new JsonSerializerOptions { WriteIndented = true }));
    }
}

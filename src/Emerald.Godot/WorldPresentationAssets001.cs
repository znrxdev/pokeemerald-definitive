using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Emerald.MapImport;
using Godot;
using File=System.IO.File;

/// <summary>Original clock tiles, palettes, tilemaps, sprite sheets and pivots.
/// Static source decoding; no C execution or generated artwork.</summary>
public static class WorldPresentationAssets001
{
    public static void Build(string sourceRoot)
    {
        var source=new SourceBundle(sourceRoot);
        string output=ProjectSettings.GlobalizePath("res://WorldPresentation001");Directory.CreateDirectory(output);
        var image=PngCodec.ReadIndexed(source.Bytes("graphics/wallclock/clock.png"));
        var hands=PngCodec.ReadIndexed(source.Bytes("graphics/wallclock/hand.png"),allowInvertedGrayscale4Bpp:true);
        var outputs=new List<object>();
        foreach(string gender in new[]{"male","female"})
        {
            var palette=MapImporter.ReadPalette(source.Text("graphics/wallclock/"+gender+".pal"));
            foreach(string mode in new[]{"start","view"})
            {
                var words=MapImporter.Words(source.Bytes("graphics/wallclock/clock_"+mode+".bin"));
                if(words.Length!=32*20)throw new InvalidDataException("Original clock tilemap geometry changed.");
                var pixels=new byte[240*160*4];
                for(int y=0;y<160;y++)for(int x=0;x<240;x++)
                {
                    var tile=MapImporter.DecodeTile(words[y/8*32+x/8]);
                    if(tile.Palette!=0)throw new InvalidDataException("Unreviewed clock palette bank.");
                    int index=image.TilePixel(tile.TileId,tile.FlipH?7-x%8:x%8,tile.FlipV?7-y%8:y%8);
                    Color(pixels,(y*240+x)*4,palette,index,false);
                }
                Publish("clock-"+gender+"-"+mode,240,160,pixels);
            }
            foreach(var sprite in new[]{("minute",0,64,64),("hour",64,64,64),("am",128,16,16),("pm",132,16,16)})
            {
                var pixels=new byte[sprite.Item3*sprite.Item4*4];
                for(int y=0;y<sprite.Item4;y++)for(int x=0;x<sprite.Item3;x++)
                {
                    int index=hands.TilePixel(sprite.Item2+y/8*(sprite.Item3/8)+x/8,x%8,y%8);
                    Color(pixels,(y*sprite.Item3+x)*4,palette,index,true);
                }
                Publish("clock-"+gender+"-"+sprite.Item1,sprite.Item3,sprite.Item4,pixels);
            }
        }
        string code=source.Text("src/wallclock.c");
        string table=Regex.Match(code,@"sClockHandCoords\[\]\[2\]\s*=\s*\{(.*?)\};",RegexOptions.Singleline).Groups[1].Value;
        int Number(string token)=>token.StartsWith('-')?-Convert.ToInt32(token[3..],16):Convert.ToInt32(token[2..],16);
        var offsets=Regex.Matches(table,@"\{\s*(-?0x[0-9a-fA-F]+)\s*,\s*(-?0x[0-9a-fA-F]+)\s*\}").Select(m=>new[]{Number(m.Groups[1].Value),Number(m.Groups[2].Value)}).ToArray();
        if(offsets.Length!=360||offsets[0][0]!=0||offsets[0][1]!=-24)throw new InvalidDataException("Clock hand offset table differs.");
        Write("hand-coordinates.json",JsonSerializer.SerializeToUtf8Bytes(offsets));
        Write("manifest.json",JsonSerializer.SerializeToUtf8Bytes(new{Schema=1,Kind="ORIGINAL_STATIC_CLOCK_ASSETS",SourceRoot=Path.GetFullPath(sourceRoot),Sources=source.Sources,Outputs=outputs,Background="Original32x20tilemap visible30x20; palette0 index0 opaque",Hands="OAM1D sprite tile order; original360 pivot offsets",Filtering="nearest, fix_alpha_border=false",SourceExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
        GD.Print("ORIGINAL_CLOCK_IMPORTED backgrounds=4 sprites=8 offsets=360");
        void Publish(string name,int width,int height,byte[] pixels)
        {
            byte[] bytes=PngCodec.WriteRgba(width,height,pixels);Write(name+".png",bytes);
            Write(name+".png.import",System.Text.Encoding.UTF8.GetBytes($"[remap]\nimporter=\"texture\"\ntype=\"CompressedTexture2D\"\npath=\"res://.godot/imported/{name}.ctex\"\n\n[deps]\nsource_file=\"res://WorldPresentation001/{name}.png\"\ndest_files=[\"res://.godot/imported/{name}.ctex\"]\n\n[params]\ncompress/mode=0\nmipmaps/generate=false\nprocess/fix_alpha_border=false\nprocess/premult_alpha=false\n"));
            outputs.Add(new{Name=name+".png",Width=width,Height=height,Sha256=Convert.ToHexString(SHA256.HashData(bytes)),RgbaSha256=Convert.ToHexString(SHA256.HashData(pixels))});
        }
        void Write(string name,byte[] bytes)
        {
            string path=Path.Combine(output,name);
            if(File.Exists(path)){if(!File.ReadAllBytes(path).SequenceEqual(bytes))throw new IOException("Preserve prior clock asset: "+path);return;}
            using var file=new FileStream(path,FileMode.CreateNew,System.IO.FileAccess.Write);file.Write(bytes);file.Flush(true);
        }
    }
    private static void Color(byte[] output,int offset,ushort[] palette,int index,bool transparent)
    {
        ushort color=palette[index];output[offset]=MapImporter.Expand5(color&31);output[offset+1]=MapImporter.Expand5(color>>5&31);output[offset+2]=MapImporter.Expand5(color>>10&31);output[offset+3]=transparent&&index==0?(byte)0:(byte)255;
    }
}

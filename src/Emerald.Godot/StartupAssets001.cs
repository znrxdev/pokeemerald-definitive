using Godot;
using Emerald.MapImport;
using System.Text.Json;
using System.Security.Cryptography;
using File=System.IO.File;

/// <summary>Selective native indexed-art import. No C execution, source writes, AI replacement or geometry changes.</summary>
public static class StartupAssets001
{
    public static void Build(string root,bool originalHeroesOnly=false)
    {
        var source=new SourceBundle(root);string target=ProjectSettings.GlobalizePath(originalHeroesOnly?"res://HeroOriginal004":"res://Startup001");
        Directory.CreateDirectory(target);
        var receipts=new List<object>();
        Color[] Palette(string path)
        {
            var lines=source.Text(path).Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries);int count=int.Parse(lines[2]);
            if(lines[0]!="JASC-PAL"||lines[1]!="0100"||lines.Length!=count+3)throw new InvalidDataException("Invalid source palette.");
            return lines.Skip(3).Select(line=>{var v=line.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();return new Color(MapImporter.Expand5(v[0]>>3)/255f,MapImporter.Expand5(v[1]>>3)/255f,MapImporter.Expand5(v[2]>>3)/255f);}).ToArray();
        }
        Image Picture(string png,string pal,bool transparent=true,int maximumIndex=15)
        {
            var indexed=PngCodec.ReadIndexed(source.Bytes(png),maximumIndex);var colors=Palette(pal);var image=Image.CreateEmpty(indexed.Width,indexed.Height,false,Image.Format.Rgba8);
            for(int y=0;y<indexed.Height;y++)for(int x=0;x<indexed.Width;x++){int i=indexed.Indices[y*indexed.Width+x];if(i>=colors.Length)throw new InvalidDataException("Palette index mismatch "+png);image.SetPixel(x,y,transparent&&i==0?Colors.Transparent:colors[i]);}return image;
        }
        Image Map(string png,string map,string pal,int width=256,int height=256,bool transparent=true)
        {
            byte[] pngBytes=source.Bytes(png);var indexed=PngCodec.ReadIndexed(pngBytes,pngBytes[24]==8?255:15);
            var words=MapImporter.Words(source.Bytes(map));var colors=Palette(pal);var image=Image.CreateEmpty(width,height,false,Image.Format.Rgba8);
            int columns=width/8;if(words.Length<columns*(height/8))throw new InvalidDataException("Tilemap too short.");
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
            {
                ushort entry=words[y/8*columns+x/8];int tile=entry&1023,px=(entry&1024)!=0?7-x%8:x%8,py=(entry&2048)!=0?7-y%8:y%8;
                if(tile>=indexed.TileCount)continue;
                int index=indexed.TilePixel(tile,px,py);int palette=colors.Length>16&&pngBytes[24]!=8?(entry>>12)*16:0;int color=palette+index;
                if(color>=colors.Length)throw new InvalidDataException("Tile palette mismatch "+map);
                image.SetPixel(x,y,index==0&&transparent?Colors.Transparent:colors[color]);
            }return image;
        }
        void Save(string name,Image image,string policy="Native indexed import; paletteBGR555; native pixels")
        {
            string path=Path.Combine(target,name+".png");
            if(File.Exists(path))
            {using var previous=Image.LoadFromFile(path);previous.Convert(Image.Format.Rgba8);if(!previous.GetData().SequenceEqual(image.GetData()))throw new IOException("Existing generated art differs; preserve and choose a new version: "+path);}
            else {byte[] bytes=image.SavePngToBuffer();using var file=new FileStream(path,FileMode.CreateNew);file.Write(bytes);}
            receipts.Add(new{name,width=image.GetWidth(),height=image.GetHeight(),sha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))),policy});image.Dispose();
        }
        if(!originalHeroesOnly)
        {
        Save("title-rayquaza",Map("graphics/title_screen/rayquaza.png","graphics/title_screen/rayquaza.bin","graphics/title_screen/rayquaza_and_clouds.pal"));
        Save("title-clouds",Map("graphics/title_screen/clouds.png","graphics/title_screen/clouds.bin","graphics/title_screen/rayquaza_and_clouds.pal"));
        Save("logo-native",Picture("graphics/title_screen/pokemon_logo.png","graphics/title_screen/pokemon_logo.pal",maximumIndex:255));
        // Logo is native8bpp: retain the existing correctly imported logo/title components.
        Save("riders-clouds",Map("graphics/intro/scene_2/clouds_bg.png","graphics/intro/scene_2/clouds_bg_map.bin","graphics/intro/scene_2/clouds_bg.pal",512,256,false));
        Save("rider-brendan",Picture("graphics/intro/scene_2/brendan.png","graphics/intro/scene_2/player.pal"));
        Save("rider-may",Picture("graphics/intro/scene_2/may.png","graphics/intro/scene_2/player.pal"));
        Save("bicycle",Picture("graphics/intro/scene_2/bicycle.png","graphics/intro/scene_2/player.pal"));
        Save("flygon",Picture("graphics/intro/scene_2/flygon.png","graphics/intro/scene_2/player.pal"));
        foreach(string mon in new[]{"groudon","kyogre","rayquaza"})Save("intro-"+mon,Picture($"graphics/pokemon/{mon}/anim_front.png",$"graphics/pokemon/{mon}/normal.pal"));
        for(int i=1;i<=20;i++)
        {
            byte[] bytes=source.Bytes("graphics/text_window/"+i+".png");var indexed=PngCodec.ReadIndexed(bytes);int offset=8;Color[]? colors=null;
            while(offset+12<=bytes.Length)
            {
                int length=System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(offset,4));string type=System.Text.Encoding.ASCII.GetString(bytes,offset+4,4);
                if(type=="PLTE")colors=Enumerable.Range(0,length/3).Select(p=>new Color(MapImporter.Expand5(bytes[offset+8+p*3]>>3)/255f,MapImporter.Expand5(bytes[offset+9+p*3]>>3)/255f,MapImporter.Expand5(bytes[offset+10+p*3]>>3)/255f)).ToArray();offset+=length+12;
            }
            if(colors is null)throw new InvalidDataException("Missing native frame palette.");var image=Image.CreateEmpty(indexed.Width,indexed.Height,false,Image.Format.Rgba8);
            for(int y=0;y<indexed.Height;y++)for(int x=0;x<indexed.Width;x++)image.SetPixel(x,y,colors[indexed.Indices[y*indexed.Width+x]]);
            Save("native-frame-"+i,image,"Original frame PNG's own palette; source text_window.c frame contract");
        }
        }
        foreach(string hero in new[]{"brendan","may"})
        {
            if(originalHeroesOnly)
            {
                Save(hero+"-walk",Picture($"graphics/object_events/pics/people/{hero}/walking.png",$"graphics/object_events/palettes/{hero}.pal"));
                Save(hero+"-front",Picture($"graphics/trainers/front_pics/{hero}.png",$"graphics/trainers/palettes/{hero}.pal"));
                Save(hero+"-back",Picture($"graphics/trainers/back_pics/{hero}.png",$"graphics/trainers/palettes/{hero}.pal"));
                continue;
            }
            void Hero(string kind,string png,string pal,int frameHeight,int protectedRows)
            {
                using var original=Picture(png,pal);var image=(Image)original.Duplicate();int changed=0;
                for(int y=0;y<image.GetHeight();y++)for(int x=0;x<image.GetWidth();x++)
                {
                    var v=original.GetPixel(x,y);if(v.A==0||y%frameHeight<protectedRows)continue;
                    // Restrained clothing palette refinement. Faces, hair, cap, alpha and every frame remain original.
                    Color replacement=v;
                    if(v.R>.32f&&v.R>v.G*1.6f&&v.R>v.B*1.35f)replacement=new(Math.Min(1,v.R*1.06f+.02f),v.G*.92f,v.B*.93f,v.A);
                    else if(v.G>.19f&&v.G>v.R*1.25f&&v.G>v.B*1.1f)replacement=new(v.R*.94f,Math.Min(1,v.G*1.04f+.015f),Math.Min(1,v.B*1.04f),v.A);
                    else if(v.B>.15f&&v.B>v.R*1.25f&&v.R<.4f)replacement=new(v.R*.95f,v.G,Math.Min(1,v.B*1.09f+.008f),v.A);
                    if(replacement!=v){image.SetPixel(x,y,replacement);changed++;}
                }
                if(changed==0)throw new InvalidDataException("No reviewed clothing pixels changed: "+hero+kind);
                for(int y=0;y<image.GetHeight();y++)for(int x=0;x<image.GetWidth();x++)if(image.GetPixel(x,y).A!=original.GetPixel(x,y).A||y%frameHeight<protectedRows&&image.GetPixel(x,y)!=original.GetPixel(x,y))throw new InvalidDataException("Hero invariant violated.");
                Save(hero+"-"+kind,image,$"Native palette refinement;{changed} clothing pixels; original alpha/frame count; top{protectedRows} rows/frame unchanged; no AI asset");
            }
            Hero("walk",$"graphics/object_events/pics/people/{hero}/walking.png",$"graphics/object_events/palettes/{hero}.pal",32,22);
            Hero("front",$"graphics/trainers/front_pics/{hero}.png",$"graphics/trainers/palettes/{hero}.pal",64,35);
            Hero("back",$"graphics/trainers/back_pics/{hero}.png",$"graphics/trainers/palettes/{hero}.pal",64,35);
        }
        string manifest=Path.Combine(target,"manifest-final.json");if(File.Exists(manifest))throw new IOException("Preserve final asset manifest.");
        File.WriteAllText(manifest,JsonSerializer.Serialize(new{schema=1,sourceHashes=source.Sources,outputs=receipts,aiAssets="NONE: editable native indexed assets and palettes were sufficient",limits=originalHeroesOnly?"Original hero artwork restored without palette refinements; asset provenance, not trainer-sendout runtime certification":"Edition animated composition; exact native intro timings/OAM/scanline effects not certified"},new JsonSerializerOptions{WriteIndented=true}));
        GD.Print("STARTUP_ASSETS001 PASS "+receipts.Count+" outputs");
    }
}

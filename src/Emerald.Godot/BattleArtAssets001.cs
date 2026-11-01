using Godot;
using Emerald.Application;

/// <summary>Reproducible standalone environments. Never reads or changes Pokémon sprites.</summary>
public static class BattleArtAssets001
{
    private static readonly Color[] Palette = new[]
    {
        "123f49","18545a","24666a","337a70","43896e","599c70","70ae75","8ac17d","a3cf88","bddb96",
        "2b643e","397c43","4b9449","60a84e","77b956","90c663","a6d176","bddc8b","d4e59c",
        "57a9cf","75bfde","9cd5e8","c3e6ee","e4f3ef",
        "907c53","ad9665","c6ad78","d6bd87","e4cf9b","eee0b2","4b625e","6d8178","a1afa0","d1d7bc"
    }.Select(hex => new Color(hex)).ToArray();
    public static void Build(string sources)
    {
        string target = ProjectSettings.GlobalizePath("res://BattlePresentation001"); Directory.CreateDirectory(target);
        var background = Image.LoadFromFile(Path.Combine(sources, "background-source.png"));
        background.Resize(BattleLayout001.Width, BattleLayout001.Height, Image.Interpolation.Nearest);
        background = background.GetRegion(new(0, 0, BattleLayout001.Width, BattleLayout001.Commands.Y));
        Normalize(background); Save(background, target, "background.png");
        foreach (var (name, rect) in new[] { ("player", BattleLayout001.PlayerPlatform), ("opponent", BattleLayout001.OpponentPlatform) })
        {
            var image = Image.LoadFromFile(Path.Combine(sources, $"platform-{name}-source.png")); Normalize(image);
            image = image.GetRegion(image.GetUsedRect()); image.Resize(rect.Width, rect.Height, Image.Interpolation.Nearest);
            Save(image, target, $"platform-{name}.png");
        }
        Save(Frame(112, 38), target, "hud-frame.png");
        Save(Frame(BattleLayout001.Width, BattleLayout001.CommandHeight), target, "command-frame.png");
        System.IO.File.WriteAllText(Path.Combine(target,"sprites.json"),System.Text.Json.JsonSerializer.Serialize(DirAccess.GetFilesAt("res://Battle066").Where(f=>f.EndsWith(".png",StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToArray()));
        GD.Print("BATTLE_ART001_BUILT background/platforms/frames; no Pokemon extraction");
    }
    private static void Normalize(Image image)
    {
        image.Convert(Image.Format.Rgba8);
        for (int y = 0; y < image.GetHeight(); y++) for (int x = 0; x < image.GetWidth(); x++)
        {
            Color c = image.GetPixel(x, y);
            if (c.A < 0.5f) { image.SetPixel(x, y, Colors.Transparent); continue; }
            Color nearest = Palette.MinBy(p => (p.R-c.R)*(p.R-c.R)+(p.G-c.G)*(p.G-c.G)+(p.B-c.B)*(p.B-c.B));
            image.SetPixel(x, y, nearest);
        }
    }
    public static void BuildOriginalCards(string? output = null)
    {
        string target=output ?? ProjectSettings.GlobalizePath("res://BattlePresentation001");
        Directory.CreateDirectory(Path.Combine(target,"OriginalCards"));
        Save(OriginalCard(true),target,"OriginalCards/player-card.png");
        Save(OriginalCard(false),target,"OriginalCards/opponent-card.png");
        GD.Print("ORIGINAL_CARDS001_BUILT separate frames; no names, numbers or filled HP/EXP baked in");
    }
    private static Image OriginalCard(bool player)
    {
        int height=player?40:30,body=player?34:26;
        var image=Image.CreateEmpty(112,height,false,Image.Format.Rgba8);image.Fill(Colors.Transparent);
        image.FillRect(new(6,4,106,body),new Color("4c6557"));
        foreach(var (inset,hex) in new[]{(0,"243c2f"),(1,"7b8659"),(2,"b9c18c"),(3,"f8f8da")})
            for(int y=inset;y<body-inset;y++)
            {
                int edge=Math.Min(y-inset,body-inset-1-y);int cut=edge==0?3:edge==1?1:0;
                image.FillRect(new(inset+cut,y,108-2*(inset+cut),1),new Color(hex));
            }
        image.FillRect(new(29,13,17,9),new Color("425d4f"));
        TinyLegend(image,"HP",32,15,new Color("efa96c"));
        image.FillRect(new(46,14,62,7),new Color("344c42"));
        image.FillRect(new(47,15,60,5),new Color("d8dec0"));
        image.FillRect(new(48,16,58,4),new Color("7e8e7e"));
        if(player)
        {
            image.FillRect(new(5,32,103,8),new Color("536d61"));
            TinyLegend(image,"EXP",12,34,new Color("f0de5b"));
            image.FillRect(new(27,34,80,5),new Color("4b5962"));
            image.FillRect(new(28,35,78,3),new Color("bcc5a7"));
            for(int x=34;x<106;x+=8)image.FillRect(new(x,35,1,3),new Color("91a38e"));
        }
        return image;
    }
    private static void TinyLegend(Image image,string text,int x,int y,Color color)
    {
        var glyphs=new Dictionary<char,string[]>
        {
            ['H']=["101","101","111","101","101"],['P']=["110","101","110","100","100"],
            ['E']=["111","100","110","100","111"],['X']=["101","101","010","101","101"]
        };
        foreach(char c in text){var glyph=glyphs[c];for(int row=0;row<5;row++)for(int col=0;col<3;col++)if(glyph[row][col]=='1')image.SetPixel(x+col,y+row,color);x+=4;}
    }
    private static Image Frame(int width, int height)
    {
        var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8); image.Fill(Colors.Transparent);
        foreach (var (inset, hex) in new[] { (0,"16454b"), (1,"24606a"), (2,"63a880"), (3,"c3d19a"), (4,"faf3dc") })
            for (int y = inset; y < height-inset; y++)
            {
                int edge = Math.Min(y-inset, height-inset-1-y);
                int cut = edge<1?5:edge<2?3:edge<3?2:edge<4?1:0;
                image.FillRect(new(inset+cut, y, width-2*(inset+cut), 1), new Color(hex));
            }
        return image;
    }
    private static void Save(Image image, string directory, string name)
    {
        string path = Path.Combine(directory, name);
        if (System.IO.File.Exists(path)) throw new IOException("Preserve existing art output: " + path);
        if (image.SavePng(path) != Error.Ok) throw new IOException("Unable to save " + path);
        System.IO.File.WriteAllText(path + ".import", "[remap]\nimporter=\"texture\"\ntype=\"CompressedTexture2D\"\n[deps]\nsource_file=\"res://BattlePresentation001/" + name + "\"\n[params]\ncompress/mode=0\nmipmaps/generate=false\nprocess/fix_alpha_border=false\nprocess/premult_alpha=false\nprocess/size_limit=0\n");
    }
}

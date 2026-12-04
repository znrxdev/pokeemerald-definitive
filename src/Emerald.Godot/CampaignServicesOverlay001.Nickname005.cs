using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class CampaignServicesOverlay001
{
    private const string NicknameRoot005="res://NicknameOriginal005/";
    private JsonDocument? _nicknamePalette005;
    private JsonDocument? _nicknameText005;
    private readonly Dictionary<string,Texture2D> _nicknameTextures005=[];
    private readonly List<ImageTexture> _staticPartyIcons = [];
    private PokemonNicknameView005? _nicknameView005;
    private SourceActorDefinition? _waldaDad005;
    private Texture2D? _waldaDadTexture005;

    private Texture2D NicknameTexture005(string name)
    {
        if (_nicknameTextures005.TryGetValue(name, out var texture)) return texture;
        if (name.StartsWith("icon-", StringComparison.Ordinal) && ushort.TryParse(name[5..], out var species))
            texture = SpeciesPortraitTexture.TryLoad(SourceEvolutionResources105.IconResource((SpeciesId)species))
                ?? CreateStaticPartyIcon((SpeciesId)species);
        else
            texture = GD.Load<Texture2D>(NicknameRoot005 + name + ".png")
                ?? throw new InvalidDataException("Original nickname art is absent: " + name);
        _nicknameTextures005.Add(name, texture);
        return texture;
    }

    private Texture2D CreateStaticPartyIcon(SpeciesId species)
    {
        const int size = 32;
        using var strip = Image.CreateEmpty(size, size * 2, false, Image.Format.Rgba8);
        if (SpeciesPortraitTexture.Find(species, null, false) is { } portrait)
        {
            using var image = portrait.GetImage();
            image.Convert(Image.Format.Rgba8);
            image.Resize(size, size, Image.Interpolation.Nearest);
            var source = new Rect2I(0, 0, size, size);
            strip.BlitRect(image, source, Vector2I.Zero);
            strip.BlitRect(image, source, new(0, size));
        }
        var texture = ImageTexture.CreateFromImage(strip);
        _staticPartyIcons.Add(texture);
        return texture;
    }

    private Color NicknameColor005(int index,string table="Keyboard")
    {
        var row=_nicknamePalette005!.RootElement.GetProperty(table)[index];
        return new(row[0].GetInt32()/255f,row[1].GetInt32()/255f,row[2].GetInt32()/255f);
    }

    private bool DrawSourceNickname005(PokemonNicknameView005? nickname)
    {
        if(nickname is not {} view)return false;
        _nicknamePalette005??=JsonDocument.Parse(Godot.FileAccess.GetFileAsString(NicknameRoot005+"palette.json"));
        bool keyboard = view.WaldaPhrase || view.BoxName;
        var background = NicknameTexture005("keyboard-"+new[]{"upper","lower","symbols"}[view.Page]);
        if(keyboard)DrawTexture(background,Vector2.Zero);
        else
        {
            DrawTextureRectRegion(background,new(0,0,240,72),new(0,0,240,72));
            for(int y=72;y<160;y+=8)DrawTextureRectRegion(background,new(0,y,240,8),new(0,16,240,8));
        }
        var foreground=NicknameColor005(2);var shadow=NicknameColor005(3);
        if (view.WaldaPhrase)
        {
            DrawRect(new(64,32,136,32),NicknameColor005(1));
            _source.Text(this,"Tell him the words.",72,33,"normal",foreground,shadow);
            _waldaDad005 ??= new SourceActorCatalog(Godot.FileAccess.GetFileAsString("res://ActorsWalda005/catalog.json"))
                .Find("OBJ_EVENT_GFX_MAN_1") ?? throw new InvalidDataException("Original Walda actor is missing.");
            _waldaDadTexture005 ??= GD.Load<Texture2D>(_waldaDad005.Texture);
            var frame = SourceActorCatalog.Pose(_waldaDad005, Facing.Down, true, (int)_sourceTicks);
            int width = _waldaDad005.Width, height = _waldaDad005.Height;
            DrawObjRegion005(_waldaDadTexture005,new(56-width/2,37-height/2,width,height),new(frame.Frame*width,0,width,height));
        }
        else if(view.BoxName)
        {
            DrawRect(new(64,32,136,32),NicknameColor005(1));
            _source.Text(this,"BOX NAME?",72,33,"normal",foreground,shadow);
            DrawObjTexture005(StorageTexture005(_sourceTicks/2%2==0?"box-naming-off":"box-naming-on"),new(48,29));
        }
        else
        {
            DrawRect(new(0,0,240,16),NicknameColor005(15,"Banner"));
            _source.Text(this,"POKéMON NICKNAME",8,1,"normal",NicknameColor005(1,"Banner"),NicknameColor005(2,"Banner"));
            string speciesFont=_source.Measure(view.SpeciesName)>64?"narrow":"normal";
            _source.Text(this,view.SpeciesName,72,33,speciesFont,foreground,shadow);
            _source.Text(this,"'s nickname?",72+_source.Measure(view.SpeciesName,speciesFont),33,"normal",foreground,shadow);
            int frame=(int)(_sourceTicks/8%2);
            DrawObjRegion005(NicknameTexture005("icon-"+(int)view.Species),new(40,24,32,32),new(0,frame*32,32,32));
        }
        int baseX=view.WaldaPhrase?77:view.BoxName?94:78;
        DrawObjTexture005(NicknameTexture005("input_arrow"),new(baseX-9,52));
        for(int i=0;i<(view.WaldaPhrase?WaldaWallpaper005.PhraseLength:view.BoxName?8:12);i++)
        {
            DrawObjTexture005(NicknameTexture005("underscore"),new(baseX-1+i*8,56));
            if(i<view.Text.Length)_source.Text(this,view.Text[i].ToString(),baseX+i*8,49,"normal",foreground,shadow);
        }
        if(view.Gender!=BattleDisplayGender001.Genderless)
        {
            _source.Text(this,view.Gender==BattleDisplayGender001.Male?"♂":"♀",176,49,"normal",
                NicknameColor005(view.Gender==BattleDisplayGender001.Male?9:5),NicknameColor005(view.Gender==BattleDisplayGender001.Male?8:4));
        }
        if(!keyboard)
        {
            _source.Window(this,new(24,88,192,48),WindowFrame);
            Text("Type a nickname",38,93,165);
            Text("Enter: confirm   Esc: cancel",38,107,165);
            Text("Backspace: delete",38,121,165);
            return true;
        }
        _nicknameText005??=JsonDocument.Parse(Godot.FileAccess.GetFileAsString(NicknameRoot005+"keyboard-text.json"));
        int columns=PokemonNicknameEditor005.Columns[view.Page].Length;
        if(view.Column<columns)
        {
            int x=30+PokemonNicknameEditor005.Columns[view.Page][view.Column],y=80+view.Row*16;
            DrawObjRegion005(NicknameTexture005("cursor"),new(x,y,16,16),new(0,0,16,16));
        }
        for(int row=0;row<4;row++)foreach(var glyph in _nicknameText005.RootElement[view.Page][row].EnumerateArray())
        {
            _source.Glyph(this,glyph.GetProperty("Glyph").GetInt32(),24+glyph.GetProperty("X").GetInt32(),81+row*16,
                "normal",NicknameColor005(1),NicknameColor005(2));
        }
        DrawObjTexture005(NicknameTexture005("page_swap_frame"),new(184,72));
        DrawObjTexture005(NicknameTexture005("page_swap_button-"+view.Page),new(188,75));
        string next=new[]{"lower","others","upper"}[view.Page];
        DrawObjRegion005(NicknameTexture005("page_swap_"+next),new(192,80,24,8),new(0,0,24,8));
        DrawObjTexture005(NicknameTexture005("back_button"),new(184,104));
        DrawObjTexture005(NicknameTexture005("ok_button"),new(184,128));
        return true;
    }
}

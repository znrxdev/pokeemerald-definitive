using Godot;
using Emerald.Application;
using Emerald.Core;

/// <summary>The existing battle view, driven exclusively by Application snapshots.</summary>
public partial class BattleOverlay066 : Control
{
    private sealed record SpriteSource(Texture2D Texture, BattleRect Ink);
    private CampaignBattleSnapshot? _snapshot;
    private SourceBitmapFont066 _font = null!;
    private Texture2D _background = null!, _playerGround = null!, _opponentGround = null!, _hud = null!, _commands = null!;
    private readonly Dictionary<(SpeciesId Species, bool Player), SpriteSource> _sprites = [];
    public bool ShowSafeAreas { get; set; }
    private readonly List<object> _geometry = [];
    public IReadOnlyList<object> Geometry => _geometry;
    private static Rect2 Rect(BattleRect r) => new(r.X, r.Y, r.Width, r.Height);
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.Nearest; ClipContents = false;
        Size = new(BattleLayout001.Width, BattleLayout001.Height); _font = new();
        _background = GD.Load<Texture2D>("res://BattlePresentation001/background.png");
        _playerGround = GD.Load<Texture2D>("res://BattlePresentation001/platform-player.png");
        _opponentGround = GD.Load<Texture2D>("res://BattlePresentation001/platform-opponent.png");
        _hud = GD.Load<Texture2D>("res://BattlePresentation001/hud-frame.png");
        _commands = GD.Load<Texture2D>("res://BattlePresentation001/command-frame.png");
        foreach (string file in System.Text.Json.JsonSerializer.Deserialize<string[]>(Godot.FileAccess.GetFileAsString("res://BattlePresentation001/sprites.json"))!)
        {
            bool player = file.EndsWith("-back.png", StringComparison.Ordinal);
            if (!player && !file.EndsWith("-front.png", StringComparison.Ordinal)) continue;
            string key = file[..file.LastIndexOf('-')];
            if (!Enum.TryParse<SpeciesId>(key, true, out var id)) throw new InvalidDataException("Unknown original sprite file " + file);
            var texture = GD.Load<Texture2D>("res://Battle066/" + file); var ink = texture.GetImage().GetUsedRect();
            _sprites.Add((id, player), new(texture, new(ink.Position.X, ink.Position.Y, ink.Size.X, ink.Size.Y)));
        }
    }
    public void Present(CampaignBattleSnapshot? snapshot) { _snapshot = snapshot; Visible = snapshot is not null; QueueRedraw(); }
    private void Text(string text, int x, int y, int width)
    {
        string shown=BattleLayout001.Fit(text,width,_font.Measure);_font.Draw(this,shown,x,y);
        _geometry.Add(new{kind="text",text,shown,x,y,budget=width,measured=_font.Measure(shown),withinScreen=x>=0&&x+_font.Measure(shown)<=BattleLayout001.Width&&y>=0&&y+16<=BattleLayout001.Height});
    }
    private void Cursor(int x, int y) => DrawColoredPolygon([new Vector2(x,y+4),new(x+4,y+8),new(x,y+12)],new Color("16454b"));
    public override void _Draw()
    {
        if (_snapshot is not { } s || _font is null) return;
        _geometry.Clear(); DrawTexture(_background, Vector2.Zero);
        DrawTexture(_opponentGround,new(BattleLayout001.OpponentPlatform.X,BattleLayout001.OpponentPlatform.Y));
        DrawTexture(_playerGround,new(BattleLayout001.PlayerPlatform.X,BattleLayout001.PlayerPlatform.Y));
        if(s.Opponent is {} opponent)Battler(opponent,false);
        if(s.Player is {} player)Battler(player,true);
        Hud(BattleLayout001.OpponentHud,s.OpponentName??DisplayName(s.Opponent),s.OpponentLevel,s.OpponentHp,s.OpponentMaxHp,s.OpponentStatus,false);
        Hud(BattleLayout001.PlayerHud,s.PlayerName??DisplayName(s.Player),s.PlayerLevel,s.PlayerHp,s.PlayerMaxHp,s.PlayerStatus,true);
        DrawTexture(_commands,new(BattleLayout001.Commands.X,BattleLayout001.Commands.Y));Menu(s);
        if(ShowSafeAreas)foreach(var area in new[]{BattleLayout001.PlayerArea,BattleLayout001.OpponentArea,BattleLayout001.PlayerHud,BattleLayout001.OpponentHud,BattleLayout001.Commands})
            DrawRect(Rect(area),new Color(1,0,1,0.8f),false,1);
    }
    private static string DisplayName(SpeciesId? id)=>id is {} species?SpeciesCatalog.Get(species).Name:"";
    private void Battler(SpeciesId species,bool player)
    {
        if(!_sprites.TryGetValue((species,player),out var source))throw new NotSupportedException("Original sprite unavailable for "+species);
        var placed=BattleLayout001.Place(source.Ink,player);
        int drawnHeight=player?Math.Clamp(BattleLayout001.Commands.Y-placed.DrawY,0,source.Texture.GetHeight()):source.Texture.GetHeight();
        DrawTextureRectRegion(source.Texture,new(placed.DrawX,placed.DrawY,source.Texture.GetWidth(),drawnHeight),new(0,0,source.Texture.GetWidth(),drawnHeight));
        _geometry.Add(new{kind="battler",species,player,originalInk=source.Ink,placement=placed,
            withinSafeArea=(player?BattleLayout001.PlayerArea:BattleLayout001.OpponentArea).Contains(placed.Visible),
            intersectsCommands=placed.Visible.Intersects(BattleLayout001.Commands),nativeScale=1,
            intentionalForegroundOcclusion=placed.HiddenBottomPixels,drawnSourceHeight=drawnHeight});
    }
    private void Hud(BattleRect rect,string name,byte level,ushort hp,ushort maximum,PrimaryStatusCondition status,bool player)
    {
        DrawTexture(_hud,new(rect.X,rect.Y));
        string badge=status switch{PrimaryStatusCondition.Burn=>"BRN",PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison=>"PSN",PrimaryStatusCondition.Paralysis=>"PAR",PrimaryStatusCondition.Sleep=>"SLP",PrimaryStatusCondition.Freeze=>"FRZ",_=>""};
        int nameWidth=rect.Width-12-(badge.Length==0?0:23);
        string shownName=BattleLayout001.Fit(name,nameWidth,_font.Measure);Text(shownName,rect.X+6,rect.Y,nameWidth);
        if(badge.Length>0){DrawRect(new(rect.Right-25,rect.Y+4,20,10),new Color("e2c59a"));Text(badge,rect.Right-24,rect.Y,19);}
        Text("Lv"+level,rect.X+7,rect.Y+13,32);
        string numbers=hp+"/"+maximum;Text(numbers,rect.Right-7-_font.Measure(numbers),rect.Y+13,63);
        DrawRect(new(rect.X+6,rect.Y+29,rect.Width-12,6),new Color("284e4c"));
        DrawRect(new(rect.X+7,rect.Y+30,rect.Width-14,4),new Color("829883"));
        int pixels=BattleLayout001.HpFill(hp,maximum,rect.Width-14);
        Color color=hp*2>maximum?new("4fbc79"):hp*5>maximum?new("e2bd4b"):new("db665a");
        if(pixels>0)DrawRect(new(rect.X+7,rect.Y+30,pixels,4),color);
        _geometry.Add(new{kind="hud",player,rect,name,shownName,nameWidth,measuredName=_font.Measure(shownName),level,hp,maximum,hpFillPixels=pixels,innerHpWidth=rect.Width-14,status,badge});
    }
    private void Menu(CampaignBattleSnapshot s)
    {
        int y=BattleLayout001.Commands.Y;
        if(s.Choices is {} choices)
        {
            for(int i=0;i<choices.Count;i++){int x=17+i%2*112,top=y+1+i/2*16;Text(choices[i],x,top,104);if(s.ChoiceSelection==i)Cursor(x-7,top);}
        }
        else if(s.Phase=="Actions")
        {
            string[] actions=["FIGHT","BAG","POKéMON","RUN"];
            for(int i=0;i<actions.Length;i++){int x=24+i%2*110,top=y+1+i/2*16;Text(actions[i],x,top,97);if(s.ActionSelection==i)Cursor(x-9,top);}
        }
        else if(s.Phase=="Moves")
        {
            DrawRect(new(179,y+6,1,30),new Color("b4c79f"));
            for(int i=0;i<s.Moves.Count;i++){int x=15+i%2*86,top=y+1+i/2*16;Text(s.Moves[i].Name,x,top,77);if(s.MoveSelection==i)Cursor(x-6,top);}
            if(s.MoveSelection>=0&&s.MoveSelection<s.Moves.Count)
            {var selected=s.Moves[s.MoveSelection];Text($"PP {selected.Pp}/{selected.MaxPp}",184,y+1,49);Text(selected.Type?.ToString().ToUpperInvariant()??"",184,y+17,49);}
        }
        else
        {
            string message=s.Message;
            if(s.Phase=="Result")message=s.Outcome switch{"Won"=>"You won!","Lost"=>"Your POKéMON fainted!",_=>message};
            var lines=Wrap(message,216).Take(2).ToArray();for(int i=0;i<lines.Length;i++)Text(lines[i],12,y+1+i*16,216);
        }
    }
    private IEnumerable<string> Wrap(string text,int maximum)
    {
        string line="";
        foreach(string word in text.Replace('\n',' ').Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            if(_font.Measure(line.Length==0?word:line+" "+word)>maximum&&line.Length!=0){yield return line;line="";}
            line=line.Length==0?word:line+" "+word;
        }
        if(line.Length>0)yield return line;
    }
}

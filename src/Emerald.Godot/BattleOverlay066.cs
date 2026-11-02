using Godot;
using Emerald.Application;
using Emerald.Core;

/// <summary>The existing battle view, driven exclusively by Application snapshots.</summary>
public partial class BattleOverlay066 : Control
{
    private sealed record SpriteSource(Texture2D Texture, BattleRect Ink);
    private CampaignBattleSnapshot? _snapshot;
    private SourceBitmapFont066 _font = null!;
    private BattleCardFont001 _cardFont = null!;
    private Texture2D _background = null!, _playerGround = null!, _opponentGround = null!, _hud = null!, _opponentHud = null!, _commands = null!;
    private readonly Dictionary<(SpeciesId Species, bool Player), SpriteSource> _sprites = [];
    public bool ShowSafeAreas { get; set; }
    public BattleVisualSample003? Visual003 {get;set;}
    public Texture2D? WorldBefore003 {get;set;}
    private readonly List<object> _geometry = [];
    public IReadOnlyList<object> Geometry => _geometry;
    private static Rect2 Rect(BattleRect r) => new(r.X, r.Y, r.Width, r.Height);
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.Nearest; ClipContents = false;
        Size = new(BattleLayout001.Width, BattleLayout001.Height); _font = new(); _cardFont = new();
        _background = GD.Load<Texture2D>("res://BattlePresentation001/background.png");
        _playerGround = GD.Load<Texture2D>("res://BattlePresentation001/platform-player.png");
        _opponentGround = GD.Load<Texture2D>("res://BattlePresentation001/platform-opponent.png");
        _hud = GD.Load<Texture2D>("res://BattlePresentation001/OriginalCards/player-card.png");
        _opponentHud = GD.Load<Texture2D>("res://BattlePresentation001/OriginalCards/opponent-card.png");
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
    private void Text(string text, int x, int y, int width,bool light=false)
    {
        string shown=BattleLayout001.Fit(text,width,_font.Measure);_font.Draw(this,shown,x,y,light:light);
        _geometry.Add(new{kind="text",text,shown,x,y,budget=width,measured=_font.Measure(shown),withinScreen=x>=0&&x+_font.Measure(shown)<=BattleLayout001.Width&&y>=0&&y+16<=BattleLayout001.Height});
    }
    private void Cursor(int x, int y) => DrawColoredPolygon([new Vector2(x,y+4),new(x+4,y+8),new(x,y+12)],new Color("16454b"));
    private void CardText(string text,int x,int y,int width)
    {
        string shown=BattleLayout001.Fit(text,width,_cardFont.Measure);_cardFont.Draw(this,shown,x,y);
        _geometry.Add(new{kind="text",text,shown,x,y,budget=width,measured=_cardFont.Measure(shown),font="card-native-4x7-plus-shadow",withinScreen=x>=0&&x+_cardFont.Measure(shown)<=BattleLayout001.Width&&y>=0&&y+8<=BattleLayout001.Height});
    }
    public override void _Draw()
    {
        if (_snapshot is not { } s || _font is null) return;
        _geometry.Clear();
        if(Visual003?.Event?.Kind==BattleVisualKind003.Transition){DrawTransition003(Visual003);return;}
        DrawTexture(_background, Vector2.Zero);
        DrawTexture(_opponentGround,new(BattleLayout001.OpponentPlatform.X,BattleLayout001.OpponentPlatform.Y));
        DrawTexture(_playerGround,new(BattleLayout001.PlayerPlatform.X,BattleLayout001.PlayerPlatform.Y));
        bool revealPlayer=Visual003 is null||Visual003.PlayerVisible||Visual003.Event is{Actor:0,Kind:BattleVisualKind003.SendOut or BattleVisualKind003.Faint};
        bool revealOpponent=Visual003 is null||Visual003.OpponentVisible||Visual003.Event is{Actor:1,Kind:BattleVisualKind003.SendOut or BattleVisualKind003.Faint};
        if(s.Opponent is {} opponent&&revealOpponent)Battler(opponent,false);
        if(s.Player is {} player&&revealPlayer)Battler(player,true);
        DrawBattleEffects003();
        bool showOpponentHud=Visual003 is null||Visual003.OpponentVisible||Visual003.Event is{Actor:1,Kind:BattleVisualKind003.SendOut}&&Visual003.Tick>=35;
        bool showPlayerHud=Visual003 is null||Visual003.PlayerVisible||Visual003.Event is{Actor:0,Kind:BattleVisualKind003.SendOut}&&Visual003.Tick>=35;
        if(showOpponentHud)Hud(BattleLayout001.OpponentHud,s.OpponentName??DisplayName(s.Opponent),s.OpponentLevel,s.OpponentHp,s.OpponentMaxHp,s.OpponentStatus,false,s.OpponentGender,null);
        if(showPlayerHud)Hud(BattleLayout001.PlayerHud,s.PlayerName??DisplayName(s.Player),s.PlayerLevel,s.PlayerHp,s.PlayerMaxHp,s.PlayerStatus,true,s.PlayerGender,s.PlayerExperience);
        DrawTexture(_commands,new(BattleLayout001.Commands.X,BattleLayout001.Commands.Y));Menu(s);
        if(Visual003?.Event?.Kind==BattleVisualKind003.Return)DrawRect(new(0,0,240,160),new Color(0,0,0,(float)Visual003.Tick/Visual003.Event.Duration));
        if(ShowSafeAreas)foreach(var area in new[]{BattleLayout001.PlayerArea,BattleLayout001.OpponentArea,BattleLayout001.PlayerHud,BattleLayout001.OpponentHud,BattleLayout001.Commands})
            DrawRect(Rect(area),new Color(1,0,1,0.8f),false,1);
    }
    private static string DisplayName(SpeciesId? id)=>id is {} species?SpeciesCatalog.Get(species).Name:"";
    private void Battler(SpeciesId species,bool player)
    {
        if(!_sprites.TryGetValue((species,player),out var source))throw new NotSupportedException("Original sprite unavailable for "+species);
        var placed=BattleLayout001.Place(source.Ink,player);
        int drawnHeight=player?Math.Clamp(BattleLayout001.Commands.Y-placed.DrawY,0,source.Texture.GetHeight()):source.Texture.GetHeight();
        var visual=BattlerTransform003(player?0:1);int crop=(int)Math.Clamp(drawnHeight*visual.Crop,0,drawnHeight);
        var position=new Vector2(placed.DrawX,placed.DrawY)+visual.Offset;
        var size=new Vector2(source.Texture.GetWidth(),crop)*visual.Scale;
        position+=new Vector2(source.Texture.GetWidth()*(1-visual.Scale)/2,drawnHeight*(1-visual.Scale));
        if(crop>0&&visual.Scale>0)DrawTextureRectRegion(source.Texture,new(position,size),new(0,0,source.Texture.GetWidth(),crop),new Color(1,1,1,visual.Alpha));
        _geometry.Add(new{kind="battler",species,player,originalInk=source.Ink,placement=placed,
            withinSafeArea=(player?BattleLayout001.PlayerArea:BattleLayout001.OpponentArea).Contains(placed.Visible),
            intersectsCommands=placed.Visible.Intersects(BattleLayout001.Commands),nativeScale=1,
            intentionalForegroundOcclusion=placed.HiddenBottomPixels,drawnSourceHeight=drawnHeight});
    }
    private void Hud(BattleRect rect,string name,byte level,ushort hp,ushort maximum,PrimaryStatusCondition status,bool player,BattleDisplayGender001? gender,BattleExperienceView001? experience)
    {
        DrawTexture(player?_hud:_opponentHud,new(rect.X,rect.Y));
        string badge=status switch{PrimaryStatusCondition.Burn=>"BRN",PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison=>"PSN",PrimaryStatusCondition.Paralysis=>"PAR",PrimaryStatusCondition.Sleep=>"SLP",PrimaryStatusCondition.Freeze=>"FRZ",_=>""};
        string levelText="Lv"+level;
        int levelX=rect.Right-8-_cardFont.Measure(levelText);
        int nameX=rect.X+9,genderWidth=gender is null or BattleDisplayGender001.Genderless?0:9;
        int nameWidth=levelX-nameX-3-genderWidth;
        string shownName=BattleLayout001.Fit(name.ToUpperInvariant(),nameWidth,_cardFont.Measure);
        CardText(shownName,nameX,rect.Y+5,nameWidth);CardText(levelText,levelX,rect.Y+5,_cardFont.Measure(levelText));
        if(genderWidth>0)DrawGender(gender!.Value,nameX+_cardFont.Measure(shownName)+2,rect.Y+5);
        if(badge.Length>0){DrawRect(new(rect.X+7,rect.Y+16,19,9),new Color("ded2aa"));CardText(badge,rect.X+8,rect.Y+17,18);}
        int pixels=BattleLayout001.HpFill(hp,maximum,BattleLayout001.HpInnerWidth);
        Color fill=hp*2>maximum?new("58c878"):hp*5>maximum?new("e8c848"):new("e86b58");
        if(pixels>0)
        {
            DrawRect(new(rect.X+48,rect.Y+16,pixels,4),fill);
            DrawRect(new(rect.X+48,rect.Y+16,pixels,1),fill.Lightened(0.25f));
            DrawRect(new(rect.X+48,rect.Y+19,pixels,1),fill.Darkened(0.25f));
        }
        int expPixels=0;
        if(player)
        {
            string numbers=hp+"/"+maximum;CardText(numbers,rect.Right-8-_cardFont.Measure(numbers),rect.Y+22,_cardFont.Measure(numbers));
            expPixels=BattleLayout001.ExperienceFill(experience,BattleLayout001.ExperienceInnerWidth);
            if(expPixels>0)
            {
                DrawRect(new(rect.X+28,rect.Y+35,expPixels,3),new Color("36b5e5"));
                DrawRect(new(rect.X+28,rect.Y+35,expPixels,1),new Color("70e0f5"));
                DrawRect(new(rect.X+28,rect.Y+37,expPixels,1),new Color("2385c6"));
            }
        }
        _geometry.Add(new{kind="hud",player,rect,name,shownName,nameWidth,measuredName=_cardFont.Measure(shownName),level,hp,maximum,hpFillPixels=pixels,innerHpWidth=BattleLayout001.HpInnerWidth,status,badge,gender,experience,expFillPixels=expPixels,innerExpWidth=BattleLayout001.ExperienceInnerWidth,levelX,nameX,hpRail=new BattleRect(rect.X+48,rect.Y+16,58,4),expRail=player?new BattleRect(rect.X+28,rect.Y+35,78,3):(BattleRect?)null});
    }
    private void DrawGender(BattleDisplayGender001 gender,int x,int y)
    {
        string[] glyph=gender==BattleDisplayGender001.Male?["0000111","0000011","0110101","1001000","1001000","0110000","0000000"]:["0111000","1000100","1000100","0111000","0010000","0111000","0010000"];
        Color color=gender==BattleDisplayGender001.Male?new("409cbd"):new("d87091");
        for(int row=0;row<glyph.Length;row++)for(int col=0;col<glyph[row].Length;col++)if(glyph[row][col]=='1')DrawRect(new(x+col,y+row,1,1),color);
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
            // Original arrangement: message window left, one 2x2 action window right.
            var prompt=BattleLayout001.ActionPrompt;var options=BattleLayout001.ActionMenu;
            DrawRect(Rect(prompt),new Color("484858"));DrawRect(new(prompt.X+1,prompt.Y+1,prompt.Width-2,prompt.Height-2),new Color("c86060"));
            DrawRect(new(prompt.X+3,prompt.Y+3,prompt.Width-6,prompt.Height-6),new Color("306870"));
            DrawRect(Rect(options),new Color("484058"));DrawRect(new(options.X+2,options.Y+2,options.Width-4,options.Height-4),new Color("a8a8b8"));
            DrawRect(new(options.X+4,options.Y+4,options.Width-8,options.Height-8),new Color("f8f8f8"));
            string name=(s.PlayerName??DisplayName(s.Player)).ToUpperInvariant();name=BattleLayout001.Fit(name,106-_font.Measure(" do?"),_font.Measure);
            Text("What will",8,y+5,106,light:true);Text(name+" do?",8,y+21,106,light:true);
            string[] actions=["FIGHT","BAG","POKéMON","RUN"];
            for(int i=0;i<actions.Length;i++)
            {
                var cell=BattleLayout001.ActionLabel(i);Text(actions[i],cell.X,cell.Y,cell.Width);
                if(s.ActionSelection==i)Cursor(cell.X-8,cell.Y);
                _geometry.Add(new{kind="action",index=i,label=actions[i],cell,selected=s.ActionSelection==i,withinActionWindow=options.Contains(cell)});
            }
            _geometry.Add(new{kind="actionWindows",prompt,options,sourceArrangement="message-left/actions-right-two-by-two",dynamicPlayerName=name});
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

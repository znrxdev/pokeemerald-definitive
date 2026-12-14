using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class BattleOverlay066
{
    private readonly NativePaletteCache008 _starterPalette008=new();
    private readonly Dictionary<string,Texture2D> _starterTextures008=[];
    private SourceMenuArt001? _starterFont008;
    private NativeWindow001? _starterWindow008;
    private JsonDocument? _starterText008;
    private long _starterClock008,_starterBallEpoch008;
    private int _starterReveal008=16,_starterSelected008=-1;
    private string? _starterPhase008;
    private SourcePaletteFade005? _starterEntry008;
    public bool StarterBusy008=>_starterEntry008 is not null||_snapshot?.Phase=="ConfirmStarter"&&_starterReveal008<16;
    public StarterRenderFrame008? StarterFrame008=>_snapshot?.Phase is "SelectingStarter" or "ConfirmStarter"
        ?new(_snapshot.Phase,_snapshot.StarterSelection,_starterReveal008,_starterClock008,_starterClock008-_starterBallEpoch008,StarterBusy008,
            _starterEntry008?.Background??0,_starterEntry008?.Sprites??0):null;
    public StarterRenderFrame008? LastStarterRender008 {get;private set;}
    public override void _PhysicsProcess(double delta)
    {
        _messageClock008++;
        if(Visual003?.Event?.RequiresConfirmation==true || _snapshot?.Phase is "Message" or "Result")QueueRedraw();
        if(_snapshot?.Phase is not("SelectingStarter" or "ConfirmStarter"))return;
        _starterClock008++;
        if(_starterEntry008 is {} fade){fade.Tick();if(!fade.Active)_starterEntry008=null;}
        if(_starterReveal008<16)_starterReveal008++;
        QueueRedraw();
    }
    private void ObserveStarter008(CampaignBattleSnapshot? view)
    {
        if(view?.Phase is not("SelectingStarter" or "ConfirmStarter"))
        {
            if(_starterPhase008 is not null)_starterPalette008.Clear();
            _starterEntry008=null;_starterPhase008=null;_starterSelected008=-1;return;
        }
        if(_starterPhase008 is null)_starterEntry008=new(16,0);
        if(_starterSelected008!=view.StarterSelection)
        {_starterSelected008=view.StarterSelection;_starterBallEpoch008=_starterClock008;}
        if(view.Phase=="ConfirmStarter"&&_starterPhase008!="ConfirmStarter")_starterReveal008=0;
        _starterPhase008=view.Phase;
    }
    private Texture2D StarterTexture008(string name)
    {
        if(!_starterTextures008.TryGetValue(name,out var texture))
            _starterTextures008[name]=texture=GD.Load<Texture2D>("res://StarterOriginal008/"+name+".png")
                ??throw new InvalidDataException("Original starter artwork unavailable: "+name);
        return texture;
    }
    private void StarterText008(string text,int x,int y,string font="normal",bool white=false)
    {
        _starterFont008!.Text(this,text,x,y,font,white?new Color("ffffff"):new Color("525252"),
            white?new Color("cecece"):new Color("d6d6d6"));
    }
    private bool DrawStarter008(CampaignBattleSnapshot view)
    {
        if(view.Phase is not("SelectingStarter" or "ConfirmStarter"))return false;
        _starterFont008??=new();_starterWindow008??=new();
        _starterText008??=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://StarterOriginal008/text.json"));
        var text=_starterText008.RootElement;
        var background=StarterTexture008("background");
        base.DrawTexture(PaletteTexture005(background),Vector2.Zero);
        var authored = view.PokemonSelection;
        int count = authored?.Candidates.Count ?? 3;
        int Slot(int candidate) => count switch
        {
            1 => 1,
            2 => candidate * 2,
            _ => candidate
        };
        int selected = Slot(view.StarterSelection);
        Rect2? labelArea=null;
        if(view.Phase=="SelectingStarter")
        {
            (int X,int Y)[] labels=[(0,72),(128,80),(64,32)];
            var label=labels[selected];int left=Math.Max(0,label.X-4),right=Math.Min(240,label.X+108);
            var area=new Rect2(left,label.Y,right-left,32);
            labelArea=area;
            base.DrawTextureRectRegion(_starterPalette008.Texture(PaletteTexture005(background),7),area,area);
        }
        var balls=PaletteTexture005(StarterTexture008("pokeball_selection"),true);
        for (int candidate = 0; candidate < count; candidate++)
        {
            int slot = Slot(candidate);
            var point = SourceStarterVisual008.Ball(slot);
            int frame = slot == selected ? SourceStarterVisual008.BallFrame(_starterClock008 - _starterBallEpoch008) : 0;
            DrawStarterSprite008(balls,new(point.X-16,point.Y-16,32,32),new(0,frame*32,32,32),labelArea);
        }
        var hand=SourceStarterVisual008.Hand(selected,_starterClock008);
        DrawStarterSprite008(balls,new(hand.X-16,hand.Y-16,32,32),new(0,96,32,32),labelArea);
        if(labelArea is not null)
        {
            (int X,int Y)[] labels=[(0,72),(128,80),(64,32)];var label=labels[selected];
            string category = authored is null ? text.GetProperty("Categories")[selected].GetString()! :
                $"Lv. {authored.Candidate.Level}";
            string name = authored is null ? text.GetProperty("Names")[selected].GetString()! :
                SpeciesCatalog.Get((SpeciesId)authored.Candidate.Species).Name;
            StarterText008(category,label.X+(104-_starterFont008.Measure(category,"narrow"))/2,label.Y+1,"narrow",true);
            StarterText008(name,label.X+(104-_starterFont008.Measure(name))/2,label.Y+17,white:true);
        }
        if(view.Phase=="ConfirmStarter")
        {
            var reveal=SourceStarterVisual008.Reveal(selected,_starterReveal008);
            SpeciesId[] original = [SpeciesId.Treecko, SpeciesId.Torchic, SpeciesId.Mudkip];
            SpeciesId species = authored is null ? original[view.StarterSelection] : (SpeciesId)authored.Candidate.Species;
            var circle=PaletteTexture005(StarterTexture008("starter_circle"),true);
            var circleSize=circle.GetSize()*reveal.CircleScale/256f;
            base.DrawTextureRect(circle,new(new Vector2(reveal.X,reveal.Y)-circleSize/2,circleSize),false);
            if (SpriteFor(species, false) is { } sprite)
            {
                var mon=PaletteTexture005(sprite.Texture,true);
                var monSize=mon.GetSize()*reveal.MonScale/256f;
                base.DrawTextureRect(mon,new(new Vector2(reveal.X,reveal.Y)-monSize/2,monSize),false);
            }
        }
        _starterWindow008.Draw(this,new(16,112,208,48),CaptureWindowFrame006);
        bool confirming = view.Phase == "ConfirmStarter" && !StarterBusy008;
        string message = authored is null
            ? text.GetProperty(confirming ? "gText_ConfirmStarterChoice" : "gText_BirchInTrouble").GetString()!
            : confirming ? $"Choose {SpeciesCatalog.Get((SpeciesId)authored.Candidate.Species).Name}?" : "Choose a Pokémon.";
        StarterText008(message,24,121);
        if(view.Phase=="ConfirmStarter"&&!StarterBusy008)
        {
            _starterWindow008.Draw(this,new(184,64,56,48),CaptureWindowFrame006);
            StarterText008("YES",200,73);StarterText008("NO",200,89);Cursor(193,view.Yes?72:88);
        }
        _geometry.Add(new{kind="originalStarterChoose008",Selection=selected,view.Phase,
            RevealTick=_starterReveal008,InputLocked=StarterBusy008,BallFrame=SourceStarterVisual008.BallFrame(_starterClock008-_starterBallEpoch008)});
        LastStarterRender008=StarterFrame008;
        return true;
    }
    private void DrawStarterSprite008(Texture2D texture,Rect2 destination,Rect2 source,Rect2? label)
    {
        base.DrawTextureRectRegion(texture,destination,source);
        if(label is not {} area || !destination.Intersects(area))return;
        var clipped=destination.Intersection(area);
        base.DrawTextureRectRegion(_starterPalette008.Texture(texture,7),clipped,
            new Rect2(source.Position+clipped.Position-destination.Position,clipped.Size));
    }
}

public sealed record StarterRenderFrame008(string Phase,int Selection,int RevealTick,long HandTick,long BallTick,bool InputLocked,int EntryBackground,int EntrySprites);

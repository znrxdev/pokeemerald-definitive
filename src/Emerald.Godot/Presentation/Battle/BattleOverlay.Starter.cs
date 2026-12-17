using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class BattleOverlay
{
    private readonly NativePaletteCache _starterPalette=new();
    private SourceMenuArt? _starterFont;
    private NativeWindow? _starterWindow;
    private JsonDocument? _starterText;
    private long _starterClock,_starterBallEpoch;
    private int _starterReveal=16,_starterSelected=-1;
    private string? _starterPhase;
    private SourcePaletteFade? _starterEntry;
    public bool StarterBusy=>_starterEntry is not null||_snapshot?.Phase=="ConfirmStarter"&&_starterReveal<16;
    public StarterRenderFrame? StarterFrame=>_snapshot?.Phase is "SelectingStarter" or "ConfirmStarter"
        ?new(_snapshot.Phase,_snapshot.StarterSelection,_starterReveal,_starterClock,_starterClock-_starterBallEpoch,StarterBusy,
            _starterEntry?.Background??0,_starterEntry?.Sprites??0):null;
    public StarterRenderFrame? LastStarterRender {get;private set;}
    public override void _PhysicsProcess(double delta)
    {
        _messageClock++;
        if(Visual?.Event?.RequiresConfirmation==true || _snapshot?.Phase is "Message" or "Result")QueueRedraw();
        if(_snapshot?.Phase is not("SelectingStarter" or "ConfirmStarter"))return;
        _starterClock++;
        if(_starterEntry is {} fade){fade.Tick();if(!fade.Active)_starterEntry=null;}
        if(_starterReveal<16)_starterReveal++;
        QueueRedraw();
    }
    private void ObserveStarter(CampaignBattleSnapshot? view)
    {
        if(view?.Phase is not("SelectingStarter" or "ConfirmStarter"))
        {
            if(_starterPhase is not null)_starterPalette.Clear();
            _starterEntry=null;_starterPhase=null;_starterSelected=-1;return;
        }
        if(_starterPhase is null)_starterEntry=new(16,0);
        if(_starterSelected!=view.StarterSelection)
        {_starterSelected=view.StarterSelection;_starterBallEpoch=_starterClock;}
        if(view.Phase=="ConfirmStarter"&&_starterPhase!="ConfirmStarter")_starterReveal=0;
        _starterPhase=view.Phase;
    }
    private Texture2D StarterTexture(string name) => Artwork("res://StarterOriginal008/", name);
    private void StarterText(string text,int x,int y,string font="normal",bool white=false)
    {
        _starterFont!.Text(this,text,x,y,font,white?new Color("ffffff"):new Color("525252"),
            white?new Color("cecece"):new Color("d6d6d6"));
    }
    private bool DrawStarter(CampaignBattleSnapshot view)
    {
        if(view.Phase is not("SelectingStarter" or "ConfirmStarter"))return false;
        _starterFont??=new();_starterWindow??=new();
        _starterText??=JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://StarterOriginal008/text.json"));
        var text=_starterText.RootElement;
        var background=StarterTexture("background");
        base.DrawTexture(PaletteTexture(background),Vector2.Zero);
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
            base.DrawTextureRectRegion(_starterPalette.Texture(PaletteTexture(background),7),area,area);
        }
        var balls=PaletteTexture(StarterTexture("pokeball_selection"),true);
        for (int candidate = 0; candidate < count; candidate++)
        {
            int slot = Slot(candidate);
            var point = SourceStarterVisual.Ball(slot);
            int frame = slot == selected ? SourceStarterVisual.BallFrame(_starterClock - _starterBallEpoch) : 0;
            DrawStarterSprite(balls,new(point.X-16,point.Y-16,32,32),new(0,frame*32,32,32),labelArea);
        }
        var hand=SourceStarterVisual.Hand(selected,_starterClock);
        DrawStarterSprite(balls,new(hand.X-16,hand.Y-16,32,32),new(0,96,32,32),labelArea);
        if(labelArea is not null)
        {
            (int X,int Y)[] labels=[(0,72),(128,80),(64,32)];var label=labels[selected];
            string category = authored is null ? text.GetProperty("Categories")[selected].GetString()! :
                $"Lv. {authored.Candidate.Level}";
            string name = authored is null ? text.GetProperty("Names")[selected].GetString()! :
                SpeciesCatalog.Get((SpeciesId)authored.Candidate.Species).Name;
            StarterText(category,label.X+(104-_starterFont.Measure(category,"narrow"))/2,label.Y+1,"narrow",true);
            StarterText(name,label.X+(104-_starterFont.Measure(name))/2,label.Y+17,white:true);
        }
        if(view.Phase=="ConfirmStarter")
        {
            var reveal=SourceStarterVisual.Reveal(selected,_starterReveal);
            SpeciesId[] original = [SpeciesId.Treecko, SpeciesId.Torchic, SpeciesId.Mudkip];
            SpeciesId species = authored is null ? original[view.StarterSelection] : (SpeciesId)authored.Candidate.Species;
            var circle=PaletteTexture(StarterTexture("starter_circle"),true);
            var circleSize=circle.GetSize()*reveal.CircleScale/256f;
            base.DrawTextureRect(circle,new(new Vector2(reveal.X,reveal.Y)-circleSize/2,circleSize),false);
            if (SpriteFor(species, false) is { } sprite)
            {
                var mon=PaletteTexture(sprite.Texture,true);
                var monSize=mon.GetSize()*reveal.MonScale/256f;
                base.DrawTextureRect(mon,new(new Vector2(reveal.X,reveal.Y)-monSize/2,monSize),false);
            }
        }
        _starterWindow.Draw(this,new(16,112,208,48),CaptureWindowFrame);
        bool confirming = view.Phase == "ConfirmStarter" && !StarterBusy;
        string message = authored is null
            ? text.GetProperty(confirming ? "gText_ConfirmStarterChoice" : "gText_BirchInTrouble").GetString()!
            : confirming ? $"Choose {SpeciesCatalog.Get((SpeciesId)authored.Candidate.Species).Name}?" : "Choose a Pokémon.";
        StarterText(message,24,121);
        if(view.Phase=="ConfirmStarter"&&!StarterBusy)
        {
            _starterWindow.Draw(this,new(184,64,56,48),CaptureWindowFrame);
            StarterText("YES",200,73);StarterText("NO",200,89);Cursor(193,view.Yes?72:88);
        }
        _geometry.Add(new{kind="originalStarterChoose008",Selection=selected,view.Phase,
            RevealTick=_starterReveal,InputLocked=StarterBusy,BallFrame=SourceStarterVisual.BallFrame(_starterClock-_starterBallEpoch)});
        LastStarterRender=StarterFrame;
        return true;
    }
    private void DrawStarterSprite(Texture2D texture,Rect2 destination,Rect2 source,Rect2? label)
    {
        base.DrawTextureRectRegion(texture,destination,source);
        if(label is not {} area || !destination.Intersects(area))return;
        var clipped=destination.Intersection(area);
        base.DrawTextureRectRegion(_starterPalette.Texture(texture,7),clipped,
            new Rect2(source.Position+clipped.Position-destination.Position,clipped.Size));
    }
}

public sealed record StarterRenderFrame(string Phase,int Selection,int RevealTick,long HandTick,long BallTick,bool InputLocked,int EntryBackground,int EntrySprites);

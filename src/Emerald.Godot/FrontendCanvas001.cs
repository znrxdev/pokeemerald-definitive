using Godot;
using Emerald.Application;

public partial class FrontendCanvas001 : Control
{
    public FrontendSession Session {get;set;}=null!;
    public NamingKeyboard001 Naming {get;set;}=null!;
    public GameKeyBindings001 Bindings {get;set;}=new();
    public bool Controls {get;set;}
    public int ControlSelection {get;set;}
    public bool CapturingBinding {get;set;}
    public string Notice {get;set;}="";
    private SourceBitmapFont066 _font=null!;
    private NativeWindow001 _window=null!;
    private readonly Dictionary<string,Texture2D> _textures=[];
    private Rect2I _logoInk;
    public override void _Ready(){Size=new(240,160);TextureFilter=TextureFilterEnum.Nearest;MouseFilter=MouseFilterEnum.Ignore;_font=new();_window=new();using var logoImage=Texture("res://Startup001/logo-native.png").GetImage();_logoInk=logoImage.GetUsedRect();}
    private Texture2D Texture(string path)
    {if(!_textures.TryGetValue(path,out var texture)){texture=GD.Load<Texture2D>(path)??throw new InvalidDataException(path);_textures[path]=texture;}return texture;}
    private void Art(string name,int x,int y)=>DrawTexture(Texture("res://Startup001/"+name+".png"),new(x,y));
    private void Text(string text,int x,int y,int width=224,bool light=false)=>_font.Draw(this,Emerald.Application.BattleLayout001.Fit(text,width,_font.Measure),x,y,light:light);
    private void Center(string text,int y,bool light=false)=>Text(text,(240-_font.Measure(text))/2,y,240,light);
    private void Box(int x,int y,int w,int h)=>_window.Draw(this,new(x,y,w,h),Session.Options.WindowFrame);
    private void Pointer(int x,int y)=>DrawColoredPolygon([new Vector2(x,y+4),new(x+4,y+8),new(x,y+12)],new Color("b84850"));
    private void Frame(string name,int x,int y,int frame,int width,int height,int scale=1)
    {
        var texture=Texture("res://Startup001/"+name+".png");int count=texture.GetHeight()/height;
        DrawTextureRectRegion(texture,new(x,y,width*scale,height*scale),new(0,(frame%count)*height,width,height));
    }
    public override void _Draw()
    {
        if(Session is null||_font is null)return;var s=Session.Snapshot;
        DrawRect(new(0,0,240,160),new Color("c8e0d0"));
        if(s.Phase==FrontendPhase.Opening){Opening();return;}
        if(s.Phase==FrontendPhase.Title){Title();return;}
        if(Controls){ControlsMenu();return;}
        if(s.Phase==FrontendPhase.MainMenu){MainMenu();return;}
        if(s.Phase==FrontendPhase.Options){Options();return;}
        DrawRect(new(0,0,240,112),new Color("d8e8d8"));
        // Native front portraits retain scale and the original face; clothing refinement only.
        string hero=s.Avatar==PlayerAvatar.May?"may":"brendan";
        bool player=s.Phase is FrontendPhase.Gender or FrontendPhase.NameEntry or FrontendPhase.NameConfirmation or FrontendPhase.ReadyForTruck||s.MessageId is "gText_Birch_WhatsYourName"or"gText_Birch_SoItsPlayer"or"gText_Birch_YourePlayer"or"gText_Birch_AreYouReady";
        if(s.Phase==FrontendPhase.NameEntry){NamingScreen(hero);return;}
        if(player)Frame(hero+"-front",88,28,0,64,64);
        else DrawTexture(Texture("res://Frontend/birch.png"),new(88,26));
        if(s.MessageId=="gText_ThisIsAPokemon")DrawTexture(Texture("res://Frontend/lotad.png"),new(38,44));
        if(s.Phase==FrontendPhase.Gender)
        {
            Box(150,43,82,48);Text("BOY",166,49,58);Text("GIRL",166,65,58);Pointer(157,s.Avatar==PlayerAvatar.Brendan?49:65);
            Dialogue("Are you a boy?\nOr are you a girl?");return;
        }
        if(s.Phase==FrontendPhase.NameConfirmation)
        {Box(155,52,76,46);Text("YES",173,57,50);Text("NO",173,73,50);Pointer(162,s.ConfirmYes?57:73);}
        Dialogue(s.Phase==FrontendPhase.NameConfirmation?Session.CurrentPage:Session.VisibleText);
    }
    public void Dialogue(string value)
    {
        Box(0,112,240,48);
        var lines=new List<string>();foreach(string paragraph in value.Split('\n'))
        {
            string line="";foreach(string word in paragraph.Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {if(_font.Measure(line.Length==0?word:line+" "+word)>220){lines.Add(line);line="";}line=line.Length==0?word:line+" "+word;}lines.Add(line);
        }
        var shown=lines.TakeLast(2).ToArray();for(int i=0;i<shown.Length;i++)Text(shown[i],9,116+i*16,222);
        if(Session.Snapshot.Tick%60<30)DrawColoredPolygon([new Vector2(226,150),new(232,150),new(229,153)],new Color("587078"));
    }
    private void Opening()
    {
        int tick=Session.Opening.TickCount;var scene=Session.Opening.Scene;
        if(scene==StartupScene001.Copyright){DrawRect(new(0,0,240,160),Colors.Black);Center("POKéMON EMERALD",52,true);Center("GAME FREAK",72,true);Center("EDICION DEFINITIVA",118,true);return;}
        if(scene is StartupScene001.Sky or StartupScene001.Riders)
        {
            int scroll=tick/2%256;Art("riders-clouds",-scroll,-62);Art("riders-clouds",512-scroll,-62);
            DrawRect(new(0,112,240,48),new Color("488858"));for(int y=116;y<160;y+=8)DrawRect(new(0,y,240,2),new Color("70a870"));
            Frame("flygon",240-tick%300,12,tick/9,64,32);
            if(scene==StartupScene001.Riders)
            {Frame("bicycle",38,80,tick/8,64,32);Frame("rider-brendan",38,45,tick/8,64,64);Frame("bicycle",145,83,tick/8,64,32);Frame("rider-may",145,48,tick/8,64,64);}
            return;
        }
        if(scene==StartupScene001.Legends)
        {DrawRect(new(0,0,240,160),new Color("345878"));Frame("intro-kyogre",-8,24,tick/30,64,64,2);Frame("intro-groudon",122,24,tick/30,64,64,2);return;}
        Art("title-rayquaza",-8,-16);Frame("intro-rayquaza",56,15+(int)(Math.Sin(tick/14.0)*3),tick/24,64,64,2);
    }
    private void Title()
    {
        int tick=(int)Session.Snapshot.Tick;Art("title-rayquaza",-8,-12);Art("title-clouds",-8-(tick/3%256),-14);Art("title-clouds",248-(tick/3%256),-14);
        DrawTexture(Texture("res://Startup001/logo-native.png"),new((240-_logoInk.Size.X)/2-_logoInk.Position.X,30));DrawTexture(Texture("res://Frontend/emerald.png"),new(56,88));
        Center("EDICION DEFINITIVA",121,true);if(tick%60<40)Center("PRESS START",139,true);
    }
    private void MainMenu()
    {
        DrawRect(new(0,0,240,160),new Color("d8e8e0"));bool saved=Session.CanContinue;int selected=Session.Snapshot.MenuSelection;
        string[] labels=saved?["CONTINUE","NEW GAME","OPTIONS"]:["NEW GAME","OPTIONS"];
        for(int i=0;i<labels.Length;i++)
        {
            int top=saved?12+i*46:40+i*52;Box(10,top,220,40);
            if(i==selected){DrawRect(new(18,top+7,204,26),new Color("d0e8e0"));Pointer(22,top+11);}Text(labels[i],34,top+11,188);
        }
        if(Notice.Length>0)Text(Notice,12,143,216);
    }
    private void Options()
    {
        var o=Session.Options;DrawRect(new(0,0,240,160),new Color("d8e8e0"));Text("OPTION",12,1);
        string[] names=["TEXT SPEED","BATTLE SCENE","BATTLE STYLE","SOUND","BUTTON MODE","FRAME","KEY MAPPING","CANCEL"];
        string[] values=[o.TextSpeed.ToString().ToUpperInvariant(),o.BattleScenes?"ON":"OFF",o.ShiftBattleStyle?"SHIFT":"SET",o.MonoSound?"MONO":"STEREO",o.ButtonMode==ButtonMode001.LEqualsA?"L=A":o.ButtonMode.ToString().ToUpperInvariant(),"TYPE "+(o.WindowFrame+1),"A: OPEN","A: SAVE"];
        for(int i=0;i<names.Length;i++){int y=23+i*16;if(i==Session.OptionSelection)DrawRect(new(6,y+1,228,14),new Color("b8d8d0"));Text(names[i],14,y,111);Text(values[i],137,y,92);}
    }
    private void ControlsMenu()
    {
        DrawRect(new(0,0,240,160),new Color("d8e8e0"));Text("KEY MAPPING",12,1);int start=Math.Clamp(ControlSelection-5,0,4);
        for(int i=start;i<Math.Min(10,start+7);i++)
        {int y=22+(i-start)*16;if(i==ControlSelection)DrawRect(new(6,y+1,228,14),new Color("b8d8d0"));Text(((GameAction001)i).ToString().ToUpperInvariant(),15,y,94);Text(CapturingBinding&&i==ControlSelection?"PRESS KEY":Bindings.KeyFor((GameAction001)i).ToUpperInvariant(),132,y,100);}
        Text(Notice.Length>0?Notice:CapturingBinding?"ESC: CANCEL":"A: REBIND   B: BACK",10,140,220);
    }
    private void NamingScreen(string hero)
    {
        DrawRect(new(0,0,240,160),new Color("e8d8e0"));Box(2,2,236,40);Text("YOUR NAME?",12,6);Text(Naming.Name,96,23,132);
        for(int i=0;i<7;i++)DrawRect(new(96+i*16,38,11,1),new Color("785878"));
        Frame(hero+"-front",15,57,0,64,64);Box(86,47,152,109);
        for(int row=0;row<4;row++)for(int col=0;col<9;col++)
        {int x=96+col*15,y=54+row*18;if(Naming.Row==row&&Naming.Column==col)DrawRect(new(x-2,y+1,13,15),new Color("e8a0a0"));Text(Naming.Characters[row*9+col].ToString(),x,y,14);}
        string[] buttons=["BACK","CASE","OK"];
        for(int i=0;i<3;i++){int x=94+i*47;if(Naming.Row==4&&Naming.Column/3==i)DrawRect(new(x-2,130,44,16),new Color("e8a0a0"));Text(buttons[i],x,130,44);}
    }
}

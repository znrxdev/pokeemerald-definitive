using Godot;
using Emerald.Application;

/// <summary>Beta frontend; native text, original owners and corrected transparent window frames.</summary>
public partial class FrontendCanvas : Control
{
    public static readonly Vector2 LogicalSize=new(320,200);
    public FrontendSession Session {get;set;}=null!;
    public SavedAdventureSummary? SaveSummary { get; init; }
    public NamingKeyboard Naming {get;set;}=null!;
    public GameKeyBindings Bindings {get;set;}=new();
    public bool Controls {get;set;}
    public int ControlSelection {get;set;}
    public bool CapturingBinding {get;set;}
    public string Notice {get;set;}="";
    private SourceBitmapFont _font=null!;
    private NativeWindow _window=null!;
    private readonly Dictionary<string,Texture2D> _textures=[];
    public override void _Ready(){Size=LogicalSize;TextureFilter=TextureFilterEnum.Nearest;MouseFilter=MouseFilterEnum.Ignore;_font=new();_window=new();}
    private Texture2D Texture(string path)
    {if(!_textures.TryGetValue(path,out var value)){value=GD.Load<Texture2D>(path)??throw new InvalidDataException(path);_textures[path]=value;}return value;}
    private void Text(string text,int x,int y,int width=296,bool light=false)=>_font.Draw(this,BattleLayout.Fit(text,width,_font.Measure),x,y,maxY:200,light:light);
    private void Center(string text,int y,bool light=false)=>Text(text,(320-_font.Measure(text))/2,y,320,light);
    private void Box(int x,int y,int w,int h)=>_window.Draw(this,new(x,y,w,h),Session.Options.WindowFrame);
    private void Pointer(int x,int y)=>DrawColoredPolygon([new Vector2(x,y+4),new(x+4,y+8),new(x,y+12)],new Color("b65b50"));
    private void Header(string title)
    {DrawRect(new(0,0,320,26),new Color("263e43"));Text(title,12,5,296,true);DrawRect(new(0,25,320,1),new Color("a7bab4"));}
    private void Footer(string text)
    {DrawRect(new(0,180,320,20),new Color("263e43"));Text(text,10,181,300,true);}
    private void MenuBackground()
    {DrawTextureRect(Texture("res://Frontend003/lab-background.png"),new(0,0,320,200),false);DrawRect(new(0,0,320,200),new Color(.94f,.96f,.94f,.89f));}
    private void Portrait(string hero,int x,int y)=>DrawTextureRect(Texture("res://HeroOriginal004/"+hero+"-front.png"),new(x,y,128,128),false);
    public override void _Draw()
    {
        if(Session is null||_font is null)return;var s=Session.Snapshot;
        if(s.Phase is FrontendPhase.Opening or FrontendPhase.Title)return; // The opening compositor owns both.
        if(s.Phase is FrontendPhase.ContinueRequested or FrontendPhase.DeveloperScenarios)
        {
            DrawRect(new(Vector2.Zero,LogicalSize),Colors.Black);
            return;
        }
        if(Controls){ControlsMenu();return;}
        if(s.Phase==FrontendPhase.MainMenu){if(UseNativeFrontend)NativeMainMenu();else MainMenu();return;}
        if(s.Phase==FrontendPhase.Options){Options();return;}
        if(UseNativeFrontend){DrawBirch(s);return;}
        string hero=s.Avatar==PlayerAvatar.May?"may":"brendan";
        DrawTextureRect(Texture("res://Frontend003/lab-background.png"),new(0,0,320,200),false);
        DrawRect(new(0,0,320,148),new Color(.98f,.97f,.91f,.07f));
        if(s.Phase==FrontendPhase.NameEntry){NamingScreen(hero);return;}
        bool player=s.Phase is FrontendPhase.Gender or FrontendPhase.NameConfirmation or FrontendPhase.ReadyForTruck||s.MessageId is "gText_Birch_WhatsYourName"or"gText_Birch_SoItsPlayer"or"gText_Birch_YourePlayer"or"gText_Birch_AreYouReady";
        DrawEllipseShadow(player?143:160,140,36);
        if(player)Portrait(hero,player&&s.Phase is FrontendPhase.Gender or FrontendPhase.NameConfirmation?76:96,14);
        else DrawTextureRect(Texture("res://Frontend/birch.png"),new(96,13,128,128),false);
        if(s.MessageId=="gText_ThisIsAPokemon")DrawTextureRect(Texture("res://Frontend/lotad.png"),new(42,76,64,64),false);
        if(s.Phase==FrontendPhase.Gender)
        {Choices("BOY","GIRL",s.Avatar==PlayerAvatar.Brendan);Dialogue("Are you a boy?\nOr are you a girl?","Are you a boy?\nOr are you a girl?");return;}
        if(s.Phase==FrontendPhase.NameConfirmation)Choices("YES","NO",s.ConfirmYes);
        Dialogue(s.Phase==FrontendPhase.NameConfirmation?Session.CurrentPage:Session.VisibleText,Session.CurrentPage);
    }
    private void DrawEllipseShadow(int x,int y,int width)
    {DrawSetTransform(new(x,y),0,new Vector2(width/2f,4));DrawCircle(Vector2.Zero,1,new Color(.1f,.16f,.14f,.14f));DrawSetTransform(Vector2.Zero);}
    private void Choices(string a,string b,bool first)
    {Box(232,60,80,56);Text(a,250,69,52);Text(b,250,89,52);Pointer(241,first?69:89);}
    public void Dialogue(string text,string? fullPage=null)
    {
        const int top=148,height=52;Box(0,top,320,height);
        var lines=SourceBitmapFont.Wrap(text,294,_font.Measure).TakeLast(2).ToArray();int count=Math.Clamp(SourceBitmapFont.Wrap(fullPage??text,294,_font.Measure).Length,1,2);
        int y=top+8+(height-16-count*16)/2;for(int i=0;i<lines.Length;i++)Text(lines[i],12,y+i*16,294);
        if(Session.Snapshot.Tick%60<30)DrawColoredPolygon([new Vector2(305,188),new(311,188),new(308,191)],new Color("647879"));
    }
    private void MainMenu()
    {
        MenuBackground();Header("POKéMON ESMERALDA");bool saved=Session.CanContinue;int selected=Session.Snapshot.MenuSelection;
        string[] labels=MainMenuLabels("OPTIONS");
        for(int i=0;i<labels.Length;i++)
        {
            int top=labels.Length==4?29+i*37:saved?40+i*42:53+i*40;Box(35,top,250,36);
            if(i==selected){DrawRect(new(43,top+8,234,20),new Color("d8e5e6"));Pointer(49,top+10);}Text(labels[i],64,top+10,202);
        }
        Footer(Notice.Length>0?Notice:Bindings.A.ToUpperInvariant()+": SELECT   "+Bindings.B.ToUpperInvariant()+": BACK");
    }
    private string[] MainMenuLabels(string optionsLabel)
    {
        if (Session.DeveloperLauncher) return Session.DeveloperOptionsAvailable ? [DeveloperText.DevOptions, optionsLabel] : [optionsLabel];
        string[] labels = Session.CanContinue ? ["CONTINUE", "NEW GAME", optionsLabel] : ["NEW GAME", optionsLabel];
        return Session.DeveloperOptionsAvailable ? [.. labels, DeveloperText.DevOptions] : labels;
    }
    private void Options()
    {
        MenuBackground();Header("OPTIONS");var o=Session.Options;
        string[] names=["TEXT SPEED","BATTLE SCENE","BATTLE STYLE","SOUND","BUTTON MODE","TEXT FRAME","MUSIC VOLUME","EFFECTS VOLUME","KEY MAPPING"];
        string[] values=[o.TextSpeed.ToString().ToUpperInvariant(),o.BattleScenes?"ON":"OFF",o.ShiftBattleStyle?"SHIFT":"SET",o.MonoSound?"MONO":"STEREO",o.ButtonMode==ButtonMode.LEqualsA?"L=A":o.ButtonMode.ToString().ToUpperInvariant(),"TYPE "+(o.WindowFrame+1),o.MusicVolume + "%", o.SoundEffectsVolume + "%", "EDIT CONTROLS"];
        string[] hints=["LEFT / RIGHT: CHANGE VALUE","BATTLE ANIMATION PREFERENCE","SWITCH PROMPT PREFERENCE","AUDIO OUTPUT PREFERENCE","L / R BUTTON BEHAVIOUR","SELECT A TEXT WINDOW STYLE","LEFT / RIGHT: MUSIC VOLUME","LEFT / RIGHT: EFFECTS VOLUME","SET YOUR OWN KEY BINDINGS"];
        names = [.. names, DeveloperText.EnterCode];
        values = [.. values, ""];
        hints = [.. hints, DeveloperText.EnterCodePrompt];
        names = [.. names, "SAVE & BACK", "RESET CONTROLS"];
        values = [.. values, "SAVE", "DEFAULTS"];
        hints = [.. hints, "SAVE OPTIONS AND RETURN", "RESET ONLY CONTROLS"];
        string[] tabs = ["BATTLE", "SOUND", "CONTROLS", "TEXT"];
        for (int tab = 0; tab < tabs.Length; tab++)
        {
            bool active = (int)Session.ActiveOptionTab == tab;
            DrawRect(new(7 + tab * 77, 29, 75, 19), new Color(active ? "263e43" : "c6d2cf"));
            Text(tabs[tab], 12 + tab * 77, 30, 69, active);
        }

        const int rowHeight = 18;
        int row = 0;
        foreach (int i in FrontendSession.RowsFor(Session.ActiveOptionTab))
        {
            int y=54+row++*rowHeight;if(i==Session.OptionSelection){DrawRect(new(7,y,306,rowHeight-1),new Color("d0e2e4"));Pointer(10,y);}
            Text(names[i],22,y,138);Text(values[i],177,y,124);DrawRect(new(22,y+rowHeight-1,279,1),new Color("c6d2cf"));
        }
        Text(Bindings.Select.ToUpperInvariant() + " / LB: TAB", 12, 158, 296);
        Footer(Notice.Length>0?Notice:hints[Session.OptionSelection]);
        if (Session.ControlResetPending)
        {
            DrawRect(new(0,0,320,200), new Color(0,0,0,.55f));
            DrawRect(new(24,55,272,94), new Color("263e43"));
            Text("RESET CONTROLS?", 36, 65, 249, true);
            Text("KEY MAPPING AND BUTTON MODE", 36, 89, 249, true);
            Text(Bindings.A.ToUpperInvariant() + ": RESET   " + Bindings.B.ToUpperInvariant() + ": CANCEL", 36, 115, 249, true);
        }
    }
    private void ControlsMenu()
    {
        MenuBackground();Header("KEY MAPPING");int start=Math.Clamp(ControlSelection-5,0,3);
        string[] names=["MOVE UP","MOVE DOWN","MOVE LEFT","MOVE RIGHT","CONFIRM / A","CANCEL / B","MENU / START","SELECT","L","R"];
        for(int i=start;i<Math.Min(10,start+7);i++)
        {int y=34+(i-start)*19;if(i==ControlSelection){DrawRect(new(7,y,306,18),new Color("d0e2e4"));Pointer(10,y);}Text(names[i],23,y,164);Text(CapturingBinding&&i==ControlSelection?"PRESS KEY...":Bindings.KeyFor((GameAction)i).ToUpperInvariant(),203,y,100);}
        Footer(Notice.Length>0?Notice:CapturingBinding?"ESC: CANCEL REBIND":Bindings.A.ToUpperInvariant()+": REBIND   "+Bindings.B.ToUpperInvariant()+": BACK");
    }
    private void NamingScreen(string hero)
    {
        Header("TYPE YOUR NAME");Portrait(hero,9,37);
        Text("Type your name",148,48,164);Box(145,73,166,43);Text(Naming.Name,158,86,140);
        if(Session.Snapshot.Tick%60<32)DrawRect(new(158+_font.Measure(Naming.Name),90,1,11),new Color("35484d"));
        Text("Use your keyboard.",148,124,164);Text("1-7 letters or numbers.",148,142,164);
        Footer(Notice.Length>0?Notice:"ENTER: CONFIRM  BACKSPACE: DELETE");
    }
}

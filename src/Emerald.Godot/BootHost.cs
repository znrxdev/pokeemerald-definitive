using Godot;
using Emerald.Application;
using System.Text.Json;
using File=System.IO.File;

/// <summary>Product startup. Historical diagnostic/replay flags keep their original host.</summary>
public partial class BootHost : Control
{
    private FrontendSession _session=null!;
    private Control _canvas=null!;
    private TextureRect _title=null!,_press=null!,_portrait=null!,_pokemon=null!;
    private Label _heading=null!,_menu=null!,_body=null!,_hint=null!;
    private PanelContainer _dialogue=null!;
    private LineEdit _name=null!;
    private FrontendPhase? _previous;
    private bool _capturePending;
    private bool _ready,_replay,_female,_genderSelected,_nameSent,_finishing;
    private string? _evidence;
    private readonly List<object> _trace=[];
    private readonly List<object> _keys=[];
    private static bool Legacy(string a)=>a.StartsWith("--build-",StringComparison.Ordinal)||a.EndsWith("-replay",StringComparison.Ordinal)||a=="--interior-visuals"||a.StartsWith("--trainer-",StringComparison.Ordinal)||a.StartsWith("--gamesave-proof",StringComparison.Ordinal)||a.StartsWith("--breakthrough-proof",StringComparison.Ordinal)||a=="--battle-presentation-proof"||a.StartsWith("--load-save=",StringComparison.Ordinal);
    private bool _continue;private string _saveDirectory="";
    public override void _Ready()
    {
        try
        {
            var args=OS.GetCmdlineUserArgs();
            if(args.Any(Legacy)){GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile,"res://TraversalHost.tscn");return;}
            _replay=args.Any(a=>a.StartsWith("--new-game-validation=",StringComparison.Ordinal));_female=args.Contains("--new-game-may");
            _saveDirectory=Path.GetFullPath(args.FirstOrDefault(a=>a.StartsWith("--save-dir="))?.Split('=',2)[1]??ProjectSettings.GlobalizePath("user://saves"));
            _continue=File.Exists(Path.Combine(_saveDirectory,"gamesave-v1.json"));
            _evidence=args.FirstOrDefault(a=>a.StartsWith("--evidence-dir=",StringComparison.Ordinal))?[15..];
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus,_replay);
            _session=new(JsonSerializer.Deserialize<FrontendContent>(Godot.FileAccess.GetFileAsString("res://Frontend/content.json"))!,canContinue:_continue);
            Build();_ready=true;Render();GD.Print("FRONTEND_READY source intro, original assets, fixed 60 Hz");
        }
        catch(Exception ex){Fail(ex);}
    }
    private static Label LabelAt(string text,Vector2 position,Vector2 size,int font=10)
    {
        var label=new Label{Text=text,Position=position,Size=size,AutowrapMode=TextServer.AutowrapMode.WordSmart,MouseFilter=MouseFilterEnum.Ignore};
        label.AddThemeFontSizeOverride("font_size",font);label.AddThemeColorOverride("font_color",new Color("263b50"));return label;
    }
    private TextureRect Picture(string file,Vector2 position,Vector2 size)
    {
        var p=new TextureRect{Texture=GD.Load<Texture2D>("res://Frontend/"+file+".png"),Position=position,Size=size,TextureFilter=TextureFilterEnum.Nearest,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore};_canvas.AddChild(p);return p;
    }
    private void Build()
    {
        _canvas=new Control{Size=new(240,160),TextureFilter=TextureFilterEnum.Nearest};AddChild(_canvas);
        _canvas.AddChild(new ColorRect{Color=new Color("d8e8d0"),Size=new(240,160),MouseFilter=MouseFilterEnum.Ignore});
        _title=Picture("title-static",Vector2.Zero,new(240,160));_press=Picture("press-start",new(56,136),new(128,16));
        _portrait=Picture("birch",new(88,23),new(64,64));_pokemon=Picture("lotad",new(44,45),new(64,64));
        _heading=LabelAt("",new(12,8),new(216,20),12);_canvas.AddChild(_heading);
        _menu=LabelAt("",new(32,50),new(200,100),12);_canvas.AddChild(_menu);
        _dialogue=new PanelContainer{Position=new(4,106),Size=new(232,50),MouseFilter=MouseFilterEnum.Ignore};
        _dialogue.AddThemeStyleboxOverride("panel",new StyleBoxFlat{BgColor=new Color("f8f8e8"),BorderColor=new Color("526578"),BorderWidthLeft=2,BorderWidthRight=2,BorderWidthTop=2,BorderWidthBottom=2,ContentMarginLeft=6,ContentMarginRight=6,ContentMarginTop=3,ContentMarginBottom=3});_canvas.AddChild(_dialogue);
        _body=LabelAt("",Vector2.Zero,new(218,42));_dialogue.AddChild(_body);
        _name=new LineEdit{Position=new(60,108),Size=new(120,24),MaxLength=7,PlaceholderText="NAME",Alignment=HorizontalAlignment.Center};_name.AddThemeFontSizeOverride("font_size",12);
        _name.TextSubmitted+=text=>{if(_session.SubmitName(text)){_name.ReleaseFocus();Render();}};_canvas.AddChild(_name);
        _hint=LabelAt("",new(12,140),new(216,16),8);_canvas.AddChild(_hint);
        Resized+=Layout;Layout();
    }
    private void Layout(){if(_canvas is null)return;float scale=Math.Max(1,MathF.Floor(Math.Min(Size.X/240,Size.Y/160)));_canvas.Scale=new(scale,scale);_canvas.Position=(Size-new Vector2(240,160)*scale)/2;}
    public override void _Input(InputEvent input)
    {
        if(!_ready||input is not InputEventKey key||!key.Pressed||key.Echo)return;
        var code=key.PhysicalKeycode!=Key.None?key.PhysicalKeycode:key.Keycode;
        _keys.Add(new{tick=_session.Snapshot.Tick,key=code.ToString(),unicode=key.Unicode,origin=_replay?"Godot Input.ParseInputEvent":"keyboard"});
        if(_session.Snapshot.Phase==FrontendPhase.NameEntry)return;
        if(code is Key.Up or Key.Left)_session.Navigate(-1);
        if(code is Key.Down or Key.Right)_session.Navigate(1);
        if(code is Key.Enter or Key.Z or Key.Space)_session.Confirm();
        if(code is Key.Escape or Key.X)_session.Cancel();
        GetViewport().SetInputAsHandled();Render();
    }
    public override void _PhysicsProcess(double delta)
    {
        if(!_ready||_finishing||_capturePending)return;
        try
        {
            if(_replay&&_session.Snapshot.Tick%2==0)ReplayInput();
            _session.Tick();Render();
            if(_replay&&_session.Snapshot.Tick>5000)throw new InvalidOperationException("Frontend replay exceeded budget.");
            if(_session.Snapshot.Phase==FrontendPhase.ContinueRequested){_finishing=true;StartContinue();return;}
            if(_session.Snapshot.Phase==FrontendPhase.ReadyForTruck)
            {
                _finishing=true;
                if(_replay)
                {
                    Directory.CreateDirectory(_evidence??throw new InvalidOperationException("Replay evidence required"));
                    var value=new{status="RUNTIME_VERIFIED",scope="Godot keyboard introduction replay, not campaign completion",profile=_session.Profile,options=_session.Options,trace=_trace,inputs=_keys};
                    File.WriteAllText(Path.Combine(_evidence,"frontend-runtime.json"),JsonSerializer.Serialize(value,new JsonSerializerOptions{WriteIndented=true}));
                    GD.Print("FRONTEND_REPLAY_PASS "+_session.Profile);StartCampaign(_session.Profile,_session.Options);
                }
                else StartCampaign(_session.Profile,_session.Options);
            }
        }
        catch(Exception ex){Fail(ex);}
    }
    private void Send(Key code,uint unicode=0)
    {
        Input.ParseInputEvent(new InputEventKey{Keycode=code,PhysicalKeycode=code,Unicode=unicode,Pressed=true});
        Input.ParseInputEvent(new InputEventKey{Keycode=code,PhysicalKeycode=code,Unicode=unicode,Pressed=false});Input.FlushBufferedEvents();
    }
    private void ReplayInput()
    {
        var phase=_session.Snapshot.Phase;
        if(phase==FrontendPhase.Gender&&_female&&!_genderSelected){_genderSelected=true;Send(Key.Down);return;}
        if(phase==FrontendPhase.NameEntry)
        {
            if(!_nameSent){_nameSent=true;foreach(char c in "HOENN")Send((Key)char.ToUpperInvariant(c),c);}
            Send(Key.Enter);return;
        }
        Send(Key.Enter);
    }
    private void Render()
    {
        var s=_session.Snapshot;var phase=s.Phase;bool intro=phase is FrontendPhase.Dialogue or FrontendPhase.Gender or FrontendPhase.NameEntry or FrontendPhase.NameConfirmation;
        if(_previous!=phase){if(OS.GetCmdlineUserArgs().Contains("--capture-065"))CaptureFrontend(phase);_trace.Add(s);_previous=phase;if(phase==FrontendPhase.NameEntry){_name.Text="";_name.CallDeferred(Control.MethodName.GrabFocus);}}
        _title.Visible=phase==FrontendPhase.Title;_press.Visible=_title.Visible&&s.Tick%60<40;
        _portrait.Visible=intro;_pokemon.Visible=phase==FrontendPhase.Dialogue&&s.MessageId=="gText_ThisIsAPokemon";
        bool player=phase is FrontendPhase.Gender or FrontendPhase.NameEntry or FrontendPhase.NameConfirmation||s.MessageId is "gText_Birch_WhatsYourName" or "gText_Birch_SoItsPlayer" or "gText_Birch_YourePlayer" or "gText_Birch_AreYouReady";
        _portrait.Texture=GD.Load<Texture2D>("res://Frontend/"+(player?(s.Avatar==PlayerAvatar.May?"may":"brendan"):"birch")+".png");
        _heading.Text=phase switch{FrontendPhase.MainMenu=>"POKéMON EMERALD",FrontendPhase.Options=>"OPTIONS",FrontendPhase.Gender=>"BOY / GIRL",FrontendPhase.NameEntry=>"YOUR NAME?",_=>""};
        _menu.Visible=phase is FrontendPhase.MainMenu or FrontendPhase.Options or FrontendPhase.Gender or FrontendPhase.NameConfirmation;
        _menu.Position=phase is FrontendPhase.Gender or FrontendPhase.NameConfirmation?new(158,36):new(32,50);
        _menu.Text=phase switch{FrontendPhase.MainMenu=>MainMenuText(s.MenuSelection),FrontendPhase.Options=>$"TEXT SPEED: {s.Options.TextSpeed.ToString().ToUpperInvariant()}\n\n← / →    ENTER: BACK",FrontendPhase.Gender=>$"{(s.Avatar==PlayerAvatar.Brendan?">":" ")} BOY\n{(s.Avatar==PlayerAvatar.May?">":" ")} GIRL",FrontendPhase.NameConfirmation=>$"{(s.ConfirmYes?">":" ")} YES\n{(!s.ConfirmYes?">":" ")} NO",_=>""};
        _dialogue.Visible=phase is FrontendPhase.Dialogue or FrontendPhase.NameConfirmation;_body.Text=phase==FrontendPhase.NameConfirmation?_session.CurrentPage:_session.VisibleText;
        _name.Visible=phase==FrontendPhase.NameEntry;_hint.Visible=phase is FrontendPhase.MainMenu or FrontendPhase.NameEntry;
        _hint.Text=phase==FrontendPhase.NameEntry?"TYPE A NAME (1–7) · ENTER":"↑ / ↓ SELECT · ENTER CONFIRM";
    }
    private async void CaptureFrontend(FrontendPhase phase)
    {
        if(_evidence is null)return;
        _capturePending=true;
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        if(!GodotObject.IsInstanceValid(_canvas))return;
        Directory.CreateDirectory(_evidence);
        using var image=GetViewport().GetTexture().GetImage();
        using var crop=image.GetRegion(new Rect2I((Vector2I)_canvas.Position,(Vector2I)(new Vector2(240,160)*_canvas.Scale)));
        crop.Resize(240,160,Image.Interpolation.Nearest);crop.SavePng(Path.Combine(_evidence,"frontend-"+phase+".png"));_capturePending=false;
    }
    private string MainMenuText(int selection)
    {
        string[] choices=_continue?["CONTINUAR","NUEVA PARTIDA","OPCIONES"]:["NUEVA PARTIDA","OPCIONES"];
        return string.Join("\n",choices.Select((text,i)=>(i==selection?"> ":"  ")+text));
    }
    private OverworldSessionOwner SessionOwner()
    {
        var owner=GetTree().Root.GetNodeOrNull<OverworldSessionOwner>("OverworldSessionOwner");
        if(owner is null){owner=new(){Name="OverworldSessionOwner"};GetTree().Root.AddChild(owner);}return owner;
    }
    private void StartCampaign(PlayerProfile profile,GameOptions options)
    {
        var owner=SessionOwner();owner.NewGameProfile=profile;owner.Options=options;owner.RequestedContinue=false;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile,"res://TraversalHost.tscn");
    }
    private void StartContinue()
    {
        SessionOwner().RequestedContinue=true;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile,"res://TraversalHost.tscn");
    }
    private void Fail(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
}

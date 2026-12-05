using Emerald.Application;
using Godot;

public partial class FrontendCanvas001
{
    private enum BirchTransition { None, Reveal, ToHero, SwapHero, ToBirch, CenterHero, NameReturn, Shrink }
    private const string BirchArt = "res://OpeningOriginal012/";
    private BirchTransition _birchTransition;
    private FrontendSnapshot? _lastBirch;
    private PlayerAvatar _previousAvatar;
    private int _birchAge, _lotadAge = -1;
    private const int LotadReleaseTick = 32;
    private readonly Dictionary<PlayerAvatar, Texture2D> _whitePortraits = [];

    public bool OriginalOpening012 { get; set; }
    public bool BirchInputLocked012 => OriginalOpening012 && _birchAge < BirchDuration();
    public string BirchScene012 => BirchInputLocked012 ? _birchTransition.ToString()
        : IsBirchShrink012 ? "ReadyForTruck" : _lastBirch?.MessageId ?? _lastBirch?.Phase.ToString() ?? "";
    public int BirchTick012 => _birchAge;
    public bool IsBirchShrink012 => _birchTransition == BirchTransition.Shrink;
    public string? BirchCue012 => _lotadAge switch
    {
        LotadReleaseTick => "se_ball_open",
        LotadReleaseTick+32 => "cry_lotad",
        _ => null
    };

    public void ObserveBirch012(FrontendSnapshot next)
    {
        if (!OriginalOpening012) return;
        if (next.Phase is FrontendPhase.Opening or FrontendPhase.Title or FrontendPhase.MainMenu or FrontendPhase.Options
            or FrontendPhase.ContinueRequested)
        {
            _lastBirch = null;
            _birchTransition = BirchTransition.None;
            _lotadAge = -1;
            return;
        }
        if (_lastBirch is null && next.MessageId=="gText_Birch_Welcome") StartBirch(BirchTransition.Reveal);
        else if (_lastBirch is {} previous)
        {
            if (previous.MessageId=="gText_Birch_AndYouAre" && next.MessageId=="gText_Birch_BoyOrGirl")
                StartBirch(BirchTransition.ToHero);
            else if (previous.Phase == FrontendPhase.Gender && next.Phase == FrontendPhase.Gender && previous.Avatar != next.Avatar)
            {
                _previousAvatar = previous.Avatar;
                StartBirch(BirchTransition.SwapHero);
            }
            else if (previous.Phase == FrontendPhase.NameEntry && next.MessageId == "gText_Birch_SoItsPlayer")
                StartBirch(BirchTransition.NameReturn);
            else if (previous.Phase == FrontendPhase.NameConfirmation && next.MessageId == "gText_Birch_YourePlayer")
                StartBirch(BirchTransition.ToBirch);
            else if (previous.MessageId == "gText_Birch_YourePlayer" && next.MessageId == "gText_Birch_AreYouReady")
                StartBirch(BirchTransition.CenterHero);
            else if (previous.Phase != FrontendPhase.ReadyForTruck && next.Phase == FrontendPhase.ReadyForTruck)
                StartBirch(BirchTransition.Shrink);
        }
        if (next.MessageId == "gText_ThisIsAPokemon" && next.PauseRemaining > 0 && _lotadAge < 0)
            _lotadAge = 0;
        _lastBirch = next;
    }

    public void TickBirch012()
    {
        if (_birchAge < BirchDuration()) _birchAge++;
        if (_lotadAge is >= 0 and < 120) _lotadAge++;
    }

    private void StartBirch(BirchTransition transition)
    {
        _birchTransition = transition;
        _birchAge = 0;
    }

    private int BirchDuration() => _birchTransition switch
    {
        BirchTransition.Reveal => 216 + 16*11 + 1 + 80,
        BirchTransition.ToHero or BirchTransition.CenterHero => 49+64+49,
        BirchTransition.ToBirch => 49+49,
        BirchTransition.SwapHero => 34,
        BirchTransition.NameReturn => 18,
        BirchTransition.Shrink => 48+17,
        _ => 0
    };

    private void NativeTransform012() => DrawSetTransform(Vector2.Zero, 0, LogicalSize / new Vector2(240,160));

    private void NativeMainMenu012()
    {
        NativeTransform012();
        DrawRect(new(0,0,240,160),new Color("8c94ff"));
        bool saved=Session.CanContinue;
        string[] labels = Session.DeveloperMode ? ["DEVELOPER MODE", "OPTION"]
            : saved ? ["CONTINUE", "NEW GAME", "OPTION"] : ["NEW GAME", "OPTION"];
        for (int i=0; i<labels.Length; i++)
        {
            int y = saved && i > 0 ? 72 + (i-1)*32 : 8+i*32;
            int height = saved && i==0 ? 48 : 16;
            Box(8,y-8,224,height+16);
            if (Session.Snapshot.MenuSelection == i)
                Pointer(17,y+1);
            _font.Draw(this,labels[i],27,y+1);
            if (i==0 && SaveSummary is {} save)
            {
                string location=save.Map.StartsWith("MAP_",StringComparison.Ordinal)?save.Map[4..]:save.Map;
                Text("PLAYER   "+save.PlayerName,27,y+13,193);
                Text("LOCATION   "+location.Replace('_',' '),27,y+24,193);
                Text("SAVED   "+save.LastWriteUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm",
                    System.Globalization.CultureInfo.InvariantCulture),27,y+35,193);
            }
        }
    }

    private void DrawBirch012(FrontendSnapshot view)
    {
        if (view.Phase == FrontendPhase.NameEntry)
        {
            DrawBirchNaming013(view.Avatar);
            return;
        }
        NativeTransform012();
        bool sourceHero = view.Phase is FrontendPhase.Gender or FrontendPhase.NameConfirmation or FrontendPhase.ReadyForTruck
            || view.MessageId is "gText_Birch_BoyOrGirl" or "gText_Birch_WhatsYourName"
                or "gText_Birch_SoItsPlayer" or "gText_Birch_AreYouReady";
        int age = _birchAge;
        int palette = 0, bgShift = sourceHero && view.MessageId != "gText_Birch_AreYouReady" && !IsBirchShrink012 ? 60 : 0;
        int x = bgShift == 0 ? 120 : 180;
        float birch = sourceHero ? 0 : 1, hero = sourceHero ? 1 : 0, heroScale = 1;
        float black = 0, white = 0;
        int heroY = 60;
        PlayerAvatar avatar = view.Avatar;
        if (BirchInputLocked012 || IsBirchShrink012)
        {
            switch (_birchTransition)
            {
                case BirchTransition.Reveal:
                    birch = Math.Clamp((age-216)/11, 0, 16)/16f;
                    palette = Math.Clamp(8-(age-224)/21,0,8);
                    black = 1-age/16f;
                    break;
                case BirchTransition.ToHero:
                case BirchTransition.CenterHero:
                    bgShift = _birchTransition == BirchTransition.ToHero ? Math.Min(60, age*2) : 0;
                    x = 120+bgShift;
                    birch = 1-Math.Clamp(age/3,0,16)/16f;
                    hero = Math.Clamp((age-113)/3,0,16)/16f;
                    palette = age < 113 ? Math.Clamp((age-8)/2,0,8) : Math.Clamp(8-(age-121)/2,0,8);
                    break;
                case BirchTransition.ToBirch:
                    bgShift = Math.Max(0,60-age*2);
                    x = 180;
                    hero = 1-Math.Clamp(age/3,0,16)/16f;
                    birch = Math.Clamp((age-49)/3,0,16)/16f;
                    palette = age < 49 ? Math.Clamp((age-8)/2,0,8) : Math.Clamp(8-(age-57)/2,0,8);
                    break;
                case BirchTransition.SwapHero:
                    if (age < 17)
                    {
                        x=180+age*4;avatar=_previousAvatar;hero=1-age/16f;
                    }
                    else
                    {
                        x=Math.Max(180,240-(age-17)*4);hero=(age-17)/16f;
                    }
                    break;
                case BirchTransition.NameReturn:
                    black=1-age/16f;
                    break;
                case BirchTransition.Shrink:
                    heroScale = (256-2*Math.Min(48,age))/256f;
                    heroY += Math.Min(48,age)*3/4;
                    black = Math.Min(1,age/16f);
                    white = Math.Clamp((age-48)/16f,0,1);
                    break;
            }
        }
        var background = Texture(BirchArt+"birch-bg-"+palette+".png");
        DrawTexture(background,new(bgShift,0));
        if (bgShift != 0) DrawTexture(background,new(bgShift-256,0));
        if (black > 0 && IsBirchShrink012)
            DrawRect(new(0,0,240,160),new Color(0,0,0,Math.Clamp(black,0,1)));

        if (birch > 0)
        {
            DrawTexture(Texture(BirchArt+"birch.png"),new(104,28),new Color(1,1,1,birch));
            bool lotad = _lotadAge >= 0 && view.MessageId != "gText_Birch_Welcome";
            if (lotad) DrawLotad012(birch);
        }
        if (hero > 0)
        {
            var portrait = Texture("res://HeroOriginal004/" + (avatar==PlayerAvatar.May?"may":"brendan") + "-front.png");
            var center = new Vector2(x + (avatar==PlayerAvatar.May?4:0),heroY);
            var frame = new Rect2(0,0,64,64);
            var bounds = new Rect2(center-new Vector2(32,32)*heroScale,new Vector2(64,64)*heroScale);
            DrawTextureRectRegion(portrait,bounds,frame,new Color(1,1,1,hero));
            if (white > 0)
                DrawTextureRectRegion(WhitePortrait012(avatar,portrait),bounds,frame,new Color(1,1,1,white));
        }
        if (!BirchInputLocked012 && !IsBirchShrink012)
        {
            bool gender = view.Phase == FrontendPhase.Gender;
            string message = gender ? "Are you a boy?\nOr are you a girl?" : Session.VisibleText;
            Box(0,112,240,48);
            var lines = Wrap(message,216,_font.Measure).TakeLast(2).ToArray();
            for (int i=0;i<lines.Length;i++)
                _font.Draw(this,lines[i],16,121+i*16);
            if (view.Phase==FrontendPhase.Dialogue && view.PauseRemaining==0 && message==Session.CurrentPage && lines.Length>0)
            {
                int offset=BattleMessagePrompt008.ArrowOffset(view.Tick);
                var arrow=Texture("res://BattleOriginal008/continue-arrow008.png");
                DrawTextureRectRegion(arrow,new(Math.Min(225,18+_font.Measure(lines[^1])),121+(lines.Length-1)*16,8,16),
                    new(0,offset,8,16));
            }
            if(gender || view.Phase==FrontendPhase.NameConfirmation)
            {
                int top=gender?32:8, left=16;
                Box(left,top,gender?64:56,48);
                bool first=gender?view.Avatar==PlayerAvatar.Brendan:view.ConfirmYes;
                _font.Draw(this,gender?"BOY":"YES",left+17,top+8);
                _font.Draw(this,gender?"GIRL":"NO",left+17,top+24);
                Pointer(left+8,top+(first?8:24));
            }
        }
        if (black > 0 && !IsBirchShrink012)
            DrawRect(new(0,0,240,160),new Color(0,0,0,Math.Clamp(black,0,1)));
    }

    private void DrawBirchNaming013(PlayerAvatar avatar)
    {
        DrawRect(new(0,0,320,200),Colors.Black);
        var background=Texture(BirchArt+"birch-bg-0.png");
        DrawTextureRectRegion(background,new(0,0,320,32),new(0,0,240,26));
        DrawTextureRectRegion(background,new(8,116,122,35),new(52,70,136,34));
        var hero=Texture("res://HeroOriginal004/"+(avatar==PlayerAvatar.May?"may":"brendan")+"-front.png");
        DrawTextureRectRegion(hero,new(21+(avatar==PlayerAvatar.May?6:0),38,96,96),new(0,0,64,64));

        const string title="TYPE YOUR NAME";
        var scale=new Vector2(1.5f,1.5f);
        DrawSetTransform(new(143,48),0,scale);
        _font.Draw(this,title,0,0,light:true);
        DrawSetTransform(Vector2.Zero,0,Vector2.One);
        Box(141,76,170,43);
        Text(Naming.Name,155,89,142);
        if(Session.Snapshot.Tick%60<32)DrawRect(new(155+_font.Measure(Naming.Name),93,1,11),new Color("35484d"));
        Text("Use your keyboard.",145,125,166,light:true);
        Text("1-7 letters or numbers.",145,143,166,light:true);
        Footer(Notice.Length>0?Notice:"ENTER: CONFIRM  BACKSPACE: DELETE");
    }

    private void DrawLotad012(float opacity)
    {
        int age = _lotadAge - LotadReleaseTick;
        if (age < 10)
        {
            var ball=Texture(BirchArt+"ball.png");
            int frame = age < 0 ? 0 : age < 5 ? 1 : 2;
            DrawTextureRectRegion(ball,new(104,50,16,16),new(0,frame*16,16,16),new Color(1,1,1,opacity));
        }
        if (age >= 0)
        {
            var lotad = Texture(BirchArt+"lotad.png");
            float arc = Math.Min(age,32)/32f;
            var center = new Vector2(112,58).Lerp(new(100,75),arc)
                - Vector2.One * (int)(32 * Math.Sin(arc*Math.PI));
            float scale=Math.Min(1,(age+1)/16f);
            int frame=age is >= 32 and < 48 ? 1 : 0;
            DrawTextureRectRegion(lotad,new(center-new Vector2(32,32)*scale,new Vector2(64,64)*scale),
                new(0,frame*64,64,64),new Color(1,1,1,opacity));
        }
    }

    private Texture2D WhitePortrait012(PlayerAvatar avatar, Texture2D portrait)
    {
        if (_whitePortraits.TryGetValue(avatar,out var existing)) return existing;
        using var image = portrait.GetImage();
        for (int y=0; y<image.GetHeight(); y++)
        for (int x=0; x<image.GetWidth(); x++)
            image.SetPixel(x,y,new Color(1,1,1,image.GetPixel(x,y).A));
        return _whitePortraits[avatar]=ImageTexture.CreateFromImage(image);
    }
}

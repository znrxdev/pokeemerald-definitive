using Godot;
using Emerald.Application;

/// <summary>Native pixel text window and product pause menu. No domain state owner.</summary>
public partial class CampaignOverlay001 : Control
{
    public string Dialogue {get;set;}="";
    public string DialogueLayoutText {get;set;}="";
    public bool DialogueVisible {get;set;}
    public bool SourceRecoveryNarration005 { get; set; }
    private SourceMenuArt001? _recoveryFont005;
    public bool? ChoiceYes {get;set;}
    public AuthoredChoiceSnapshot? AuthoredChoice { get; set; }
    public IReadOnlyList<string>? SaveInfo013 {get;set;}
    public bool MenuVisible {get;set;}
    public bool ShowControls {get;set;}
    public int Selection {get;set;}
    public GameOptions Options {get;set;}=new();
    public GameKeyBindings001 Bindings {get;set;}=new();
    private SourceBitmapFont066 _font=null!;private NativeWindow001 _window=null!;
    public override void _Ready(){Size=new(240,160);MouseFilter=MouseFilterEnum.Ignore;TextureFilter=TextureFilterEnum.Nearest;_font=new();_window=new();}
    private void Text(string value,int x,int y,int width)=>_font.Draw(this,BattleLayout001.Fit(value,width,_font.Measure),x,y);
    private void Cursor102(int x,int y)
    {
        var art=_recoveryFont005??=new();
        art.Selector(this,x,y,art.Color("StandardMenuPalette",2),art.Color("StandardMenuPalette",3));
    }
    public override void _Draw()
    {
        if(_font is null)return;
        if (DialogueVisible && SourceRecoveryNarration005)
        {
            _recoveryFont005 ??= new();
            DrawRect(new(0, 0, 240, 160), Colors.Black);
            _recoveryFont005.Text(this, Dialogue, 2, 48, "normal", new Color("ffffff"), new Color("525252"));
            return;
        }
        if(DialogueVisible)
        {
            if(SaveInfo013 is {} rows)
            {
                _window.Draw(this,new(0,0,144,15+rows.Count*16),Options.WindowFrame);
                for(int i=0;i<rows.Count;i++)Text(rows[i],9,7+i*16,126);
            }
            _window.Draw(this,new(0,112,240,48),Options.WindowFrame);
            var lines=new List<string>();foreach(string paragraph in Dialogue.Replace("\f","\n").Split('\n'))
            {string line="";foreach(string word in paragraph.Split(' ',StringSplitOptions.RemoveEmptyEntries)){if(_font.Measure(line.Length==0?word:line+" "+word)>220){lines.Add(line);line="";}line=line.Length==0?word:line+" "+word;}lines.Add(line);}
            var visible=lines.TakeLast(2).ToArray();int count=Math.Clamp(FrontendCanvas001.Wrap(DialogueLayoutText.Length==0?Dialogue:DialogueLayoutText,220,_font.Measure).Length,1,2);
            int top=120+(32-count*16)/2;for(int i=0;i<visible.Length;i++)Text(visible[i],9,top+i*16,222);
            if (AuthoredChoice is { } choice)
            {
                int width = Math.Clamp(choice.Options.Max(option => _font.Measure(option.Label)) + 30, 76, 235);
                int height = 12 + 16 * choice.Options.Count;
                int x = 238 - width;
                int y = 109 - height;
                _window.Draw(this, new(x, y, width, height), Options.WindowFrame);
                for (int i = 0; i < choice.Options.Count; i++)
                    Text(choice.Options[i].Label, x + 21, y + 5 + 16 * i, width - 28);
                Cursor102(x + 9, y + 5 + 16 * choice.Selection);
            }
            else if(ChoiceYes is {} yes)
            {
                _window.Draw(this,new(162,65,76,44),Options.WindowFrame);
                Text("YES",183,70,46);Text("NO",183,86,46);
                Cursor102(171,yes?70:86);
            }
        }
        if(!MenuVisible)return;
        if(ShowControls)
        {
            _window.Draw(this,new(22,1,216,158),Options.WindowFrame);Text("CONTROLS",36,7,190);
            var actions=Enum.GetValues<GameAction001>();for(int i=0;i<actions.Length;i++){int y=24+i*12;Text(actions[i].ToString().ToUpperInvariant(),36,y,96);Text(Bindings.KeyFor(actions[i]).ToUpperInvariant(),142,y,78);}return;
        }
        _window.Draw(this,new(109,5,129,79),Options.WindowFrame);string[] choices=["CONTINUE","SAVE","CONTROLS"];
        for(int i=0;i<choices.Length;i++){if(i==Selection)Cursor102(119,12+i*21);Text(choices[i],131,12+i*21,96);}
    }
}

using Godot;
using Emerald.Application;

/// <summary>Native pixel text window and product pause menu. No domain state owner.</summary>
public partial class CampaignOverlay001 : Control
{
    public string Dialogue {get;set;}="";
    public bool DialogueVisible {get;set;}
    public bool? ChoiceYes {get;set;}
    public bool MenuVisible {get;set;}
    public bool ShowControls {get;set;}
    public int Selection {get;set;}
    public GameOptions Options {get;set;}=new();
    public GameKeyBindings001 Bindings {get;set;}=new();
    private SourceBitmapFont066 _font=null!;private NativeWindow001 _window=null!;
    public override void _Ready(){Size=new(240,160);MouseFilter=MouseFilterEnum.Ignore;TextureFilter=TextureFilterEnum.Nearest;_font=new();_window=new();}
    private void Text(string value,int x,int y,int width)=>_font.Draw(this,BattleLayout001.Fit(value,width,_font.Measure),x,y);
    public override void _Draw()
    {
        if(_font is null)return;
        if(DialogueVisible)
        {
            _window.Draw(this,new(0,112,240,48),Options.WindowFrame);
            var lines=new List<string>();foreach(string paragraph in Dialogue.Replace("\f","\n").Split('\n'))
            {string line="";foreach(string word in paragraph.Split(' ',StringSplitOptions.RemoveEmptyEntries)){if(_font.Measure(line.Length==0?word:line+" "+word)>220){lines.Add(line);line="";}line=line.Length==0?word:line+" "+word;}lines.Add(line);}
            var visible=lines.TakeLast(2).ToArray();for(int i=0;i<visible.Length;i++)Text(visible[i],9,116+i*16,222);
            if(ChoiceYes is {} yes){_window.Draw(this,new(162,65,76,44),Options.WindowFrame);Text((yes?">":" ")+"YES",173,70,56);Text((!yes?">":" ")+"NO",173,86,56);}
        }
        if(!MenuVisible)return;
        if(ShowControls)
        {
            _window.Draw(this,new(22,1,216,158),Options.WindowFrame);Text("CONTROLS",36,7,190);
            var actions=Enum.GetValues<GameAction001>();for(int i=0;i<actions.Length;i++){int y=24+i*12;Text(actions[i].ToString().ToUpperInvariant(),36,y,96);Text(Bindings.KeyFor(actions[i]).ToUpperInvariant(),142,y,78);}return;
        }
        _window.Draw(this,new(109,5,129,79),Options.WindowFrame);string[] choices=["CONTINUE","SAVE","CONTROLS"];
        for(int i=0;i<choices.Length;i++){if(i==Selection)Text(">",119,12+i*21,8);Text(choices[i],131,12+i*21,96);}
    }
}

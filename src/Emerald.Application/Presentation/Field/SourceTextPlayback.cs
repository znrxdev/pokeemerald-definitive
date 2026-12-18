using System.Text;
using System.Text.RegularExpressions;
namespace Emerald.Application;

/// <summary>Reloj de texto fuente: velocidad y PAUSE N; no consume RNG ni depende de FPS de render.</summary>
public sealed class SourceTextPlayback
{
    private readonly List<(int Position,int Ticks,string? Sound)> _controls=[];
    private int _nextControl,_clock;
    private Action<string>? _playSound;
    public string Text{get;private set;}="";
    public int VisibleCharacters{get;private set;}
    public int PauseRemaining{get;private set;}
    public bool Complete=>VisibleCharacters==Text.Length&&PauseRemaining==0&&_nextControl==_controls.Count;
    public void Load(string text,Action<string>? playSound=null)
    {
        // Parse before publishing: unsupported controls must not corrupt the current page.
        var controls=new List<(int Position,int Ticks,string? Sound)>();
        var plain=new StringBuilder();int cursor=0;
        foreach(Match m in Regex.Matches(text,@"\{([^{}]+)\}"))
        {
            plain.Append(text,cursor,m.Index-cursor);
            string token=m.Groups[1].Value;
            if(token.StartsWith("PAUSE ",StringComparison.Ordinal)&&int.TryParse(token[6..],out int ticks)&&ticks>=0)
                controls.Add((plain.Length,ticks,null));
            else if(Regex.IsMatch(token,@"^PLAY_SE SE_[A-Z0-9_]+$")&&playSound is not null)
                controls.Add((plain.Length,0,token[8..]));
            else throw new NotSupportedException("Unsupported source text control token: "+m.Value);
            cursor=m.Index+m.Length;
        }
        plain.Append(text,cursor,text.Length-cursor);
        _controls.Clear();_controls.AddRange(controls);_nextControl=_clock=0;
        VisibleCharacters=PauseRemaining=0;_playSound=playSound;Text=plain.ToString();
    }
    public void RevealToNextPause()
    {
        if(PauseRemaining>0)return;
        while(_nextControl<_controls.Count)
        {
            var control=_controls[_nextControl];VisibleCharacters=Math.Max(VisibleCharacters,control.Position);
            if(control.Sound is {} sound){_playSound!(sound);_nextControl++;}
            else{PauseRemaining=control.Ticks;_nextControl++;return;}
        }
        VisibleCharacters=Text.Length;
    }
    public void Tick(GameOptions options)
    {
        if (options.TextSpeed == TextSpeed.Instant) VisibleCharacters = Text.Length;
        if(PauseRemaining>0){PauseRemaining--;return;}
        while(_nextControl<_controls.Count&&VisibleCharacters>=_controls[_nextControl].Position)
        {
            var control=_controls[_nextControl];
            if(control.Sound is {} sound){_playSound!(sound);_nextControl++;}
            else{PauseRemaining=control.Ticks;_nextControl++;return;}
        }
        if(options.TextSpeed==TextSpeed.Instant){RevealToNextPause();return;}
        if(++_clock>=options.CharacterDelay){_clock=0;VisibleCharacters=Math.Min(VisibleCharacters+1,Text.Length);}
    }
}

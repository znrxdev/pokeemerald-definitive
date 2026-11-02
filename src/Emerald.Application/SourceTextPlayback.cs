using System.Text;
using System.Text.RegularExpressions;
namespace Emerald.Application;

/// <summary>Reloj de texto fuente: velocidad y PAUSE N; no consume RNG ni depende de FPS de render.</summary>
public sealed class SourceTextPlayback
{
    private readonly List<(int Position,int Ticks)> _pauses=[];
    private int _nextPause,_clock;
    public string Text{get;private set;}="";
    public int VisibleCharacters{get;private set;}
    public int PauseRemaining{get;private set;}
    public bool Complete=>VisibleCharacters==Text.Length&&PauseRemaining==0&&_nextPause==_pauses.Count;
    public void Load(string text)
    {
        _pauses.Clear();_nextPause=0;_clock=0;VisibleCharacters=0;PauseRemaining=0;
        var plain=new StringBuilder();int cursor=0;
        foreach(Match m in Regex.Matches(text,@"\{PAUSE (\d+)\}"))
        {plain.Append(text,cursor,m.Index-cursor);_pauses.Add((plain.Length,int.Parse(m.Groups[1].Value)));cursor=m.Index+m.Length;}
        plain.Append(text,cursor,text.Length-cursor);Text=plain.ToString();
        if(Regex.IsMatch(Text,@"\{[A-Z_]+(?: [^}]*)?\}"))throw new NotSupportedException("Unsupported source text control token.");
    }
    public void RevealToNextPause()
    {
        if(PauseRemaining>0)return;
        if(_nextPause<_pauses.Count)
        {VisibleCharacters=_pauses[_nextPause].Position;PauseRemaining=_pauses[_nextPause++].Ticks;}
        else VisibleCharacters=Text.Length;
    }
    public void Tick(GameOptions options)
    {
        if(PauseRemaining>0){PauseRemaining--;return;}
        if(_nextPause<_pauses.Count&&VisibleCharacters>=_pauses[_nextPause].Position)
        {PauseRemaining=_pauses[_nextPause++].Ticks;return;}
        if(options.TextSpeed==TextSpeed.Instant){RevealToNextPause();return;}
        if(++_clock>=options.CharacterDelay){_clock=0;VisibleCharacters=Math.Min(VisibleCharacters+1,Text.Length);}
    }
}

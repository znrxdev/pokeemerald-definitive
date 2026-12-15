namespace Emerald.Application;

public enum StartupScene { Copyright, Sky, Riders, Legends, Rayquaza, Complete }
/// <summary>Edition presentation timeline at the existing60Hz clock. No world, RNG, party or save writes.</summary>
public sealed class StartupSequence
{
    public int TickCount {get;private set;}
    public const int Duration=960;
    public StartupScene Scene=>TickCount switch{<90=>StartupScene.Copyright,<270=>StartupScene.Sky,<510=>StartupScene.Riders,<750=>StartupScene.Legends,<Duration=>StartupScene.Rayquaza,_=>StartupScene.Complete};
    public void Tick(){if(TickCount<Duration)TickCount++;}
    public void Skip()=>TickCount=Duration;
    internal void Reset()=>TickCount=0;
}

public sealed class NamingKeyboard
{
    private static readonly string[] Pages=["ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789","abcdefghijklmnopqrstuvwxyz0123456789"];
    public string Name {get;private set;}="";
    public int Column {get;private set;}
    public int Row {get;private set;}
    public int Page {get;private set;}
    public string Characters=>Pages[Page];
    public bool CompleteRequested {get;private set;}
    public void Move(int dx,int dy){Column=(Column+dx+9)%9;Row=(Row+dy+5)%5;CompleteRequested=false;}
    public bool Type(char value){CompleteRequested=false;if(Name.Length==7||!char.IsLetterOrDigit(value))return false;Name+=value;return true;}
    public void Backspace(){CompleteRequested=false;if(Name.Length>0)Name=Name[..^1];}
    public void TogglePage()=>Page^=1;
    public bool Confirm()
    {
        if(Row<4)return Type(Characters[Row*9+Column]);
        if(Column<3){Backspace();return true;}if(Column<6){TogglePage();return true;}
        return Submit();
    }
    public bool Submit()=>CompleteRequested=Name.Length is >=1 and <=7;
    public void Reset(string name=""){Name="";foreach(char c in name)Type(c);Column=Row=Page=0;CompleteRequested=false;}
}

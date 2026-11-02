using Godot;
using Emerald.Application;
using System.Text.Json;

/// <summary>Original source clock artwork; Application alone edits/persists time.</summary>
public partial class ClockOverlay066 : Control
{
    private WallClockSnapshot? _snapshot;
    private int _gender;
    private readonly Dictionary<string,Texture2D> _textures=[];
    private int[][] _offsets=[];
    private SourceBitmapFont066 _font=null!;
    private NativeWindow001 _window=null!;
    public override void _Ready()
    {
        MouseFilter=MouseFilterEnum.Ignore;TextureFilter=TextureFilterEnum.Nearest;
        _offsets=JsonSerializer.Deserialize<int[][]>(Godot.FileAccess.GetFileAsString("res://WorldPresentation001/hand-coordinates.json"))!;
        _font=new();_window=new();
    }
    public void Present(WallClockSnapshot? snapshot,int gender=0){_snapshot=snapshot;_gender=gender;Visible=snapshot is not null;QueueRedraw();}
    private Texture2D Texture(string name)
    {
        string key=(_gender==0?"male":"female")+"-"+name;
        if(!_textures.TryGetValue(key,out var image))_textures[key]=image=GD.Load<Texture2D>("res://WorldPresentation001/clock-"+key+".png")??throw new InvalidDataException("Original clock asset missing.");
        return image;
    }
    public override void _Draw()
    {
        if(_snapshot is not{} s)return;
        DrawTexture(Texture(s.ViewOnly?"view":"start"),Vector2.Zero);
        Hand("minute",s.MinuteAngle);Hand("hour",s.HourAngle);
        bool pm=s.Hours>=12;Indicator("am",pm?135:90);Indicator("pm",pm?90:45);
        _font.Draw(this,s.ViewOnly?"CANCEL":"CONFIRM",194,129);
        if(s.Phase=="Confirming")
        {
            _window.Draw(this,new(0,120,240,40));_font.Draw(this,"Is this the correct time?",12,130);
            _window.Draw(this,new(184,64,56,48));
            _font.Draw(this,(s.Yes?"> ":"  ")+"YES\n"+(!s.Yes?"> ":"  ")+"NO",190,69);
        }
    }
    private void Hand(string name,int degrees)
    {
        int angle=(degrees%360+360)%360;var offset=_offsets[angle];
        DrawSetTransform(new Vector2(120+offset[0],80+offset[1]),angle*MathF.PI/180);
        DrawTexture(Texture(name),new(-32,-32));DrawSetTransform(Vector2.Zero);
    }
    private void Indicator(string name,int degrees)
    {
        float radians=degrees*MathF.PI/180;
        DrawTexture(Texture(name),new(112+(int)(MathF.Cos(radians)*30),72+(int)(MathF.Sin(radians)*30)));
    }
}

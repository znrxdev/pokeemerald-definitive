using Godot;
using Emerald.Application;

/// <summary>Functional clock presentation; hand art/fades remain a documented source fidelity gap.</summary>
public partial class ClockOverlay066 : Control
{
    private WallClockSnapshot? _snapshot;
    public override void _Ready(){MouseFilter=MouseFilterEnum.Ignore;TextureFilter=TextureFilterEnum.Nearest;}
    public void Present(WallClockSnapshot? snapshot){_snapshot=snapshot;Visible=snapshot is not null;QueueRedraw();}
    public override void _Draw()
    {
        if(_snapshot is not {} s)return;
        DrawRect(new(0,0,240,160),new Color("e8d8b0"));DrawCircle(new(120,67),48,new Color("685848"));DrawCircle(new(120,67),44,new Color("fff8d8"));
        for(int i=0;i<12;i++){float a=i*MathF.PI/6-MathF.PI/2;var d=new Vector2(MathF.Cos(a),MathF.Sin(a));DrawLine(new Vector2(120,67)+d*38,new Vector2(120,67)+d*42,new Color("383838"),1);}
        foreach(var hand in new[]{(s.MinuteAngle,35f),(s.HourAngle,24f)}){float a=hand.Item1*MathF.PI/180-MathF.PI/2;DrawLine(new(120,67),new Vector2(120,67)+new Vector2(MathF.Cos(a),MathF.Sin(a))*hand.Item2,new Color("383838"),2);}
        var font=ThemeDB.FallbackFont;DrawString(font,new(96,126),$"{s.Hours:00}:{s.Minutes:00}",HorizontalAlignment.Left,-1,12,new Color("383838"));
        string line=s.Phase=="Confirming"?$"Is this the correct time?  {(s.Yes?"> YES":"  YES")}  {(!s.Yes?"> NO":"  NO")}":s.ViewOnly?"A / B: close":"Left / Right: adjust     A: confirm";
        DrawString(font,new(8,148),line,HorizontalAlignment.Left,-1,9,new Color("383838"));
    }
}

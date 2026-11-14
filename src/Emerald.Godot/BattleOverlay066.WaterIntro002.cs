using Godot;
using Emerald.Application;

public partial class BattleOverlay066
{
    private readonly Dictionary<string,Texture2D> _introTextures002=[];
    private WaterIntroFrame002? WaterFrame002 => Visual003?.WaterIntroTick002 is {} tick
        &&_snapshot is {Terrain002:CampaignBattleTerrain002.Pond or CampaignBattleTerrain002.Water} view?SourceWaterIntro002.Frame(view.Terrain002,tick):null;
    private Texture2D IntroTexture002(bool foreground)
    {
        string terrain=_snapshot!.Terrain002==CampaignBattleTerrain002.Pond?"pond_water":"water";
        string name=terrain+(foreground?"-entry":"-full");
        if(!_introTextures002.TryGetValue(name,out var texture))
            _introTextures002[name]=texture=GD.Load<Texture2D>("res://BattleOriginal008/"+name+".png")
                ??throw new InvalidDataException("Original water intro resource missing: "+name);
        return texture;
    }
    private bool DrawWaterBase002()
    {
        if(WaterFrame002 is not {} frame)return false;
        var texture=IntroTexture002(false);
        if(NativeSendOut002 is { } release)
            texture=_capturePalette008.Texture(texture,release.Frame.Ball.BackgroundPalette,31);
        for(int y=0;y<160;y++)
        {
            int source=((y<80?frame.Displacement:-frame.Displacement)%512+512)%512;
            int first=Math.Min(240,512-source);
            DrawTextureRectRegion(texture,new(0,y,first,1),new(source,y,first,1));
            if(first<240)DrawTextureRectRegion(texture,new(first,y,240-first,1),new(0,y,240-first,1));
        }
        return true;
    }
    private void DrawWaterForeground002()
    {
        if(WaterFrame002 is not {Bg1Visible:true} frame)return;
        var texture=IntroTexture002(true);
        if(NativeSendOut002 is { } release)
            texture=_capturePalette008.Texture(texture,release.Frame.Ball.BackgroundPalette,31);
        var color=new Color(1,1,1,frame.Eva/16f);
        int sourceX=frame.X&255,first=Math.Min(240,256-sourceX);
        for(int y=0;y<160;y++)
        {
            int sourceY=SourceWaterIntro002.ForegroundSourceRow002(y,frame);
            // The unloaded native lower screen block is transparent tile zero.
            if(sourceY>=texture.GetHeight())continue;
            DrawTextureRectRegion(texture,new(0,y,first,1),new(sourceX,sourceY,first,1),color);
            if(first<240)DrawTextureRectRegion(texture,new(first,y,240-first,1),new(0,sourceY,240-first,1),color);
        }
    }
    private bool DrawWaterWindow002()
    {
        if(WaterFrame002 is not {} frame)return false;
        int top=Math.Clamp(frame.Top,0,160),bottom=Math.Clamp(frame.Bottom,0,160);
        if(top>0)DrawRect(new(0,0,240,top),Colors.Black);
        if(bottom<160)DrawRect(new(0,bottom,240,160-bottom),Colors.Black);
        return true;
    }
}

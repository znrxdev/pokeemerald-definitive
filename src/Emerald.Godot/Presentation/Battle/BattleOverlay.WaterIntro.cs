using Godot;
using Emerald.Application;

public partial class BattleOverlay
{
    private WaterIntroFrame? WaterFrame => Visual?.WaterIntroTick is {} tick
        &&_snapshot is {Terrain:CampaignBattleTerrain.Pond or CampaignBattleTerrain.Water} view?SourceWaterIntro.Frame(view.Terrain,tick):null;
    private Texture2D IntroTexture(bool foreground)
    {
        string terrain=_snapshot!.Terrain==CampaignBattleTerrain.Pond?"pond_water":"water";
        string name=terrain+(foreground?"-entry":"-full");
        return Artwork("res://BattleOriginal008/", name);
    }
    private bool DrawWaterBase()
    {
        if(WaterFrame is not {} frame)return false;
        var texture=IntroTexture(false);
        if(NativeSendOut is { } release)
            texture=_capturePalette.Texture(texture,release.Frame.Ball.BackgroundPalette,31);
        for(int y=0;y<160;y++)
        {
            int source=((y<80?frame.Displacement:-frame.Displacement)%512+512)%512;
            int first=Math.Min(240,512-source);
            DrawTextureRectRegion(texture,new(0,y,first,1),new(source,y,first,1));
            if(first<240)DrawTextureRectRegion(texture,new(first,y,240-first,1),new(0,y,240-first,1));
        }
        return true;
    }
    private void DrawWaterForeground()
    {
        if(WaterFrame is not {Bg1Visible:true} frame)return;
        var texture=IntroTexture(true);
        if(NativeSendOut is { } release)
            texture=_capturePalette.Texture(texture,release.Frame.Ball.BackgroundPalette,31);
        var color=new Color(1,1,1,frame.Eva/16f);
        int sourceX=frame.X&255,first=Math.Min(240,256-sourceX);
        for(int y=0;y<160;y++)
        {
            int sourceY=SourceWaterIntro.ForegroundSourceRow(y,frame);
            // The unloaded native lower screen block is transparent tile zero.
            if(sourceY>=texture.GetHeight())continue;
            DrawTextureRectRegion(texture,new(0,y,first,1),new(sourceX,sourceY,first,1),color);
            if(first<240)DrawTextureRectRegion(texture,new(first,y,240-first,1),new(0,sourceY,240-first,1),color);
        }
    }
    private bool DrawWaterWindow()
    {
        if(WaterFrame is not {} frame)return false;
        int top=Math.Clamp(frame.Top,0,160),bottom=Math.Clamp(frame.Bottom,0,160);
        if(top>0)DrawRect(new(0,0,240,top),Colors.Black);
        if(bottom<160)DrawRect(new(0,bottom,240,160-bottom),Colors.Black);
        return true;
    }
}

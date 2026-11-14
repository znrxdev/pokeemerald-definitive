using Emerald.Application;
using Godot;

public partial class BattleOverlay066
{
    private readonly Dictionary<(ulong Image,int PA,int PB,int PC,int PD),Texture2D> _affineReactions002=[];

    private void ClearAffineReactions002()
    {
        foreach(var texture in _affineReactions002.Values)texture.Dispose();
        _affineReactions002.Clear();
    }

    private void DrawAffineReaction002(Texture2D original,int drawX,int drawY,SourceAffinePose002 frame,bool player)
    {
        var palette=PaletteTexture005(original,true);
        var key=(palette.GetInstanceId(),frame.PA,frame.PB,frame.PC,frame.PD);
        if(!_affineReactions002.TryGetValue(key,out var texture))
        {
            using var source=palette.GetImage();
            using var canvas=NativeObjAffineSampler002.Raster(source,64,64,128,128,frame.PA,frame.PB,frame.PC,frame.PD);
            _affineReactions002[key]=texture=ImageTexture.CreateFromImage(canvas);
        }
        // Native DOUBLE changes the canvas, never the source texture or its
        // approved center. The original command window clips destination pixels.
        var position=new Vector2(drawX-32+frame.X,drawY-32+frame.Y);
        base.DrawTexture(texture,position);
        _geometry.Add(new {kind="affine-survivor",player,frame.PA,frame.PB,frame.PC,frame.PD,Canvas=128,
            CenterX=drawX+32+frame.X,CenterY=drawY+32+frame.Y,X=(int)position.X,Y=(int)position.Y});
    }
}

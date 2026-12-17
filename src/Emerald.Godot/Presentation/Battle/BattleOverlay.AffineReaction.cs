using Emerald.Application;
using Godot;

public partial class BattleOverlay
{
    private readonly Dictionary<(ulong Image,int PA,int PB,int PC,int PD),Texture2D> _affineReactions=[];

    private void ClearAffineReactions()
    {
        foreach(var texture in _affineReactions.Values)texture.Dispose();
        _affineReactions.Clear();
    }

    private void DrawAffineReaction(Texture2D original,int drawX,int drawY,SourceAffinePose frame,bool player)
    {
        var palette=PaletteTexture(original,true);
        var key=(palette.GetInstanceId(),frame.PA,frame.PB,frame.PC,frame.PD);
        if(!_affineReactions.TryGetValue(key,out var texture))
        {
            using var source=palette.GetImage();
            using var canvas=NativeObjAffineSampler.Raster(source,64,64,128,128,frame.PA,frame.PB,frame.PC,frame.PD);
            _affineReactions[key]=texture=ImageTexture.CreateFromImage(canvas);
        }
        // Native DOUBLE changes the canvas, never the source texture or its
        // approved center. The original command window clips destination pixels.
        var position=new Vector2(drawX-32+frame.X,drawY-32+frame.Y);
        base.DrawTexture(texture,position);
        _geometry.Add(new {kind="affine-survivor",player,frame.PA,frame.PB,frame.PC,frame.PD,Canvas=128,
            CenterX=drawX+32+frame.X,CenterY=drawY+32+frame.Y,X=(int)position.X,Y=(int)position.Y});
    }
}

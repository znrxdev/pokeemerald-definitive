using Godot;
using Emerald.Application;

public partial class CampaignServicesOverlay001
{
    private readonly Dictionary<int,Rect2I[]> _dexWindows002=[];
    private void DrawDexObjWindow002(PokedexView002 dex,string mode)
    {
        int rotation=SourcePokedexMotion002.WheelRotation(dex.Selection,dex.ScrollOffset);
        if(!_dexWindows002.TryGetValue(rotation,out var runs))
        {
            using var mask=DexTexture("wheel").GetImage();
            if(mask.GetWidth()!=32||mask.GetHeight()!=32)
                throw new InvalidDataException("Original Dex OBJ-window mask must be32x32.");
            var first=SourcePokedexMotion002.Wheel(rotation,0);
            var second=SourcePokedexMotion002.Wheel(rotation,1);
            bool Covers(PokedexWheelPose002 pose,int x,int y)
                =>pose.TrySourcePixel(x,y,out int sx,out int sy)&&mask.GetPixel(sx,sy).A>0;
            var rows=new List<Rect2I>();
            for(int y=0;y<160;y++)
            {
                int start=-1;
                for(int x=0;x<=64;x++)
                {
                    bool covered=x<64&&(Covers(first,x,y)||Covers(second,x,y));
                    if(covered&&start<0)start=x;
                    if(!covered&&start>=0){rows.Add(new(start,y,x-start,1));start=-1;}
                }
            }
            _dexWindows002[rotation]=runs=rows.ToArray();
        }
        var underlay=DexTexture("underlay-r34-"+mode);
        // OBJ_WINDOW disables BG1, not the other layers. Both windows are confined
        // to the native left column; labels/priority0 sprites are rendered later.
        foreach(var run in runs)
        {
            var rect=new Rect2(run.Position,run.Size);
            DrawTextureRectRegion(underlay,rect,rect);
        }
    }
}

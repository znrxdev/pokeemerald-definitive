namespace Emerald.Application;

/// <summary>Integer destination-to-source OBJ sampling. Callback PA/PD are
/// already OAM coefficients; AFFINEANIMCMD callers supply their converted ones.</summary>
public static class SourceObjAffine002
{
    public static (int X, int Y) Sample(int dx, int dy, int pa, int pd, int sourceWidth, int sourceHeight) =>
        Sample(dx,dy,pa,0,0,pd,sourceWidth,sourceHeight);

    public static (int X, int Y) Sample(int dx,int dy,int pa,int pb,int pc,int pd,int sourceWidth,int sourceHeight) =>
        (((pa * dx + pb * dy) >> 8) + sourceWidth / 2,
         ((pc * dx + pd * dy) >> 8) + sourceHeight / 2);
}

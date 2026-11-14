using Emerald.Application;
using Godot;

/// <summary>The existing PC pixel sampler, also suitable for source OBJ canvases.
/// Width/height describe the selected frame, not an atlas's total dimensions.</summary>
public static class NativeObjAffineSampler002
{
    public static Image Raster(Image original, int sourceWidth, int sourceHeight,
        int canvasWidth, int canvasHeight, int pa, int pd) =>
        Raster(original,sourceWidth,sourceHeight,canvasWidth,canvasHeight,pa,0,0,pd);

    public static Image Raster(Image original,int sourceWidth,int sourceHeight,
        int canvasWidth,int canvasHeight,int pa,int pb,int pc,int pd)
    {
        if (sourceWidth <= 0 || sourceHeight <= 0 || canvasWidth <= 0 || canvasHeight <= 0 ||
            sourceWidth > original.GetWidth() || sourceHeight > original.GetHeight() || pa <= 0 || pd <= 0)
            throw new ArgumentOutOfRangeException(nameof(sourceWidth), "Invalid diagonal OBJ sampling boundary.");
        var image = Image.CreateEmpty(canvasWidth, canvasHeight, false, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);
        for (int py = 0; py < canvasHeight; py++)
        for (int px = 0; px < canvasWidth; px++)
        {
            var (sx, sy) = SourceObjAffine002.Sample(px - canvasWidth / 2, py - canvasHeight / 2,
                pa, pb, pc, pd, sourceWidth, sourceHeight);
            if (sx >= 0 && sx < sourceWidth && sy >= 0 && sy < sourceHeight)
                image.SetPixel(px, py, original.GetPixel(sx, sy));
        }
        return image;
    }
}

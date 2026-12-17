namespace Emerald.MapImport;

/// <summary>Pixel layout shared by the base atlas and the timed tile uploads.</summary>
internal static class AtlasPixels
{
    private const int Columns = 32;
    public const int Width = Columns * 8;
    public static int Height(int count) => Math.Max(1, (count + Columns - 1) / Columns) * 8;
    public static int ByteCount(int count) => checked(Width * Height(count) * 4);

    public static void WriteTile(byte[] pixels, int slot, ushort[] palette, ReadOnlySpan<byte> indices)
    {
        int top = slot / Columns * 8;
        int left = slot % Columns * 8;
        for (int y = 0; y < 8; y++)
        {
            int row = ((top + y) * Width + left) * 4;
            for (int x = 0; x < 8; x++)
            {
                byte index = indices[y * 8 + x];
                if (index >= palette.Length)
                    throw new InvalidDataException("Tile index outside its palette.");
                IndexedPalette.WritePixel(pixels.AsSpan(row + x * 4, 4), palette[index], index);
            }
        }
    }
}

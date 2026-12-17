using System.Globalization;

namespace Emerald.MapImport;

/// <summary>Native RGB555 colors shared by tiles, field effects and animation uploads.</summary>
internal static class IndexedPalette
{
    public static ushort[] Read(string text)
    {
        string[] lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length != 19 || lines[0] != "JASC-PAL" || lines[1] != "0100" || lines[2] != "16")
            throw new InvalidDataException("Expected a 16-color JASC palette.");

        var colors = new ushort[16];
        for (int i = 0; i < colors.Length; i++)
        {
            string[] channels = lines[i + 3].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (channels.Length != 3)
                throw new InvalidDataException($"Expected three channels for palette entry {i}.");
            colors[i] = (ushort)(Channel(channels[0]) | Channel(channels[1]) << 5 | Channel(channels[2]) << 10);
        }
        return colors;
    }

    private static int Channel(string text)
    {
        if (!byte.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte channel))
            throw new InvalidDataException("Invalid palette channel.");
        return channel >> 3;
    }

    public static byte Expand5(int value) => (byte)((value << 3) | (value >> 2));

    public static void WritePixel(Span<byte> rgba, ushort color, int index)
    {
        // Preserve all three channels even for the transparent palette entry.
        rgba[0] = Expand5(color & 31);
        rgba[1] = Expand5((color >> 5) & 31);
        rgba[2] = Expand5((color >> 10) & 31);
        rgba[3] = index == 0 ? (byte)0 : (byte)255;
    }
}

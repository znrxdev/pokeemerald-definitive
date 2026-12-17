using Emerald.MapImport;

internal static class PngChecks
{
    public static void Run()
    {
        // Independent 3x5 packed 4bpp fixture (Python zlib). Rows use filters 0 through 4.
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAMAAAAFBAMAAAByX0uRAAAAMFBMVEUAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAABaPxwLAAAAF0lEQVR4nGMQMmB0lWYyNmDOV2YxFgIADdMB5yBI/cUAAAAASUVORK5CYII=");
        var sheet = PngCodec.ReadIndexed(png);
        if (sheet.Width != 3 || sheet.Height != 5 ||
            !sheet.Indices.SequenceEqual(Enumerable.Range(1, 15).Select(i => (byte)i)))
            throw new InvalidDataException("PNG filtering or packed row padding changed.");

        Reject(() => PngCodec.ReadIndexed(png[..^12]));
        Reject(() => PngCodec.ReadIndexed([.. png, 0]));
        Reject(() => PngCodec.ReadIndexed([.. png[..33], .. png[8..]]));
        Reject(() => PngCodec.ReadIndexed(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAMAAAAFBAMAAAByX0uRAAAAMFBMVEUAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAABaPxwLAAAAGElEQVR4nGMQMmB0lWYyNmDOV2YxFmIAAA+6AefZyS16AAAAAElFTkSuQmCC")));
        png[^1] ^= 1;
        Reject(() => PngCodec.ReadIndexed(png));

        var strip = new IndexedImage(16, 8, new byte[128]);
        Reject(() => strip.TilePixel(0, 8, 0));
        Reject(() => strip.TilePixel(1, 0, -1));
        Reject(() => PngCodec.FrameRgba(sheet, [0], 0, 0, 1, 1));
        Reject(() => PngCodec.FrameRgba(sheet, [0], 3, 0, 1, 1));

        const string header = "JASC-PAL\n0100\n16\n";
        string black = string.Concat(Enumerable.Repeat("0 0 0\n", 13));
        ushort[] palette = MapImporter.ReadPalette(header + black + "248 0 0\n0 248 0\n0 0 248\n");
        palette[0] = 31 | (5 << 5) | (1 << 10);
        byte[] rgba = PngCodec.FrameRgba(new IndexedImage(4, 1, [0, 13, 14, 15]), palette, 0, 0, 4, 1);
        byte[] expected = [255, 41, 8, 0, 255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255];
        if (!rgba.SequenceEqual(expected))
            throw new InvalidDataException("RGB555 channel order, transparency or expansion changed.");
        Reject(() => MapImporter.ReadPalette(header + black + "0 0 0\n0 0 0\n256 0 0\n"));
        Reject(() => MapImporter.ReadPalette(header + black + "0 0 0\n0 0 0\nbad 0 0\n"));
    }

    private static void Reject(Action action)
    {
        try
        {
            action();
        }
        catch (InvalidDataException)
        {
            return;
        }
        throw new InvalidOperationException("Malformed graphics fixture was accepted.");
    }
}

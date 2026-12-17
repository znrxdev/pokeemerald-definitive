using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Emerald.MapImport;

public sealed record IndexedImage(int Width, int Height, byte[] Indices)
{
    public int TileCount => checked(Width * Height / 64);

    public byte TilePixel(int tile, int x, int y)
    {
        if (Width % 8 != 0 || Height % 8 != 0 || (uint)tile >= TileCount || (uint)x >= 8 || (uint)y >= 8)
            throw new InvalidDataException("Invalid 8x8 tile coordinate.");

        int columns = Width / 8;
        int row = tile / columns * 8 + y;
        int column = tile % columns * 8 + x;
        return Indices[row * Width + column];
    }
}

/// <summary>Conserva los índices de la hoja original para aplicar la paleta de juego.</summary>
public static class PngCodec
{
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];

    public static IndexedImage ReadIndexed(byte[] bytes, int maximumIndex = 15, bool allowInvertedGrayscale4Bpp = false)
    {
        if (!bytes.AsSpan().StartsWith(Signature))
            throw new InvalidDataException("Not a PNG.");

        int offset = Signature.Length;
        int width = 0, height = 0, depth = 0;
        bool grayscale = false;
        using var compressed = new MemoryStream();
        while (bytes.Length - offset >= 12)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(offset, 4));
            if (length < 0 || length > bytes.Length - offset - 12)
                throw new InvalidDataException("Truncated PNG chunk.");

            string type = Encoding.ASCII.GetString(bytes, offset + 4, 4);
            var data = bytes.AsSpan(offset + 8, length);
            uint expected = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset + 8 + length, 4));
            if (Crc(bytes.AsSpan(offset + 4, length + 4)) != expected)
                throw new InvalidDataException("PNG CRC mismatch.");
            if (width == 0 && type != "IHDR")
                throw new InvalidDataException("Missing PNG header.");
            offset += length + 12;

            switch (type)
            {
                case "IHDR":
                    if (length != 13 || width != 0)
                        throw new InvalidDataException("Invalid or duplicate IHDR.");
                    width = BinaryPrimitives.ReadInt32BigEndian(data);
                    height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                    depth = data[8];
                    grayscale = data[9] == 0 && depth == 4 && maximumIndex == 15 && allowInvertedGrayscale4Bpp;
                    if (width is < 1 or > 8192 || height is < 1 or > 8192 || depth is not (1 or 2 or 4 or 8) ||
                        maximumIndex is not (15 or 255) || (data[9] != 3 && !grayscale) ||
                        data[10] != 0 || data[11] != 0 || data[12] != 0)
                        throw new InvalidDataException("Only reviewed non-interlaced indexed PNG is supported.");
                    break;
                case "IDAT":
                    compressed.Write(data);
                    break;
                case "IEND":
                    if (length != 0 || compressed.Length == 0 || offset != bytes.Length)
                        throw new InvalidDataException("Invalid PNG ending.");
                    compressed.Position = 0;
                    return ReadScanlines(compressed, width, height, depth, maximumIndex, grayscale);
            }
        }
        throw new InvalidDataException("PNG is missing required structure.");
    }

    private static IndexedImage ReadScanlines(Stream compressed, int width, int height, int depth, int maximumIndex, bool grayscale)
    {
        int stride = (width * depth + 7) / 8;
        int mask = (1 << depth) - 1;
        var previous = new byte[stride];
        var current = new byte[stride];
        var indices = new byte[width * height];
        using var zip = new ZLibStream(compressed, CompressionMode.Decompress);
        for (int y = 0; y < height; y++)
        {
            int filter = zip.ReadByte();
            if (filter is < 0 or > 4)
                throw new InvalidDataException("Missing or unknown PNG filter.");
            if (zip.ReadAtLeast(current, stride, throwOnEndOfStream: false) != stride)
                throw new InvalidDataException("Truncated PNG scanline.");

            // All supported formats have one packed byte per filter step.
            for (int i = 0; i < stride; i++)
            {
                int left = i == 0 ? 0 : current[i - 1];
                int up = previous[i];
                int predictor = filter switch
                {
                    1 => left,
                    2 => up,
                    3 => (left + up) / 2,
                    4 => Paeth(left, up, i == 0 ? 0 : previous[i - 1]),
                    _ => 0
                };
                current[i] = unchecked((byte)(current[i] + predictor));
            }

            for (int x = 0; x < width; x++)
            {
                int bit = x * depth;
                int index = (current[bit / 8] >> (8 - depth - bit % 8)) & mask;
                if (index > maximumIndex)
                    throw new InvalidDataException("PNG contains indices outside the requested bitplane.");
                // gbagfx: grayscale white becomes transparent index zero.
                indices[y * width + x] = (byte)(grayscale ? 15 - index : index);
            }
            (previous, current) = (current, previous);
        }
        if (zip.ReadByte() != -1)
            throw new InvalidDataException("Unexpected PNG scanline size.");
        return new(width, height, indices);
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    public static byte[] FrameRgba(IndexedImage image, ushort[] palette, int x, int y, int width, int height)
    {
        if (x < 0 || y < 0 || width < 1 || height < 1 || (long)x + width > image.Width ||
            (long)y + height > image.Height || (long)image.Width * image.Height != image.Indices.Length)
            throw new InvalidDataException("Frame lies outside source indexed sheet.");

        var rgba = new byte[checked(width * height * 4)];
        for (int row = 0; row < height; row++)
        {
            for (int column = 0; column < width; column++)
            {
                int index = image.Indices[(y + row) * image.Width + x + column];
                if (index >= palette.Length)
                    throw new InvalidDataException("Source palette index out of range.");
                int pixel = (row * width + column) * 4;
                IndexedPalette.WritePixel(rgba.AsSpan(pixel, 4), palette[index], index);
            }
        }
        return rgba;
    }

    public static byte[] WriteRgba(int width, int height, byte[] rgba)
    {
        if (width < 1 || height < 1 || rgba.Length != checked(width * height * 4))
            throw new ArgumentException("RGBA size mismatch.", nameof(rgba));

        using var output = new MemoryStream();
        output.Write(Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4, 4), height);
        header[8] = 8;
        header[9] = 6;
        Chunk(output, "IHDR", header);

        using var compressed = new MemoryStream();
        using (var zip = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            for (int y = 0; y < height; y++)
            {
                zip.WriteByte(0);
                zip.Write(rgba, y * width * 4, width * 4);
            }
        }
        Chunk(output, "IDAT", compressed.ToArray());
        Chunk(output, "IEND", []);
        return output.ToArray();
    }

    private static void Chunk(Stream output, string type, byte[] data)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
        output.Write(word);
        byte[] chunk = [.. Encoding.ASCII.GetBytes(type), .. data];
        output.Write(chunk);
        BinaryPrimitives.WriteUInt32BigEndian(word, Crc(chunk));
        output.Write(word);
    }

    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint value = 0xffffffff;
        foreach (byte b in bytes)
        {
            value ^= b;
            for (int i = 0; i < 8; i++)
                value = (value >> 1) ^ ((value & 1) != 0 ? 0xedb88320u : 0);
        }
        return ~value;
    }
}

using System.Buffers.Binary;
using System.IO.Compression;

namespace Emerald.Content;

public sealed record ForgeImage(int Width, int Height, byte[] Rgba);

/// <summary>Reads the non-interlaced PNG formats used by Forge and the existing atlas exporter.</summary>
public static class ForgePng
{
    private const int MaxPixels = 4096 * 4096;
    private static ReadOnlySpan<byte> Signature => [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(CrcEntry).ToArray();

    public static ForgeImage Read(byte[] bytes)
    {
        if (!bytes.AsSpan().StartsWith(Signature)) throw new InvalidDataException("Expected a PNG image.");
        using var compressed = new MemoryStream();
        int width = 0, height = 0, color = 0, depth = 0;
        byte[]? palette = null, transparency = null;
        bool ended = false;
        int offset = Signature.Length;
        while (offset <= bytes.Length - 12)
        {
            int size = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(offset, 4));
            if (size < 0 || size > bytes.Length - offset - 12)
                throw new InvalidDataException("Truncated PNG chunk.");
            var chunk = bytes.AsSpan(offset + 4, size + 4);
            var type = chunk[..4];
            var payload = chunk[4..];
            if (Crc(chunk) != BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset + 8 + size, 4)))
                throw new InvalidDataException("PNG checksum mismatch.");
            if (offset == Signature.Length)
            {
                if (!type.SequenceEqual("IHDR"u8) || size != 13) throw new InvalidDataException("Missing PNG header.");
                width = BinaryPrimitives.ReadInt32BigEndian(payload);
                height = BinaryPrimitives.ReadInt32BigEndian(payload[4..]);
                ValidateSize(width, height);
                depth = payload[8];
                color = payload[9];
                bool supported = color == 3 ? depth is 1 or 2 or 4 or 8 : depth == 8 && color is 0 or 2 or 4 or 6;
                if (!supported || payload[10] != 0 || payload[11] != 0 || payload[12] != 0)
                    throw new InvalidDataException("Use non-interlaced RGB, RGBA, indexed or 8-bit grayscale PNG.");
            }
            else if (type.SequenceEqual("PLTE"u8)) palette = payload.ToArray();
            else if (type.SequenceEqual("tRNS"u8)) transparency = payload.ToArray();
            else if (type.SequenceEqual("IDAT"u8)) compressed.Write(payload);
            else if (type.SequenceEqual("IEND"u8))
            {
                ended = size == 0;
                break;
            }
            else if ((type[0] & 32) == 0) throw new InvalidDataException("Unsupported critical PNG chunk.");
            offset += size + 12;
        }
        if (!ended || compressed.Length == 0) throw new InvalidDataException("Incomplete PNG image.");
        if (color == 3 && (palette is null || palette.Length is < 3 or > 768 || palette.Length % 3 != 0))
            throw new InvalidDataException("Invalid PNG palette.");
        if (transparency is not null && !(color switch
        {
            0 => transparency.Length == 2,
            2 => transparency.Length == 6,
            3 => transparency.Length <= palette!.Length / 3,
            _ => false
        })) throw new InvalidDataException("Invalid PNG transparency.");

        int channels = color switch { 2 => 3, 4 => 2, 6 => 4, _ => 1 };
        int stride = (width * depth * channels + 7) / 8;
        var previous = new byte[stride];
        var current = new byte[stride];
        var rgba = new byte[width * height * 4];
        compressed.Position = 0;
        using var zlib = new ZLibStream(compressed, CompressionMode.Decompress);
        for (int y = 0; y < height; y++)
        {
            int filter = zlib.ReadByte();
            if (filter is < 0 or > 4) throw new InvalidDataException("Invalid PNG scanline.");
            zlib.ReadExactly(current);
            for (int i = 0; i < stride; i++)
            {
                int left = i >= channels ? current[i - channels] : 0, up = previous[i];
                int corner = i >= channels ? previous[i - channels] : 0;
                int predictor = filter switch
                {
                    1 => left, 2 => up, 3 => (left + up) / 2, 4 => Paeth(left, up, corner), _ => 0
                };
                current[i] = unchecked((byte)(current[i] + predictor));
            }
            for (int x = 0; x < width; x++)
            {
                var dst = rgba.AsSpan((y * width + x) * 4, 4);
                int source = x * channels;
                dst[3] = 255;
                switch (color)
                {
                    case 3:
                        int bit = x * depth;
                        int index = (current[bit / 8] >> (8 - depth - bit % 8)) & ((1 << depth) - 1);
                        if (index >= palette!.Length / 3) throw new InvalidDataException("PNG palette index out of range.");
                        palette.AsSpan(index * 3, 3).CopyTo(dst);
                        if (transparency is not null && index < transparency.Length) dst[3] = transparency[index];
                        break;
                    case 0 or 4:
                        dst[..3].Fill(current[source]);
                        if (color == 4) dst[3] = current[source + 1];
                        else if (transparency is not null && current[source] == BinaryPrimitives.ReadUInt16BigEndian(transparency))
                            dst[3] = 0;
                        break;
                    default:
                        current.AsSpan(source, channels).CopyTo(dst);
                        if (transparency is not null &&
                            dst[0] == BinaryPrimitives.ReadUInt16BigEndian(transparency) &&
                            dst[1] == BinaryPrimitives.ReadUInt16BigEndian(transparency.AsSpan(2)) &&
                            dst[2] == BinaryPrimitives.ReadUInt16BigEndian(transparency.AsSpan(4))) dst[3] = 0;
                        break;
                }
            }
            (previous, current) = (current, previous);
        }
        if (zlib.ReadByte() != -1) throw new InvalidDataException("PNG has extra pixel data.");
        return new(width, height, rgba);
    }

    public static byte[] Write(ForgeImage image)
    {
        ValidateSize(image.Width, image.Height);
        if (image.Rgba.Length != image.Width * image.Height * 4) throw new ArgumentException("Invalid RGBA buffer.", nameof(image));
        using var output = new MemoryStream();
        output.Write(Signature);
        Span<byte> header = stackalloc byte[13];
        header.Clear();
        BinaryPrimitives.WriteInt32BigEndian(header, image.Width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], image.Height);
        header[8] = 8;
        header[9] = 6;
        WriteChunk(output, "IHDR"u8, header);
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            int stride = image.Width * 4;
            for (int y = 0; y < image.Height; y++)
            {
                zlib.WriteByte(0);
                zlib.Write(image.Rgba.AsSpan(y * stride, stride));
            }
        }
        WriteChunk(output, "IDAT"u8, compressed.GetBuffer().AsSpan(0, (int)compressed.Length));
        WriteChunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> payload)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word, payload.Length);
        output.Write(word);
        output.Write(type);
        output.Write(payload);
        var checksum = UpdateCrc(UpdateCrc(uint.MaxValue, type), payload) ^ uint.MaxValue;
        BinaryPrimitives.WriteUInt32BigEndian(word, checksum);
        output.Write(word);
    }

    private static void ValidateSize(int width, int height)
    {
        if (width is < 1 or > 4096 || height is < 1 or > 4096 || (long)width * height > MaxPixels)
            throw new InvalidDataException("Image dimensions must be between 1 and 4096 pixels.");
    }

    private static int Paeth(int left, int up, int corner)
    {
        int estimate = left + up - corner, a = Math.Abs(estimate - left), b = Math.Abs(estimate - up), c = Math.Abs(estimate - corner);
        return a <= b && a <= c ? left : b <= c ? up : corner;
    }

    private static uint CrcEntry(int index)
    {
        uint value = (uint)index;
        for (int i = 0; i < 8; i++) value = (value >> 1) ^ ((value & 1) == 0 ? 0u : 0xedb88320u);
        return value;
    }

    private static uint Crc(ReadOnlySpan<byte> bytes) => UpdateCrc(uint.MaxValue, bytes) ^ uint.MaxValue;
    private static uint UpdateCrc(uint value, ReadOnlySpan<byte> bytes)
    {
        foreach (byte next in bytes) value = (value >> 8) ^ CrcTable[(value ^ next) & 255];
        return value;
    }
}

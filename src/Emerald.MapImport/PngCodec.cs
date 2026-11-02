using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Emerald.MapImport;

public sealed record IndexedImage(int Width, int Height, byte[] Indices)
{
    public int TileCount => checked(Width * Height / 64);
    public byte TilePixel(int tile, int x, int y)
    {
        if (Width % 8 != 0 || Height % 8 != 0 || (uint)tile >= TileCount)throw new InvalidDataException("Invalid 8x8 tile index.");
        return Indices[((tile / (Width / 8)) * 8 + y) * Width + (tile % (Width / 8)) * 8 + x];
    }
}

/// <summary>PNG indexado sin interlace; conserva índices originales en lugar de reinterpretar su paleta de preview.</summary>
public static class PngCodec
{
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];
    public static IndexedImage ReadIndexed(byte[] bytes,int maximumIndex=15,bool allowInvertedGrayscale4Bpp=false)
    {
        if (bytes.Length < 33 || !bytes.AsSpan(0, 8).SequenceEqual(Signature))throw new InvalidDataException("Not a PNG.");
        int offset = 8, width = 0, height = 0, depth = 0,colorType=-1;bool ended = false;using var compressed = new MemoryStream();
        while (offset + 12 <= bytes.Length)
        {
            int length = checked((int)BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset, 4)));
            if (length < 0 || offset + (long)length + 12 > bytes.Length)throw new InvalidDataException("Truncated PNG chunk.");
            string type = Encoding.ASCII.GetString(bytes, offset + 4, 4);var data = bytes.AsSpan(offset + 8, length);
            if (Crc(bytes.AsSpan(offset + 4, length + 4)) != BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset + 8 + length, 4)))throw new InvalidDataException("PNG CRC mismatch.");
            if (type == "IHDR")
            {
                if (length != 13)throw new InvalidDataException("Invalid IHDR.");
                width = checked((int)BinaryPrimitives.ReadUInt32BigEndian(data[..4]));height = checked((int)BinaryPrimitives.ReadUInt32BigEndian(data.Slice(4, 4)));depth = data[8];
                colorType=data[9];
                bool reviewedColor=colorType==3||allowInvertedGrayscale4Bpp&&colorType==0&&depth==4&&maximumIndex==15;
                if (maximumIndex is not(15 or 255)||width is < 1 or > 8192 || height is < 1 or > 8192 || !reviewedColor || data[10] != 0 || data[11] != 0 || data[12] != 0 || depth is not (1 or 2 or 4 or 8))throw new InvalidDataException("Only reviewed non-interlaced indexed PNG is supported.");
            }
            else if (type == "IDAT")compressed.Write(data);
            else if (type == "IEND") { ended = true;break; }
            offset += length + 12;
        }
        if (!ended || width == 0)throw new InvalidDataException("PNG is missing required structure.");
        compressed.Position = 0;using var z = new ZLibStream(compressed, CompressionMode.Decompress);using var decoded = new MemoryStream();z.CopyTo(decoded);
        byte[] raw = decoded.ToArray();int stride = (width * depth + 7) / 8;
        if (raw.Length != (stride + 1) * height)throw new InvalidDataException("Unexpected PNG scanline size.");
        var packed = new byte[stride * height];var indices = new byte[width * height];
        for (int y = 0; y < height; y++)
        {
            int filter = raw[y * (stride + 1)];if (filter > 4)throw new InvalidDataException("Unknown PNG filter.");
            for (int x = 0; x < stride; x++)
            {
                int left = x > 0 ? packed[y * stride + x - 1] : 0, up = y > 0 ? packed[(y - 1) * stride + x] : 0,
                    corner = x > 0 && y > 0 ? packed[(y - 1) * stride + x - 1] : 0;
                int predictor = filter switch { 0 => 0, 1 => left, 2 => up, 3 => (left + up) / 2, 4 => Paeth(left, up, corner), _ => 0 };
                packed[y * stride + x] = unchecked((byte)(raw[y * (stride + 1) + 1 + x] + predictor));
            }
            for (int x = 0; x < width; x++)indices[y * width + x] = (byte)((packed[y * stride + x * depth / 8] >> (8 - depth - (x * depth % 8))) & ((1 << depth) - 1));
        }
        // gbagfx/main.c WriteTileImage(...,!image.hasPalette), gfx.c4bpp:
        // grayscale white15 is transparent index0; black0 becomes index15.
        if(colorType==0)for(int i=0;i<indices.Length;i++)indices[i]=(byte)(15-indices[i]);
        if (indices.Any(x => x > maximumIndex))throw new InvalidDataException("PNG contains indices outside the requested bitplane.");
        return new(width, height, indices);
    }
    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
    public static byte[] FrameRgba(IndexedImage image,ushort[] palette,int x,int y,int width,int height)
    {
        if(x<0||y<0||width<1||height<1||(long)x+width>image.Width||(long)y+height>image.Height)throw new InvalidDataException("Frame lies outside source indexed sheet.");
        var rgba=new byte[checked(width*height*4)];
        for(int row=0;row<height;row++)for(int column=0;column<width;column++)
        {
            int index=image.Indices[(y+row)*image.Width+x+column];
            if(index>=palette.Length)throw new InvalidDataException("Source palette index out of range.");
            ushort color=palette[index];int pixel=(row*width+column)*4;
            rgba[pixel]=MapImporter.Expand5(color&31);rgba[pixel+1]=MapImporter.Expand5(color>>5&31);rgba[pixel+2]=MapImporter.Expand5(color>>10&31);rgba[pixel+3]=index==0?(byte)0:(byte)255;
        }
        return rgba;
    }
    public static byte[] WriteRgba(int width, int height, byte[] rgba)
    {
        if (rgba.Length != checked(width * height * 4))throw new ArgumentException("RGBA size mismatch.", nameof(rgba));
        using var output = new MemoryStream();output.Write(Signature);var header = new byte[13];BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0, 4), width);BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4, 4), height);header[8] = 8;header[9] = 6;Chunk(output, "IHDR", header);
        using var compressed = new MemoryStream();using (var zip = new ZLibStream(compressed, CompressionLevel.SmallestSize, true))
            for (int y = 0; y < height; y++) { zip.WriteByte(0);zip.Write(rgba, y * width * 4, width * 4); }
        Chunk(output, "IDAT", compressed.ToArray());Chunk(output, "IEND", []);return output.ToArray();
    }
    private static void Chunk(Stream output, string type, byte[] data)
    {
        Span<byte> word = stackalloc byte[4];BinaryPrimitives.WriteInt32BigEndian(word, data.Length);output.Write(word);byte[] chunk = [..Encoding.ASCII.GetBytes(type), ..data];output.Write(chunk);BinaryPrimitives.WriteUInt32BigEndian(word, Crc(chunk));output.Write(word);
    }
    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint value = 0xffffffff;foreach (byte b in bytes) { value ^= b;for (int i = 0; i < 8; i++)value = (value >> 1) ^ ((value & 1) != 0 ? 0xedb88320u : 0); }return ~value;
    }
}

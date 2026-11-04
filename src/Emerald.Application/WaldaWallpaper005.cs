using System.Buffers.Binary;

namespace Emerald.Application;

public sealed record WaldaWallpaper005(string Phrase, bool Unlocked, byte Pattern, byte Icon,
    ushort Background, ushort Foreground)
{
    public const int PhraseLength = 15;
    public const byte Friends = 16;
    public static WaldaWallpaper005 Initial { get; } = new("", false, 0, 0,
        21 | (25 << 5) | (30 << 10), 6 | (12 << 5) | (24 << 10));

    internal WaldaWallpaper005 TryPhrase(ushort trainerId)
    {
        const string alphabet = "BCDFGHJKLMNPQRSTVWZbcdfghjkmnpqs";
        if (Phrase.Length != PhraseLength) return this with { Unlocked = false };

        Span<byte> data = stackalloc byte[9];
        data.Clear();
        for (int i = 0; i < PhraseLength; i++)
        {
            int letter = alphabet.IndexOf(Phrase[i]);
            if (letter < 0) return this with { Unlocked = false };
            for (int bit = 0; bit < 5; bit++)
            {
                int offset = i * 5 + bit;
                int value = (letter >> (4 - bit)) & 1;
                if (offset < 72) data[offset / 8] |= (byte)(value << (7 - offset % 8));
                else if (value != ((data[0] >> (79 - offset)) & 1))
                    return this with { Unlocked = false };
            }
        }

        Rotate(data, 21);
        byte key = data[8];
        Rotate(data[..8], key & 15);
        int mask = (key >> 4) * 17;
        for (int i = 0; i < 8; i++) data[i] ^= (byte)mask;

        if (data[6] != (data[0] ^ data[2] ^ data[4] ^ (trainerId >> 8)) ||
            data[7] != (data[1] ^ data[3] ^ data[5] ^ (trainerId & 255)))
            return this with { Unlocked = false };

        // Expansion accepts the phrase on a checksum match. Its setters
        // preserve the previous pattern or icon independently on overflow.
        return this with
        {
            Unlocked = true,
            Pattern = data[5] < 16 ? data[5] : Pattern,
            Icon = data[4] < 30 ? data[4] : Icon,
            Background = BinaryPrimitives.ReadUInt16LittleEndian(data),
            Foreground = BinaryPrimitives.ReadUInt16LittleEndian(data[2..])
        };
    }

    private static void Rotate(Span<byte> data, int count)
    {
        for (int step = 0; step < count; step++)
        {
            int carry = data[0] >> 7;
            for (int i = data.Length - 1; i >= 0; i--)
            {
                int next = data[i] >> 7;
                data[i] = (byte)((data[i] << 1) | carry);
                carry = next;
            }
        }
    }

    internal bool IsValid => Phrase is not null && Phrase.Length <= PhraseLength &&
        !Phrase.Any(char.IsControl) && Pattern < 16 && Icon < 30;
}

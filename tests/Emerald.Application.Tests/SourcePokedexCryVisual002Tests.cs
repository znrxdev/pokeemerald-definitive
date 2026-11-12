using System.Security.Cryptography;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourcePokedexCryVisual002Tests
{
    private static byte[] Background() =>
        Enumerable.Range(0, 64).Select(i => (byte)(1 + i / 8 % 2)).ToArray();

    [Fact]
    public void PackedSourceOracleMatchesRasterNeedleAndCircularScroll()
    {
        // Independent packed-4bpp oracle from the frozen C offset table. No C#
        // production call was used to generate these hashes or literal poses.
        var expected = new Dictionary<int, (int State, int Rotation, int X, int Y, string Hash)>
        {
            [1] = (2, 27, 170, 61, "BDC2C6157642A156CA09D943F71DAA991F893CFCFAB828158D5CE88BD214134D"),
            [2] = (3, 22, 173, 60, "DF45969503EC7A7E3EB661E9D19BAB7C65F8A76684FFF634DCD9F8EF88A9514D"),
            [9] = (2, -13, 192, 58, "50D83A51497FE939E3324277945FB865FEBD401B5D7FDD4E750639DA3C67EDFD"),
            [41] = (0, -27, 199, 62, "46DD575E728F19904297B26B05AEC7BEE443D826D582978BDCBC38DDF9DCF282"),
            [75] = (1, 32, 168, 63, "C47BB94005908148487824358B1446C28768DCBCF0908FAC9AFAB2AC44C895ED"),
            [128] = (0, 15, 176, 58, "88F36A3B50DC3D15FBB320A6755C555647BEC6B1F8D3F2ADFF3B66EC8E0F98FC"),
            [140] = (0, 27, 170, 61, "5932893AEADCCD5F65B4CF11F1F5DCDC1C1119A147C48493AEC167AD84173F12")
        };
        byte[] samples = [0, 16, 48, 96, 120, 127, 128, 140, 170, 200, 220, 240, 254, 255, 64, 1];
        var visual = new SourcePokedexCryVisual002(Background());
        visual.StartPlayback();
        for (int tick = 1; tick <= 140; tick++)
        {
            visual.Advance(tick <= 40 || tick is >= 75 and < 111, samples, tick == 75);
            visual.AnimateNeedle();
            Assert.Equal((tick, 2 * tick & 255), (visual.Ticks, visual.Head));
            if (expected.TryGetValue(tick, out var frame))
            {
                Assert.Equal((frame.State, frame.Rotation, frame.X, frame.Y),
                    (visual.CryState, visual.Rotation, visual.NeedleX, visual.NeedleY));
                Assert.Equal(frame.Hash, Convert.ToHexString(SHA256.HashData(visual.Pixels)));
            }
        }
    }

    [Fact]
    public void PublicationPrecedesWritesAndInvalidInputsLeaveStateUntouched()
    {
        Assert.Throws<ArgumentException>(() => new SourcePokedexCryVisual002(new byte[63]));
        Assert.Throws<ArgumentException>(() => new SourcePokedexCryVisual002(Enumerable.Repeat((byte)16, 64).ToArray()));
        var visual = new SourcePokedexCryVisual002(Background());
        byte[] loaded = visual.Pixels.ToArray();
        visual.StartPlayback();
        Assert.Throws<ArgumentException>(() => visual.Advance(true, new byte[15]));
        Assert.Equal(0, visual.Ticks);
        Assert.Equal(loaded, visual.Pixels.ToArray());
        visual.Advance(true, Enumerable.Repeat((byte)120, 16).ToArray());
        Assert.Equal(loaded, visual.Pixels.ToArray());
        Assert.Equal(8, visual.Pixels[28 * 240]);
    }
}

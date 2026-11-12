using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourcePaletteFade005Tests
{
    [Fact]
    public void OutgoingFadeAlternatesBanksAndKeepsTheFiveUpdateFinishingTail()
    {
        var fade=new SourcePaletteFade005(0,16);
        (int Bg,int Obj)[] expected=[(0,0),(2,0),(2,2),(4,2),(4,4),(6,4),(6,6),(8,6),(8,8),
            (10,8),(10,10),(12,10),(12,12),(14,12),(14,14),(16,14),(16,16)];
        foreach(var pair in expected){Assert.True(fade.Tick());Assert.Equal(pair,(fade.Background,fade.Sprites));Assert.True(fade.Active);}
        for(int tail=0;tail<4;tail++){fade.Tick();Assert.True(fade.Active);}
        fade.Tick();Assert.False(fade.Active);Assert.Equal(22,fade.Updates);
        Assert.False(fade.Tick());Assert.Equal(22,fade.Updates);
    }

    [Fact]
    public void PcReturnUsesDeltaThreeAndEndsAtExactZero()
    {
        var fade=new SourcePaletteFade005(16,0,-1);
        (int Bg,int Obj)[] expected=[(16,16),(13,16),(13,13),(10,13),(10,10),(7,10),(7,7),
            (4,7),(4,4),(1,4),(1,1),(0,1),(0,0)];
        foreach(var pair in expected){fade.Tick();Assert.Equal(pair,(fade.Background,fade.Sprites));}
        for(int tick=0;tick<5;tick++)fade.Tick();
        Assert.False(fade.Active);Assert.Equal(18,fade.Updates);
    }

    [Theory]
    [InlineData(0,255)][InlineData(2,222)][InlineData(4,189)][InlineData(6,156)]
    [InlineData(8,123)][InlineData(10,90)][InlineData(12,57)][InlineData(14,24)][InlineData(16,0)]
    public void WhiteUsesNativeRgb5ValuesInsteadOfAnRgb8AlphaOverlay(int coefficient,int expected)
        =>Assert.Equal((byte)expected,SourcePaletteFade005.BlendChannel(255,coefficient));

    [Fact]
    public void UnsupportedFadeParametersAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(()=>new SourcePaletteFade005(17,0));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new SourcePaletteFade005(16,0,1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new SourcePaletteFade005(16,0,-3));
        Assert.Throws<ArgumentOutOfRangeException>(()=>SourcePaletteFade005.BlendChannel(255,17));
    }
}

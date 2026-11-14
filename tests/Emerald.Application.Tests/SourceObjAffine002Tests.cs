using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourceObjAffine002Tests
{
    [Theory]
    [InlineData(256,256,-32,-32,0,0)]
    [InlineData(256,256,31,31,63,63)]
    [InlineData(256,256,32,0,64,32)]
    [InlineData(256,256,-33,0,-1,32)]
    [InlineData(272,173,-30,-47,0,0)]
    [InlineData(272,173,30,47,63,63)]
    [InlineData(272,173,-31,0,-1,32)]
    [InlineData(272,173,31,0,64,32)]
    [InlineData(272,173,0,-48,32,-1)]
    [InlineData(272,173,0,48,32,64)]
    [InlineData(271,187,0,-43,32,0)]
    [InlineData(271,187,0,43,32,63)]
    [InlineData(271,187,0,-44,32,-1)]
    [InlineData(271,187,0,44,32,64)]
    [InlineData(272,209,0,-39,32,0)]
    [InlineData(272,209,0,39,32,63)]
    [InlineData(272,209,0,-40,32,-1)]
    [InlineData(272,209,0,40,32,64)]
    public void NativeCoefficientAndBoundaryVectorsMatchTheIndependentSourceContract(
        int pa,int pd,int dx,int dy,int x,int y)
        => Assert.Equal((x,y),SourceObjAffine002.Sample(dx,dy,pa,pd,64,64));

    [Theory]
    [InlineData(173,95)]
    [InlineData(187,87)]
    [InlineData(209,79)]
    public void DoubleCanvasPreservesTheSourceRowsThatARegularCanvasWouldClip(int pd,int expected)
    {
        int rows=Enumerable.Range(-64,128).Count(y=>SourceObjAffine002.Sample(0,y,272,pd,64,64).Y is >=0 and <64);
        Assert.Equal(expected,rows);
    }

    [Fact]
    public void ThePcCallerSuppliesTheReciprocalOnceButNativeCoefficientsStayDirect()
    {
        Assert.Equal((0,0),SourceObjAffine002.Sample(-8,-8,512,512,32,32));
        Assert.Equal((30,30),SourceObjAffine002.Sample(7,7,512,512,32,32));
        Assert.Equal((32,16),SourceObjAffine002.Sample(8,0,512,512,32,32));
        Assert.Equal((0,32),SourceObjAffine002.Sample(-30,0,272,173,64,64));
    }

    [Theory]
    [InlineData(255,7,-7,255,7,1,39,32)]
    [InlineData(255,13,-13,255,7,1,39,32)]
    [InlineData(251,50,-50,251,10,1,42,31)]
    [InlineData(251,50,-50,251,-35,16,0,54)]
    [InlineData(251,50,-50,251,35,-16,63,9)]
    [InlineData(251,50,-50,251,-32,-32,-6,6)]
    [InlineData(251,50,-50,251,32,32,69,57)]
    public void BiosQ14CrossTermsRetainSignedArithmeticAndTheSourcePixelBoundary(
        int pa,int pb,int pc,int pd,int dx,int dy,int x,int y)
        => Assert.Equal((x,y),SourceObjAffine002.Sample(dx,dy,pa,pb,pc,pd,64,64));
}

using System.Text.Json;
using Emerald.Core;
using Xunit;

namespace Emerald.Core.Tests;

public sealed class DewfordTrendRules002Tests
{
    public static IEnumerable<object[]> Vectors()
    {
        using var source=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Corpus/daily-trends-oracles-002.json")));
        return source.RootElement.GetProperty("Vectors").EnumerateArray().Select(row=>new object[]{row.GetRawText()}).ToArray();
    }

    private static Sfc32State State(JsonElement value)
    {
        uint[] parts=value.EnumerateArray().Select(part=>part.GetUInt32()).ToArray();
        return new(parts[0],parts[1],parts[2],parts[3],parts[4]);
    }
    private static DewfordTrendState002[] Rows(JsonElement value)=>value.EnumerateArray().Select(row=>
    {
        int[] parts=row.EnumerateArray().Select(part=>part.GetInt32()).ToArray();
        return new DewfordTrendState002((byte)parts[0],(byte)parts[1],parts[2]!=0,(ushort)parts[3],(ushort)parts[4],(ushort)parts[5]);
    }).ToArray();

    [Theory]
    [MemberData(nameof(Vectors))]
    public void IndependentScalarSourceVectorsPreserveRowsBitfieldsDrawsAndNextWord(string json)
    {
        using var document=JsonDocument.Parse(json);var data=document.RootElement;
        var random=new Sfc32Random();random.Restore(State(data.GetProperty("Before")));
        var rows=data.GetProperty("Operation").GetString()=="initialize"
            ? DewfordTrendRules002.Initialize(ref random)
            : DewfordTrendRules002.Advance(Rows(data.GetProperty("Input")),data.GetProperty("Days").GetUInt16(),ref random);
        Assert.Equal(Rows(data.GetProperty("Result")),rows);
        Assert.Equal(State(data.GetProperty("After")),random.Capture());
        Assert.Equal(data.GetProperty("Next16").GetUInt16(),random.Next16());
    }

    [Fact]
    public void IndependentSecondLanguageSeedZeroSegmentMatchesNativeDewfordThenLotteryThenDailySeed()
    {
        // Separate JS scalar calculation from static source, not this engine.
        var random=new Sfc32Random();random.Restore(new Sfc32State(2725650939,1238749131,1526257089,19,1));
        var actual=DewfordTrendRules002.Initialize(ref random);
        DewfordTrendState002[] expected=[new(64,79,true,61857,5142,6150),new(52,98,false,61921,5167,6666),
            new(49,64,false,44611,5127,6144),new(44,56,true,221,5164,6167),new(38,50,false,41547,5153,6172)];
        Assert.Equal(expected,actual);
        Assert.Equal(new Sfc32State(2872384571,3013993546,271678002,55,1),random.Capture());
        Assert.Equal(1591410876u,random.Next32()); // ResetLotteryCorner, a full word
        Assert.Equal(1169785522u,random.Next32()); // UpdateDailySeed follows
        Assert.Equal(new Sfc32State(2448790887,3456450115,590227026,57,1),random.Capture());
    }

    [Fact]
    public void EqualTrendsConsumeTenTiesAfterADayButZeroDaysNeitherSortsNorConsumes()
    {
        var rows=Enumerable.Range(0,5).Select(index=>new DewfordTrendState002(30,30,false,(ushort)index,5120,6656)).ToArray();
        var random=new Sfc32Random();random.Restore(new Sfc32State(1,2,3,4,1));
        var initial=random.Capture();
        Assert.Equal(rows,DewfordTrendRules002.Advance(rows,0,ref random));
        Assert.Equal(initial,random.Capture());
        var changed=DewfordTrendRules002.Advance(rows,1,ref random);
        Assert.All(changed,row=>Assert.Equal((byte)25,row.Trendiness));
        Assert.All(changed,row=>Assert.False(row.Gaining));
        Assert.Equal(14u,random.Capture().Counter); // all 10 comparisons tied
        Assert.All(rows,row=>Assert.Equal((byte)30,row.Trendiness));
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void InvalidOrAbsentHistoricalTrendsRejectBeforeDrawingOrMutatingRows(int error)
    {
        var valid=Enumerable.Repeat(new DewfordTrendState002(30,60,true,0,5120,6144),5).ToArray();
        var input=error==0?valid.Take(4).ToArray():valid.ToArray();
        if(error==1)input[4]=input[4] with{Maximum=0};
        if(error==2)input[4]=input[4] with{FirstWord=65534};
        var random=new Sfc32Random(0);var before=random.Capture();
        Assert.Throws<InvalidDataException>(()=>DewfordTrendRules002.Advance(input,1,ref random));
        Assert.Equal(before,random.Capture());Assert.All(valid,row=>Assert.Equal((byte)60,row.Maximum));
    }
}

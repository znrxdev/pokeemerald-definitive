using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class SourceTrainerRick067Tests
{
    [Fact]
    public void SourcePartyUsesSuppliedLocalStreamAndCurrentMovesNotLegacyFallbacks()
    {
        var initial=new Sfc32Random(0x671234);var expected=initial;
        // Independent literal transcript of trainer_util.c's local personality construction.
        uint[] personalities=new uint[2];int[] lut=[0,21,17,13,9,5,1,22,18,14,10,6,2,23,19,15,11,7,3,24,20,16,12,8,4];
        for(int i=0;i<2;i++)
        {
            uint personality=unchecked((expected.Next32()&0xffffdf00u)+0x1000u);personality|=expected.Next32()&255u;
            int difference=(int)(personality%25);int sign=-1;if(difference>12){difference=25-difference;sign=1;}
            personalities[i]=unchecked(personality+(uint)(lut[difference]*256*sign));
        }
        var projection=SourceTrainerRick067.GenerateFromVerifiedLocalState(initial.Capture());
        Assert.Equal(initial.Capture(),projection.LocalBefore);Assert.Equal(expected.Capture(),projection.LocalAfter);
        Assert.Equal(personalities,projection.Party.Slots.Take(2).Select(mon=>mon!.Personality));
        foreach(var member in projection.Party.Slots.Take(2))
        {
            Assert.Equal(SpeciesId.Wurmple,member!.Pokemon.Species);Assert.Equal(4,member.Pokemon.Level);
            Assert.Equal(new IndividualValues(),member.Pokemon.IVs);Assert.Equal(NatureId.Hardy,member.Pokemon.Nature);Assert.Equal(19,member.Pokemon.AbilityId);
            Assert.Equal(new[]{MoveId.Tackle,MoveId.StringShot},member.Moves.Select(move=>(MoveId)move.MoveId));
            Assert.Equal(0u,member.Personality%25);
        }
        Assert.Contains("caller-provided seed",projection.Scope);
    }
    [Fact]
    public void InvalidLocalStreamIsRejectedWithoutInventingAReplacementSeed()
    {
        var initial=new Sfc32Random(67,29);Assert.Throws<ArgumentException>(()=>SourceTrainerRick067.GenerateFromVerifiedLocalState(initial.Capture()));
    }
}

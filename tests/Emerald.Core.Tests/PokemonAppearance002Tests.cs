using Xunit;

namespace Emerald.Core.Tests;

public sealed class PokemonAppearance002Tests
{
    // Literal XOR boundary vectors, independent of any generator or RNG fixture.
    [Theory]
    [InlineData(0x12340042u,0x12340042u,false,true)]
    [InlineData(0x12340045u,0x12340042u,false,true)]
    [InlineData(0x1234004Au,0x12340042u,false,false)]
    [InlineData(0x12340042u,0x12340042u,true,false)]
    [InlineData(0x1234004Au,0x12340042u,true,true)]
    [InlineData(0xFFFFFFFFu,0u,false,true)]
    [InlineData(0xFFF80000u,0xFFFF0000u,false,true)]
    [InlineData(0xFFF70000u,0xFFFF0000u,false,false)]
    public void SourceXorUsesAllFourHalfwordsAndThePersistedModifier(uint pid,uint otid,bool modifier,bool expected)
        => Assert.Equal(expected,PokemonAppearanceRules002.IsShiny(pid,otid,modifier));

    [Fact]
    public void UnknownLegacyModifierOrIdentityIsNotInvented()
    {
        var member=PartyPokemon.Create(0x12340042,new(SpeciesId.Treecko,5,136,NatureId.Hardy,default,default,65),[]);
        Assert.Null(PokemonAppearanceRules002.IsShiny(member));
        Assert.Null(PokemonAppearanceRules002.IsShiny(member with{OriginalTrainerId=0x12340042}));
        var known=member with{OriginalTrainerId=0x12340042,Origin005=new("HOENN",0,5,16,3,1,50,0,0,false,false)};
        Assert.True(PokemonAppearanceRules002.IsShiny(known));
        Assert.False(PokemonAppearanceRules002.IsShiny(known with{Origin005=known.Origin005 with{ShinyModifier=true}}));
        Assert.Equal(0x12340042u,known.Personality);
    }
}

using Emerald.BattleImport;
using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class SourceDataContractTests
{
 [Fact] public void SourceSupplementOverridesOlderIncompleteMetadata(){Assert.Equal((ushort)62,SpeciesCatalog.Get(SpeciesId.Treecko).ExperienceYield);}
 [Fact] public void VoltorbConversionKeepsElectric(){Assert.Equal(PokemonType.Electric,SpeciesCatalog.Get(SpeciesId.Voltorb).PrimaryType);}
 [Fact] public void LotadRetainsOrderedDualTypes(){Assert.Equal(new[]{PokemonType.Water,PokemonType.Grass},SpeciesCatalog.Get(SpeciesId.Lotad).Types);}
 [Fact] public void MedititeKeepsSourcePrimaryFighting(){Assert.Equal(new[]{PokemonType.Fighting,PokemonType.Psychic},SpeciesCatalog.Get(SpeciesId.Meditite).Types);}
 [Fact] public void LombreIdentityIs271AndLudicoloRemains272(){Assert.Equal((ushort)271,(ushort)SpeciesId.Lombre);Assert.Equal("Lombre",SpeciesCatalog.Get(SpeciesId.Lombre).Name);Assert.Equal("LUDICOLO",SpeciesCatalog.FromMetadata(CompleteSpeciesCatalog.ValidatedMetadata[272],272).Identifier);}
 [Theory][InlineData("TYPE_FAIRY",PokemonType.Fairy)][InlineData("TYPE_DRAGON",PokemonType.Dragon)][InlineData("TYPE_FIGHTING",PokemonType.Fighting)][InlineData("TYPE_STELLAR",PokemonType.Stellar)]
 public void AdditionalOriginalTypesAreExplicit(string name,PokemonType type){Assert.Equal(type,SourcePokemonData.ParseType(name));}
 [Fact] public void UnknownTypesAndGrowthFailClosed(){Assert.Equal("UNKNOWN_TYPE",Assert.Throws<SpeciesDataException>(()=>SourcePokemonData.ParseType("TYPE_INVENTED")).Code);Assert.Equal("UNKNOWN_GROWTH",Assert.Throws<SpeciesDataException>(()=>SourcePokemonData.ParseGrowth("BAD")).Code);}
 [Fact] public void MetadataCannotChangeSpeciesIdentity(){Assert.True(SpeciesCatalog.TryGetMetadata(270,out var data));Assert.Throws<SpeciesDataException>(()=>SpeciesCatalog.FromMetadata(data,271));}
 [Fact] public void DuplicateMonotypeDoesNotCountTwice(){Assert.True(SpeciesCatalog.TryGetMetadata(270,out var data));var mon=SpeciesCatalog.FromMetadata(data with{Types=new[]{"TYPE_WATER","TYPE_WATER"}});Assert.Single(mon.Types);}
 [Fact] public void UnknownSpeciesFailsInsteadOfDisplayNameFallback(){Assert.Throws<KeyNotFoundException>(()=>SpeciesCatalog.Get((SpeciesId)65535));}
 [Fact] public void AllExistingValidatedTypeListsConvertWithoutNormalFallback(){foreach(var row in CompleteSpeciesCatalog.ValidatedMetadata.Values){var converted=SpeciesCatalog.FromMetadata(row,row.Id);Assert.Equal(row.Types.Select(SourcePokemonData.ParseType).Distinct(),converted.Types);}}
 [Theory][InlineData("1 || 0",1)][InlineData("0 || 1",1)][InlineData("0 || 0",0)][InlineData("1 || 0 || 0",1)]
 public void MacroOrConsumesCompleteExpression(string expression,long expected){Assert.Equal(expected,new ExpansionMacroResolver().Resolve(expression));}
}

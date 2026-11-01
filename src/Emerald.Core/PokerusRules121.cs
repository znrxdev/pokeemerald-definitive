using System.Text.Json;
namespace Emerald.Core;

/// <summary>Logical packed byte from explicit persistent ownership; no infection RNG or native save layout.</summary>
public static class PokerusRules121
{
    private sealed record Rules(int Schema,bool DefaultEnabled,int StorageBits,int DaysMask,int StrainMask,int StrainShift,int EffortMultiplier);
    private static readonly Rules Data=Load();
    private static Rules Load()
    {
        using var stream=typeof(PokerusRules121).Assembly.GetManifestResourceStream("Emerald.Core.Data.pokerus-121.json")!;
        var data=JsonSerializer.Deserialize<Rules>(stream)??throw new InvalidDataException("Missing Pokerus source profile.");
        if(data.Schema!=1||data.StorageBits!=8||data.DaysMask!=15||data.StrainMask!=240||data.StrainShift!=4||data.EffortMultiplier!=2)
            throw new InvalidDataException("Unreviewed Pokerus byte contract.");
        return data;
    }
    public static bool CanQuery(PartyState party)=>!Data.DefaultEnabled||
        party.Slots.OfType<PartyPokemon>().Any(m=>m.Pokerus is{} raw&&(raw&Data.DaysMask)!=0)||
        party.Slots.OfType<PartyPokemon>().All(m=>m.Pokerus.HasValue);
    public static uint Query(PartyState party)
    {
        if(!CanQuery(party))throw new NotSupportedException("Persistent Pokerus ownership is unknown.");
        return Data.DefaultEnabled&&party.Slots.OfType<PartyPokemon>().Any(m=>m.Pokerus is{} raw&&(raw&Data.DaysMask)!=0)?1u:0u;
    }
    // Unknown legacy metadata keeps the existing ordinary reward profile; it
    // is not converted to a known clean byte or certified as source-conformant.
    public static int ExplicitEffortMultiplier(byte? raw)=>Data.DefaultEnabled&&raw is >0?Data.EffortMultiplier:1;
}

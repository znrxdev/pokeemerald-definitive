using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class SourcePokedexGift006Tests
{
    private static (WorldState World,ApplicationGameState State,SourceSceneSpecials Specials) Fixture(bool legacy=false,bool full=false)
    {
        var maps=LegalNewGameTests.Content().Maps;
        var world=new WorldState("MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB",6,9,Facing.Up,maps);
        world.MarkFreshNewGame();world.SetPlayerIdentity("HOENN",0);world.SetVar("VAR_BIRCH_LAB_STATE",4);
        var state=new ApplicationGameState(new(),new Sfc32Random(1).Capture(),inventory:new InventoryState(full?1:16));
        state.CampaignServices005=new(state.Party){Acquisition006=legacy?null:CampaignAcquisitionState006.Fresh()};
        if(full)Assert.True(state.Inventory.TryAdd(ItemId.Potion,1));
        var clock=new WorldClock();
        var specials=new SourceSceneSpecials(world,new(clock),clock,new(world,state),state,new(),new(),new());
        return(world,state,specials);
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void LinkSpecialIsSeparateFromSeenCaughtAndDoesNotInventLegacyHistory(bool legacy)
    {
        var (world,state,special)=Fixture(legacy);var rng=state.RandomState;
        if(!legacy)state.CampaignServices005!.Acquisition006!.Pokedex!.RegisterCaught(SpeciesId.Treecko);
        world.SetFlag("FLAG_SYS_POKEDEX_GET");
        Assert.True(special.Execute("source","SetUnlockedPokedexFlags"));
        Assert.True(special.Execute("source","SetUnlockedPokedexFlags"));
        var acquisition=state.CampaignServices005!.Acquisition006!;
        Assert.Equal(0x803F,acquisition.GcnLinkFlags);Assert.Equal(rng,state.RandomState);
        if(legacy)Assert.Null(acquisition.Pokedex);
        else{Assert.True(acquisition.Pokedex!.Obtained);Assert.Equal(new[]{SpeciesId.Treecko},acquisition.Pokedex.Caught);}
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void SourceGiftUsesActualBagCapacityAndTheExistingRecoveryLedger(bool full)
    {
        var (world,state,special)=Fixture(full:full);var rng=state.RandomState;
        world.SetFlag("FLAG_RECEIVED_POKEDEX_FROM_BIRCH");world.SetVar("VAR_0x8000",1);world.SetVar("VAR_0x8001",5);
        Assert.True(special.Execute("first","AddSourcePokeBalls006"));
        Assert.Equal(full?0:1,special.TakeCompletedResult("first","AddSourcePokeBalls006"));
        Assert.Equal(full?0:5,state.Inventory.Count(ItemId.PokeBall));
        Assert.Equal(!full,world.HasCommittedItem("story:birch-poke-balls"));
        Assert.True(special.Execute("retry","AddSourcePokeBalls006"));
        Assert.Equal(full?0:1,special.TakeCompletedResult("retry","AddSourcePokeBalls006"));
        Assert.Equal(full?0:5,state.Inventory.Count(ItemId.PokeBall));
        Assert.Equal("Poké Balls",world.TextVariables["STR_VAR_2"]);Assert.Equal("POKé BALLS",world.TextVariables["STR_VAR_3"]);
        Assert.Equal(rng,state.RandomState);
    }

    [Theory][InlineData("map")][InlineData("quantity")][InlineData("story")][InlineData("item")]
    public void UnreviewedGiftContextCannotMutateInventoryOrCommitAReward(string mutation)
    {
        var (world,state,special)=Fixture();world.SetFlag("FLAG_RECEIVED_POKEDEX_FROM_BIRCH");
        world.SetVar("VAR_0x8000",1);world.SetVar("VAR_0x8001",5);
        if(mutation=="map")world.SetPosition("MAP_OLDALE_TOWN",10,10);
        if(mutation=="quantity")world.SetVar("VAR_0x8001",6);
        if(mutation=="story")world.SetVar("VAR_BIRCH_LAB_STATE",5);
        if(mutation=="item")world.SetVar("VAR_0x8000",42);
        var rng=state.RandomState;
        Assert.Throws<NotSupportedException>(()=>special.Execute("source","AddSourcePokeBalls006"));
        Assert.Equal(rng,state.RandomState);Assert.Empty(state.Inventory.Snapshot());Assert.Empty(world.CapturePersistentState().ItemLedger);
    }
}
